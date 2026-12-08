# Entrenate — Contratos Propuestos de Global Voice V1 (Fase 03.D)

**Estado:** Contrato aprobado en Fase `03.D.0` (implementación backend en `03.D.1`).  
Todos los endpoints requieren JWT (`Authorization: Bearer <token>`), derivan el propietario exclusivamente de `ICurrentUserService` y no aceptan `userId`, `voiceId`, `modelId` ni texto arbitrario para síntesis desde el cliente.

---

## 1. Speech to Text — `POST /api/coach/global/voice/transcriptions`

- **Autenticación y autorización:** `[Authorize]`, usuario autenticado vía JWT.
- **Feature flag backend:** `GlobalCoachVoice:Enabled` (default `false`). Deshabilitado → `404 Not Found` (`GlobalCoachVoiceDisabled`), sin invocar proveedores ni generar costos.
- **Rate limiting:** política dedicada `coach-global-voice-stt` (`20` transcripciones / `5 min` por usuario, en memoria por instancia, acotada junto a `AiProviderProtection`).
- **Content-Type:** `multipart/form-data`.
- **Campos del formulario:**
  - `audio` (archivo binario, **obligatorio**): archivo de audio grabado.
  - `clientDurationMs` (`int?`, opcional, solo informativo; **nunca** fuente de verdad).
- **Validación defensiva obligatoria (backend, configurable vía `GlobalCoachVoiceOptions` con `ValidateOnStart`):**
  - Tamaño mínimo: `MinAudioBytes = 1024` bytes (`1 KB`) → `< 1 KB` devuelve `400 EmptyAudio`.
  - Tamaño máximo de archivo: `MaxAudioBytes = 3_145_728` bytes (`3 MB`; distinguido explícitamente del límite del cuerpo HTTP que suma overhead multipart; Live Coach conserva `2 MB`) → `413 AudioPayloadTooLarge`.
  - Duración máxima: `ClientMaxDurationSeconds = 30` / `ServerMaxDurationSeconds = 35` (validada contra la duración real reportada por Groq Whisper `verbose_json`; si solo puede verificarse tras consultar a Whisper, se documenta expresamente) → `400 AudioDurationExceeded`.
  - Formatos admitidos + validación de firma mágica de 12 bytes (`AudioSignatureValidator`, reutilizando `LiveAudioSignature`):
    - `audio/webm` (`1A 45 DF A3` — Chrome/Edge/Android/Firefox)
    - `audio/ogg` (`OggS` — Firefox/Chrome)
    - `audio/mp4`, `audio/m4a`, `audio/x-m4a` (`ftyp` en bytes 4..8 — iOS Safari)
    - `audio/wav`, `audio/mpeg`, `audio/mp3`, `audio/aac` (compatibles con Groq Whisper)
  - Cualquier discrepancia entre MIME declarado y firma real, archivo truncado o < 12 bytes → `400 UnsupportedAudio`.
- **Timeout y cancelación:** `SttTimeoutSeconds = 12` configurable, vinculado a `HttpContext.RequestAborted`.

### Respuesta exitosa (`200 OK`)
```json
{
  "text": "Hoy tengo solamente 30 minutos para entrenar."
}
```
> **Regla contractual:** no se incluyen `confidence`, `detectedLocale`, ni metadatos no garantizados por Groq Whisper (`GroqTranscriptionEnvelope` no entrega confidence score).

---

## 2. Conversación (Reutilizado sin cambios) — `POST /api/coach/global/conversations/{conversationId}/turns`

- Se reutiliza exactamente el contrato documentado en [`global-coach-contracts.md`](global-coach-contracts.md) (`clientTurnId` obligatorio <= 128 chars, `message` <= 500 chars).
- Si la transcripción supera los `500` caracteres, el frontend **no trunca silenciosamente**: abre `TranscriptReview` para que el usuario edite antes de asignar el `ClientTurnId` definitivo y enviar.

---

## 3. Text to Speech — `POST /api/coach/global/conversations/{conversationId}/turns/{turnId}/speech`

- **Decisión de ruta:** vinculada al recurso persistido `(conversationId, turnId)` en lugar de aceptar texto libre o un `responseId` en memoria.
- **Feature flag backend:** `GlobalCoachVoice:Enabled` (default `false`). Deshabilitado → `404 Not Found` (`GlobalCoachVoiceDisabled`), sin invocar proveedores ni generar costos.
- **Autenticación y ownership:** verifica en PostgreSQL que `TurnosConversacionalesCoach` pertenece a `(userId, conversationId, turnId)` y que `Estado == Completado` con `RespuestaCoach` no vacía. Si no existe o pertenece a otro usuario → `404 Not Found`. Si el turno está `Procesando` o `Fallido` → `409 Conflict` (`TurnNotSpeakable`).
- **Rate limiting:** política dedicada `coach-global-voice-tts` (`20` síntesis / `5 min` por usuario, en memoria por instancia, acotada junto a `AiProviderProtection`).
- **Request body:** vacío (sin parámetros de texto, voz, modelo ni URLs desde cliente).
- **Proxy Next.js (`03.D.2`):** `POST /api/coach/global/voice/speech` recibe `{ conversationId, turnId }`, valida ambos UUIDs, adjunta JWT del servidor y reenvía `audio/mpeg` con `Cache-Control: no-store` y `X-Content-Type-Options: nosniff`.
- **Límite de síntesis sin truncamiento (`GlobalCoachVoiceOptions.MaxSpokenChars`):** valor inicial aprobado **`600` caracteres** tras normalización oral conservadora. Este límite **NO** autoriza truncar respuestas ni sintetizar parcialmente las primeras oraciones: si el texto normalizado supera `600` caracteres, el backend devuelve `422 Unprocessable Entity` (`SpeechTextTooLong`) para que el frontend presente la respuesta escrita completa sin perder advertencias ni detalles deportivos.
- **Reutilización de voz:** misma configuración `ElevenLabsSettings` (`eleven_multilingual_v2`, `VoiceId`, `mp3_44100_128`, `stability: 0.5`, `similarity_boost: 0.75`, timeout `15 s`).
- **Transferencia bufferizada y acotada en V1:** límite máximo explícito de bytes de respuesta TTS (`MaxTtsAudioBytes`), validación de `Content-Type`, cancelación y liberación de streams. No se presenta como streaming de extremo a extremo.
- **Respuesta exitosa (`200 OK`):** binario `Content-Type: audio/mpeg`, `Cache-Control: no-store`, `X-Content-Type-Options: nosniff`.
- **Reproducción repetida en V1:** el frontend puede retener efímeramente el `Blob`/Object URL en memoria únicamente mientras permanezca en el turno actual (revocado al cambiar de turno/conversación o salir) para evitar llamadas duplicadas a ElevenLabs al pulsar «Escuchar de nuevo», sin caching persistente.

---

## 4. Taxonomía de errores y recuperación

| Código técnico | HTTP / Origen | Mensaje al usuario | Reintentable | Recursos a liberar | Estado conversacional / Fallback |
|---|---|---|---|---|---|
| `MicPermissionDenied` | Cliente | «No tenemos permiso para usar el micrófono. Podés habilitarlo en tu navegador o escribir tu consulta.» | Sí (tras permiso) | `MediaStream` | Intacto → teclado. |
| `MicUnavailable` | Cliente | «No encontramos un micrófono disponible en este dispositivo.» | Sí | `MediaStream` | Intacto → teclado. |
| `BrowserUnsupported` | Cliente | «Tu navegador no admite grabación de voz en este entorno. Podés seguir por texto.» | No | Ninguno | Intacto → teclado. |
| `EmptyAudio` / `RecordingTooShort` | `400` / Cliente | «No escuchamos nada en la grabación. Probá hablar de nuevo.» | Sí | `MediaRecorder` / `Blob` | Sin turno ni hilo creado. |
| `AudioPayloadTooLarge` | `413` | «La grabación es demasiado grande. Probá con un mensaje más breve.» | Sí | `Blob` | Sin turno creado. |
| `AudioDurationExceeded` | `400` | «La grabación superó el límite de duración. Probá con un mensaje más corto.» | Sí | `Blob` | Sin turno creado. |
| `UnsupportedAudio` | `400` | «El formato de audio no es compatible con este dispositivo. Podés escribir tu consulta.» | No | `Blob` | Intacto → teclado. |
| `EmptyTranscript` | `422` | «No pude entender lo que dijiste. Intentá de nuevo o escribilo.» | Sí | `Blob` | Sin turno creado. |
| `TranscriptTooLong` | Cliente (`>500`) | «El mensaje supera los 500 caracteres. Revisalo y acortalo antes de enviar.» | Sí (editando) | Ninguno | Pasa a `TranscriptReview`. |
| `SttTimeout` / `ProviderUnavailable` | `504` / `503` | «No pudimos transcribir tu audio en este momento. Reintentá o escribí tu consulta.» | Sí | `AbortController` | Sin turno creado. |
| `TurnBusy` / `TurnConflict` | `409` | «Todavía estoy respondiendo tu consulta anterior.» | Sí (esperar) | Ninguno | Consulta estado real (`GET /turns`). |
| `UncertainTurn` | Red en `POST /turns` | «No pudimos confirmar si tu mensaje llegó. Comprobando estado...» | Sí (mismo `ClientTurnId`) | Ninguno | Reconcilia con `GET /turns`. |
| `SpeechTextTooLong` | `422` | «Esta respuesta es muy larga para leerla en voz alta. Podés leerla completa acá.» | No (leer texto) | Ninguno | **Turno y texto 100 % intactos**; sin truncamiento. |
| `GlobalCoachVoiceDisabled` | `404` | «La función de voz no está habilitada en este entorno.» | No | Ninguno | Fallback a conversación escrita; cero llamadas a proveedores. |
| `TtsUnavailable` / `TtsTimeout` | `503` / `504` | «No pude reproducir la respuesta por voz, pero podés leerla acá.» | Sí (solo TTS) | `AbortController` | **Turno y texto 100 % intactos**; jamás re-ejecuta `POST /turns`. |
| `PlaybackBlocked` | Cliente (`NotAllowedError`) | «Tocá «Escuchar respuesta» para reproducir el audio.» | Sí (gesto usuario) | Ninguno | Turno intacto; botón manual. |
| `RateLimited` | `429` | «Hiciste muchas consultas seguidas. Esperá unos instantes antes de volver a intentar.» | Sí (tras `Retry-After`) | Todos | Intacto. |
| `Unauthenticated` | `401` | Redirección a `/login` tras limpiar sesión/borradores. | No | Todos | Limpieza completa. |

---

## 5. Feature Flags

- **Backend (obligatorio en `03.D.1`):** `GlobalCoachVoice:Enabled` (booleana, **default `false`**). Cuando está deshabilitada, los endpoints de voz devuelven `404 Not Found` (`GlobalCoachVoiceDisabled`), no invocan proveedores, no generan costos y no afectan Global Coach escrito ni Coach Live.
- **Frontend (futura, `03.D.2`):** `NEXT_PUBLIC_GLOBAL_COACH_VOICE_ENABLED=false` (booleana, por defecto `false`), **estrictamente dependiente** de `NEXT_PUBLIC_GLOBAL_COACH_ENABLED=true`.
- Si `GlobalCoach` está off → comportamiento `02.B` exacto.
- Si `GlobalCoach` está on y `GlobalVoice` está off → experiencia escrita `03.C` exacta (sin botón de micrófono ni rutas de voz activas).
- Si ambos están on pero el navegador no soporta `MediaRecorder`/Secure Context → ocultar/deshabilitar entrada de voz con fallback directo a teclado.
- En backend: la ausencia de `ElevenLabs:ApiKey` o `Groq:ApiKey` degrada con `503` controlado (nunca expone secretos ni sustituye autenticación/autorización).
