# Entrenate — Contratos Propuestos de Global Voice V1 (Fase 03.D)

**Estado:** **Backend `03.D.1` (`2add567`) y Frontend Voice Engine + Route Handlers `03.D.2` cerrados** (flags de voz en `false` por defecto; sin pruebas con proveedores reales/dispositivos físicos todavía).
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
  - **Techo HTTP absoluto (`AbsoluteMaxHttpRequestBytes = 3_211_264` bytes = `3 MB` + `64 KB`):** validado al inicio (`MaxAudioBytes <= 3 MB`, `MultipartOverheadBytes <= 64 KB`, `MaxAudioBytes + MultipartOverheadBytes <= 3_211_264`) para garantizar coherencia estricta con `[RequestSizeLimit]`, `[LiveAudioUploadLimit]` y `[RequestFormLimits(MultipartBodyLengthLimit = 3_211_264, MemoryBufferThreshold = 3_211_264)]`.
  - **Orden de pipeline y privacidad multipart:** `MaxRequestBodySize` (Kestrel, protege también transferencias chunked sin `Content-Length`) → `Authentication`/`Authorization` (`401`) → `RateLimiter` (`429`) → `GlobalCoachVoiceEnabledFilterAttribute` (`404 GlobalCoachVoiceDisabled` **antes** de leer/bufferizar el multipart) → `LiveAudioUploadLimitAttribute` (`413` si `Content-Length` conocido supera `3_211_264`, **antes** de bufferizar) → `RequestFormLimits` (buffering exclusivamente en memoria hasta `3_211_264` bytes, máx. `8` campos / `512` bytes por valor) → validación de archivo único (`Files.Count <= 1`).
  - Tamaño mínimo: `MinAudioBytes = 1024` bytes (`1 KB`) → `400 EmptyAudio`.
  - Tamaño máximo de archivo: `MaxAudioBytes = 3_145_728` bytes (`3 MB`) → `413 AudioPayloadTooLarge`.
  - Duración máxima: `ClientMaxDurationSeconds = 30` / `ServerMaxDurationSeconds = 35` (`clientDurationMs > 35 000` se rechaza antes del proveedor; la duración autoritativa se valida contra `duration` de Groq Whisper `verbose_json`) → `400 AudioDurationExceeded`.
  - Formatos admitidos + validación de firma mágica de 12 bytes (`AudioSignatureValidator`): `audio/webm`, `audio/ogg`, `audio/mp4`, `audio/m4a`, `audio/x-m4a`, `audio/wav`, `audio/wave`, `audio/x-wav`, `audio/aac`, `audio/mpeg`, `audio/mp3`. Cualquier MIME no admitido, discrepancia MIME/firma, múltiples archivos o archivo truncado `< 12` bytes → `400 UnsupportedAudio`. *(Guardia estructural de cabecera; no decodificación completa de audio.)*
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
- **Request body (contrato real):** el endpoint **no vincula ni consume ningún body**; si el cliente enviara un cuerpo arbitrario, el servidor lo ignora y jamás utiliza su contenido para elegir texto, voz, modelo ni URLs. La fuente exclusiva del texto es `TurnosConversacionalesCoach.RespuestaCoach` en PostgreSQL.
- **Proxy Next.js (`03.D.2`):** `POST /api/coach/global/voice/speech` recibe `{ conversationId, turnId }`, valida ambos UUIDs, adjunta JWT del servidor y reenvía `audio/mpeg` con `Cache-Control: no-store` y `X-Content-Type-Options: nosniff`.
- **Límite de síntesis sin truncamiento (`GlobalCoachVoiceOptions.MaxSpokenChars`):** valor inicial aprobado **`600` caracteres** tras normalización oral conservadora. Este límite **NO** autoriza truncar respuestas ni sintetizar parcialmente las primeras oraciones: si el texto normalizado supera `600` caracteres, el backend devuelve `422 Unprocessable Entity` (`SpeechTextTooLong`) para que el frontend presente la respuesta escrita completa sin perder advertencias ni detalles deportivos.
- **Reutilización de voz:** misma configuración `ElevenLabsSettings` (`eleven_multilingual_v2`, `VoiceId`, `mp3_44100_128`, `stability: 0.5`, `similarity_boost: 0.75`, timeout `15 s` cubriendo recepción de headers y lectura completa del cuerpo).
- **Transferencia bufferizada y acotada en V1:** límite máximo explícito `MaxTtsAudioBytes = 2_097_152` bytes (`2 MB`, verificado por `Content-Length` y conteo en lectura), validación de `Content-Type` `audio/*`, rechazo de cuerpo vacío, liberación de `HttpResponseMessage`/streams/`MemoryStream` ante error/cancelación. **Alcance de validación:** valida `Content-Type`, longitud e integridad de transferencia HTTP; no realiza decodificación completa de frames MP3. No se presenta como streaming de extremo a extremo.
- **Respuesta exitosa (`200 OK`):** binario `Content-Type: audio/mpeg`, `Cache-Control: no-store`, `X-Content-Type-Options: nosniff`.
- **Reproducción repetida en V1:** el frontend puede retener efímeramente el `Blob`/Object URL en memoria únicamente mientras permanezca en el turno actual (revocado al cambiar de turno/conversación o salir) para evitar llamadas duplicadas a ElevenLabs al pulsar «Escuchar de nuevo», sin caching persistente.

---

## 4. Contrato definitivo de errores (Backend 03.D.1 → Frontend 03.D.2)

Todas las respuestas de error HTTP del backend devuelven `application/problem+json` con forma `{ "title": "...", "status": <int>, "detail": "...", "code": "<CodigoTecnico>" }` (excepto `401` emitido por middleware JWT y `429` emitido por middleware de rate limiting).

| Escenario | HTTP Status | Código técnico exacto (`code`) | Reintentable | Comportamiento esperado del futuro cliente (`03.D.2`/`03.D.3`) |
|---|---|---|---|---|
| Feature deshabilitada (`GlobalCoachVoice:Enabled=false`) | `404` | `GlobalCoachVoiceDisabled` | No | Ocultar/deshabilitar entrada de voz y volver a conversación escrita. |
| Usuario no autenticado | `401` | *(JWT challenge)* | No | Limpiar sesión/borradores locales y redirigir a `/login`. |
| Audio ausente o vacío (`< 1024 B`) | `400` | `EmptyAudio` | Sí | Mostrar aviso recuperable («No escuchamos nada...»), volver a `Idle`. |
| Audio demasiado grande (`> 3 MB` o cuerpo `> 3 211 264 B`) | `413` | `AudioPayloadTooLarge` | Sí (más breve) | Mostrar aviso de tamaño excedido, descartar `Blob`, volver a `Idle`. |
| MIME incompatible / firma inválida / truncado / múltiples archivos | `400` | `UnsupportedAudio` | No (cambiar a texto) | Informar formato incompatible y ofrecer teclado sin perder hilo. |
| Duración excesiva (`clientDurationMs > 35s` o Whisper `> 35s`) | `400` | `AudioDurationExceeded` | Sí (más breve) | Informar límite de duración, volver a `Idle`. |
| Duración ausente o inválida devuelta por proveedor STT | `503` | `SttProviderUnavailable` | Sí | Mostrar error temporal STT y permitir reintentar o escribir. |
| Transcripción vacía / solo puntuación | `422` | `EmptyTranscript` | Sí | Informar que no se detectó habla clara; nunca enviar turno. |
| Timeout STT (`> 12 s`) | `504` | `SttTimeout` | Sí | Mostrar error de tiempo agotado; ofrecer reintentar o escribir. |
| Error del proveedor STT / red | `503` | `SttProviderUnavailable` | Sí | Mostrar servicio no disponible temporalmente; ofrecer teclado. |
| Cancelación del cliente (STT o TTS) | `499` | `Canceled` | Sí | Descartar respuesta tardía (`epochRef`), volver a `Idle`/`Interrupted`. |
| Turno inexistente o perteneciente a otro usuario / otra conversación | `404` | `TurnNotFound` | No | Conservar respuesta escrita si existe; no reintentar TTS. |
| Turno no completado (`Procesando` o `Fallido`) | `409` | `TurnNotSpeakable` | Sí (tras completar) | Esperar finalización del turno antes de solicitar TTS. |
| Respuesta persistida vacía / no normalizable | `422` | `EmptyCoachResponse` | No | Mostrar respuesta textual sin audio. |
| Respuesta demasiado extensa para síntesis (`> 600` chars) | `422` | `SpeechTextTooLong` | No | **Fallback silencioso a lectura completa en texto** (sin truncamiento). |
| Audio TTS generado excede `2 MB` | `502` | `TtsAudioTooLarge` | No | Conservar turno/texto completos sin audio. |
| Timeout TTS (`> 15 s` incluyendo lectura de body) | `504` | `TtsTimeout` | Sí (solo TTS) | Conservar turno/texto intactos; botón opcional «Escuchar de nuevo». |
| Error del proveedor TTS / payload inválido | `503` | `TtsProviderUnavailable` | Sí (solo TTS) | Conservar turno/texto intactos; nunca re-ejecutar `POST /turns`. |
| Rate limiting (`20/5m` STT o `20/5m` TTS por usuario / `AiProviderProtection`) | `429` | `CoachRateLimited` *(o 429 middleware)* | Sí (esperar) | Mostrar aviso de pausa temporal respetando `Retry-After` si existe. |

> **Errores exclusivamente de cliente (`03.D.2`):** `MicPermissionDenied`, `MicUnavailable`, `BrowserUnsupported`, `PlaybackBlocked` (`NotAllowedError` en Safari/iOS) y `TranscriptTooLong` (`> 500` chars → abre `TranscriptReview` sin truncar).

---

## 5. Feature Flags

- **Backend (obligatorio en `03.D.1`):** `GlobalCoachVoice:Enabled` (booleana, **default `false`**). Cuando está deshabilitada, los endpoints de voz devuelven `404 Not Found` (`GlobalCoachVoiceDisabled`), no invocan proveedores, no generan costos y no afectan Global Coach escrito ni Coach Live.
- **Frontend (futura, `03.D.2`):** `NEXT_PUBLIC_GLOBAL_COACH_VOICE_ENABLED=false` (booleana, por defecto `false`), **estrictamente dependiente** de `NEXT_PUBLIC_GLOBAL_COACH_ENABLED=true`.
- Si `GlobalCoach` está off → comportamiento `02.B` exacto.
- Si `GlobalCoach` está on y `GlobalVoice` está off → experiencia escrita `03.C` exacta (sin botón de micrófono ni rutas de voz activas).
- Si ambos están on pero el navegador no soporta `MediaRecorder`/Secure Context → ocultar/deshabilitar entrada de voz con fallback directo a teclado.
- En backend: la ausencia de `ElevenLabs:ApiKey` o `Groq:ApiKey` degrada con `503` controlado (nunca expone secretos ni sustituye autenticación/autorización).
