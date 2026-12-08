# Entrenate — Arquitectura de Global Voice V1 (Fase 03.D)

**Estado:** **Fases `03.D.0` (`dff62e7`), `03.D.1` (`2add567`), `03.D.2` (`826451e`), `03.D.3` (`051bed7`, `11bb748`) y `03.D.4` cerradas para desarrollo interno (ver [`docs/qa/03d4-global-voice-integration-qa.md`](../qa/03d4-global-voice-integration-qa.md); `NEXT_PUBLIC_GLOBAL_COACH_VOICE_ENABLED=false` y `GlobalCoachVoice:Enabled=false` por defecto en configuración versionada; no declara Production Readiness). Siguiente hito: `03.E` (no iniciada).**
**Principio rector:** Global Voice es una **modalidad de interacción** con Global Coach. No crea otro asistente, otro orquestador, otro historial ni otro motor deportivo.

---

## 1. Inventario de infraestructura de voz existente (Auditoría de código real)

| Componente | Ubicación real | Responsabilidad | Clasificación | Riesgo de acoplamiento con Coach Live / Adaptaciones |
|---|---|---|---|---|
| `VoiceMicButton` | `frontend/src/components/ui/voice-mic-button.tsx` | Botón circular `44/56/76 px`, 7 estados (`available`, `listening`, `processing`, `responding`, `waitingConfirmation`, `error`, `disabled`) y control compañero `onCancelCapture`. | **1. Reutilizable directamente** | Nulo (primitiva visual pura de Fase 01.B, cero acoplamiento). |
| `AudioWaveform` | `frontend/src/components/ui/audio-waveform.tsx` | Onda acústica simétrica (`listening`/`responding`/`idle`, 3 densidades) alimentada por `level`/`levels` reales (0..1, nunca simulada). | **1. Reutilizable directamente** | Nulo (primitiva visual pura). |
| `CoachEyes` | `frontend/src/components/ui/coach-eyes.tsx` | Presencia viva del Coach (9 expresiones + 9 estados operativos + `prefers-reduced-motion`). | **1. Reutilizable directamente** | Nulo. |
| `ConversationComposer` (`trailingSlot`) | `frontend/src/components/conversation/conversation-composer.tsx` | Compositor textual con slot `trailingSlot` preparado para `03.D`. | **3. Requiere adaptación** | Menor: alternar icono micrófono (cuando `value.trim().length === 0`) vs. botón enviar (cuando hay texto) sin alterar altura, foco ni borradores. |
| `LiveAudioSignature` | `backend/src/Entrenate.Api/Requests/Coach/LiveAudioSignature.cs` | Validación de firma mágica de 12 bytes (`webm`, `ogg`, `mp4/m4a`, `wav`, `aac`, `mp3`). | **2. Reutilizable mediante abstracción compartida** | Bajo: mover/promover como utilidad compartida `AudioSignatureValidator` en `Api/Requests/Coach` sin cambiar su comportamiento en Coach Live. |
| `GroqLiveCoachSpeechToTextAdapter` | `backend/src/Entrenate.Infrastructure/Coach/LiveCoach/GroqLiveCoachSpeechToTextAdapter.cs` | Cliente HTTP a Groq `POST audio/transcriptions` (`whisper-large-v3-turbo`, `language=es`, `verbose_json`, timeout 10 s). | **2. Reutilizable mediante abstracción compartida** | **Medio:** línea 111 hardcodea `TranscribeLiveAudioCommandHandler.MaxDurationMs` (`18s`) y usa DTOs de `LiveCoach`. En `03.D.1`, extraer interfaz compartida `ISpeechToTextProvider` con `maxDurationSeconds` parametrizable para no romper Coach Live. |
| `ElevenLabsLiveCoachTextToSpeechAdapter` | `backend/src/Entrenate.Infrastructure/Coach/LiveCoach/ElevenLabsLiveCoachTextToSpeechAdapter.cs` | Cliente HTTP a ElevenLabs `POST text-to-speech/{voiceId}?output_format=mp3_44100_128` (`eleven_multilingual_v2`, `stability: 0.5`, `similarity_boost: 0.75`, timeout 15 s). | **2. Reutilizable mediante abstracción compartida** | **Bajo-Medio:** actualmente hace buffering completo en `MemoryStream` (no streaming real de chunks). Extraer fachada compartida `ITextToSpeechProvider` reutilizando `ElevenLabsSettings` y `AiProviderProtection`. |
| Proxy `/api/coach/live/speech` | `frontend/src/app/api/coach/live/speech/route.ts` | Proxy Next.js autenticado que reenvía `audio/mpeg` desde el backend al navegador sin exponer el JWT en cliente. | **3. Requiere adaptación** | **Alto si se reutiliza directo** (apunta a `/api/coach/live/speech` con `{ responseId }`). Crear proxy hermano `/api/coach/global/voice/speech/route.ts` que reciba `{ conversationId, turnId }`. |
| `CoachLiveController` | `backend/src/Entrenate.Api/Controllers/CoachLiveController.cs` | Controlador de sesión activa (`/api/coach/live/*`). | **4. Específico de Coach Live** | Alto: ligado a sesión en curso, `LiveCoachResponseCache` y acciones en vivo. No acoplar Global Voice aquí. |
| `MemoryLiveCoachResponseCache` | `backend/src/Entrenate.Infrastructure/Coach/LiveCoach/MemoryLiveCoachResponseCache.cs` | Caché en memoria efímera de respuestas de Live Coach indexada por `ResponseId`. | **5. No reutilizable** | Crítico: se pierde en reinicios y es exclusiva de Live Coach. Global Voice usa PostgreSQL (`TurnosConversacionalesCoach`). |
| `LiveCoachPrototype` | `frontend/src/features/training/components/live-coach-prototype.tsx` | UI/lógica monolítica (1461 líneas) de Live Coach dentro de Training. | **4. Específico de Coach Live** | Alto: no reutilizar ni importar en Global Voice; extraer solo patrones probados (manejo de `MediaRecorder`, `AbortController`, limpieza de tracks) en hooks dedicados de `features/coach/global/voice/`. |

---

## 2. Arquitectura objetivo y separación en 3 operaciones

**Decisión definitiva:** mantener **3 operaciones HTTP independientes** (prohibido un endpoint monolítico que transcriba, converse, sintetice y confirme en una sola llamada):

1. **A. Transcripción (`POST /api/coach/global/voice/transcriptions`):** recibe audio multipart autenticado, valida tamaño/MIME/firma/duración, llama a Groq Whisper y devuelve `{ "text": "..." }`. **Nunca** crea conversaciones, **nunca** ejecuta turnos ni mutaciones deportivas.
2. **B. Conversación (`POST /api/coach/global/conversations/{conversationId}/turns`):** reutiliza el endpoint, `GlobalCoachOrchestrator`, `ClientTurnId`, `AttemptId`, `GlobalCoachRoutineConstraintGuard`, motores determinísticos y persistencia PostgreSQL existentes sin duplicar una sola regla.
3. **C. Síntesis de voz (`POST /api/coach/global/conversations/{conversationId}/turns/{turnId}/speech`):** verifica ownership en PostgreSQL, recupera la respuesta persistida (`Estado == Completado`), normaliza conservadoramente el texto para lectura hablada, invoca ElevenLabs y devuelve `audio/mpeg`. **Nunca** re-ejecuta el orquestador ni acepta texto arbitrario del cliente.

```mermaid
sequenceDiagram
    participant U as Usuario (Navegador)
    participant UI as GlobalVoiceView
    participant STT as POST /api/coach/global/voice/transcriptions
    participant GC as POST /api/coach/global/conversations/{id}/turns
    participant TTS as POST .../turns/{turnId}/speech
    participant DB as PostgreSQL (Turnos)
    participant AI as Groq / ElevenLabs

    U->>UI: Toca micrófono (acción explícita)
    UI->>UI: getUserMedia + MediaRecorder (nivel real -> AudioWaveform)
    U->>UI: Finaliza y envía (o Finaliza para revisar)
    UI->>STT: multipart/form-data (audio)
    STT->>STT: Valida auth, rate limit, tamaño, MIME y firma 12 bytes
    STT->>AI: Groq Whisper (whisper-large-v3-turbo, es)
    AI-->>STT: Texto transcripto
    STT-->>UI: 200 { text }
    Note over UI: Si es desde Home/nuevo, crea conversación ahora (diferida)
    UI->>GC: { clientTurnId, message: text }
    GC->>DB: Persiste turno (idempotente) + Orquestador + Guards
    GC-->>UI: 200 GlobalCoachTurnResponseDto (turnId, answer, structured, proposal)
    Note over UI: Muestra respuesta textual/tarjetas inmediatamente
    UI->>TTS: Solicita audio autorizado (conversationId, turnId)
    TTS->>DB: Verifica ownership + Estado == Completado + lee RespuestaCoach
    TTS->>AI: ElevenLabs (eleven_multilingual_v2, mp3_44100_128)
    AI-->>TTS: audio/mpeg
    TTS-->>UI: 200 audio/mpeg (si falla TTS, texto y turno siguen intactos)
    UI->>U: Reproduce audio (interrumpible en cualquier momento)
```

---

## 3. Máquina de estados (`GlobalVoiceState`)

| Estado | Evento de entrada | Permitido | Prohibido | Recursos activos | Expresión `CoachEyes` | Cancelación / Transición |
|---|---|---|---|---|---|---|
| `Idle` | Apertura de pantalla / fin de ciclo | Iniciar grabación, abrir teclado, salir | Reproducir, enviar | Ninguno | `neutral` (`available`) | Salir libera estado. |
| `RequestingPermission` | Tap en micrófono sin permiso previo | Esperar prompt del SO, cancelar | Segunda captura | Prompt `getUserMedia` | `attention` | Rechazo → `Error`; otorgado → `Recording`. |
| `Recording` | `MediaRecorder.start()` | Finalizar y enviar, Finalizar para revisar (aprobado en V1), Cancelar | Reproducir TTS, segundo `MediaRecorder` | `MediaStream` + `MediaRecorder` + `AnalyserNode` | `attention` (`listening`) | Cancelar descarta audio, detiene tracks → `Idle`. Si se alcanza automáticamente el límite de `30 s`, finaliza captura y pasa obligatoriamente a `TranscriptReview` antes de enviar. |
| `Transcribing` | Audio capturado >= 1 KB | Cancelar (`AbortController`) | Grabar, reproducir | Request HTTP STT | `concentration` (`processing`) | Cancelar aborta request y descarta respuesta tardía (`epochRef`) → `Idle`. |
| `TranscriptReview` | Usuario eligió revisar, límite automático `30 s`, o texto > `500` chars | Editar texto, Enviar, Descartar, Grabar de nuevo | Auto-enviar | Ninguno | `neutral` (`available`) | Enviar → `SendingTurn`; Descartar → `Idle`. |
| `SendingTurn` | Envío explícito con `ClientTurnId` | Esperar, salir (sin cancelar backend) | Duplicar envío, grabar | Request HTTP `POST /turns` | `concentration` (`processing`) | Respuesta OK → `PreparingSpeech` (si voz activa) o `ResponseReady`; red perdida → `RecoveringTurn`. |
| `RecoveringTurn` | Error de red incierto tras `POST /turns` | Consultar `GET /turns`, reintentar con mismo `ClientTurnId` | Generar nuevo `ClientTurnId` | Request `GET /turns` | `concern` (`available`) | Reconciliado → `ResponseReady`; error → `Error`. |
| `PreparingSpeech` | Turno completado + preferencia de lectura activa | Interrumpir/omitir audio, leer texto, interactuar con tarjetas | Grabar simultáneamente | Request HTTP TTS (`AbortController`) | `neutral` (`responding`) | Interrumpir → `Interrupted`; error TTS → `ResponseReady` (conserva texto!). |
| `Speaking` | Audio listo y reproduciendo | Interrumpir reproducción, leer tarjetas, abrir revisión de propuesta | Grabar simultáneamente (sin full-duplex en V1) | `HTMLAudioElement` + Object URL | `neutral` (`responding`) | Interrumpir → pausa + revoca Object URL → `Interrupted`; fin → `ResponseReady`. |
| `ResponseReady` | Fin de reproducción o solo texto | Nueva grabación, seleccionar chip, abrir propuesta, teclado | Auto-confirmar propuestas | Ninguno | `neutral` (`available`) | Siguiente acción explícita. |
| `Interrupted` | Usuario detuvo audio/TTS | Nueva grabación, volver a escuchar, teclado | Mutar o borrar turno | Ninguno | `neutral` (`available`) | Conserva turno textual intacto. |
| `Error` | Fallo recuperable o permiso denegado | Reintentar acción, cambiar a teclado | Auto-reintentos infinitos | Ninguno (todos liberados) | `concern` (`available`) | Reintentar o ir a texto. |

**Garantías invariantes:** nunca escuchar y reproducir simultáneamente; `epochRef` invalida callbacks/respuestas tardías; salida o `visibilitychange`/`pagehide` libera `MediaStream` tracks, cierra `AudioContext` y revoca Object URLs.

---

## 4. Seguridad deportiva, Propuestas y Privacidad

- **Propuestas deportivas:** Global Voice puede solicitar generación de propuestas (`RoutinePlanning` / `SessionAdaptation`), pero **JAMÁS** confirmarlas por voz. Frases como *«Sí, activala»*, *«Dale»*, *«Confirmá»*, *«Empezá el entrenamiento»* o *«Guardala»* siguen bloqueadas por `verbal_confirmation_blocked` y requieren revisión visual + confirmación táctil explícita en Proposal Experience.
- **Seguridad deportiva:** toda transcripción pasa por el mismo `GlobalCoachOrchestrator` y `GlobalCoachRoutineConstraintGuard` (rutinas y adaptaciones). Ante transcripciones > 500 caracteres, nunca se trunca silenciosamente (se pasa a `TranscriptReview` para no perder restricciones o negaciones).
- **Privacidad del audio (verificada en `03.D.1`):** Entrenate no almacena grabaciones en PostgreSQL, `localStorage`, `sessionStorage` ni directorios de QA. En ASP.NET Core, `GlobalCoachVoiceController` aplica `[RequestSizeLimit(3_211_264)]`, `[LiveAudioUploadLimit(3_211_264)]` y `[RequestFormLimits(MultipartBodyLengthLimit = 3_211_264, MemoryBufferThreshold = 3_211_264)]` (`3 MB` de audio + `64 KB` de overhead multipart), garantizando buffering exclusivamente en memoria sin derramar archivos temporales a disco y rechazando cargas excesivas antes de asignar memoria. No se registran audios ni transcripciones en logs ni en métricas (`GlobalCoachDiagnostics`). **Distinción contractual:** las políticas de retención de Groq y ElevenLabs son independientes de Entrenate y deben revisarse/divulgarse antes de habilitación pública (bloqueante de producción).
- **Limitación honesta de validación de audio:** `AudioSignatureValidator` verifica la cabecera mágica de 12 bytes (contenedores `webm`, `ogg`, `mp4/m4a`, `wav`, `aac`, `mp3`) como guardia estructural rápida; no realiza decodificación completa de audio. Asimismo, aunque `clientDurationMs > ServerMaxDurationSeconds * 1000` se rechaza tempranamente, la duración autoritativa solo se valida con el campo `duration` devuelto por Groq Whisper `verbose_json` (por lo que un audio manipulado con `clientDurationMs` ausente o falso llega al proveedor antes de ser rechazado por duración).

---

## 5. Transferencia de audio V1, Normalización de texto y Compatibilidad de navegadores

- **Transferencia bufferizada y acotada en V1 (no streaming end-to-end):** `ElevenLabsLiveCoachTextToSpeechAdapter` bufferiza la respuesta antes de devolverla. V1 mantiene explícitamente una transferencia bufferizada y acotada (con límite máximo explícito de bytes de respuesta TTS, validación de `Content-Type`, cancelación, timeout y liberación de streams), sin WebSockets ni WebRTC y sin presentar este comportamiento como streaming progresivo. La optimización de streaming se evaluará recién tras las mediciones de `03.D.4`.
- **Normalización conservadora sin truncamiento (`GlobalCoachSpeechTextNormalizer`):** elimina sintaxis Markdown (`**`, `#`, backticks, encabezados, listas, links a texto visible) y normaliza espacios sin alterar negaciones, repeticiones, pesos, RIR, duraciones, advertencias, restricciones ni información de seguridad. El límite inicial `MaxSpokenChars = 600` es un límite provisional de síntesis y **NO** autoriza truncar respuestas: si el texto normalizado supera `600` caracteres, el backend no recorta ni omite secciones, sino que devuelve un resultado controlado (`422 SpeechTextTooLong`) para que el frontend muestre la respuesta escrita completa.
- **Compatibilidad y degradación:** verificar `window.isSecureContext`, `navigator.mediaDevices?.getUserMedia` y `MediaRecorder.isTypeSupported` priorizando `audio/webm;codecs=opus` (Chrome/Edge/Android/Firefox) y `audio/mp4` (iOS Safari). Autoplay en iOS Safari requiere gesto del usuario o fallback con botón «Escuchar respuesta» si `audio.play()` rechaza `NotAllowedError`. Ante navegador incompatible o permiso denegado, degradar limpiamente a conversación escrita.

---

## 6. Roadmap de implementación (`03.D.1` – `03.D.4`)

| Subfase | Alcance | Dependencias | Archivos previstos | Criterios de cierre |
|---|---|---|---|---|
| **03.D.1 — Backend Voice Foundation** | Extracción mínima de abstracciones compartidas (`ISpeechToTextProvider`, `ITextToSpeechProvider`, `AudioSignatureValidator`) con wrappers compatibles para Coach Live; `GlobalCoachVoiceOptions` (`ValidateOnStart`, `Enabled=false` por defecto); endpoints `POST /api/coach/global/voice/transcriptions` y `POST /api/coach/global/conversations/{id}/turns/{turnId}/speech`; normalizador oral sin truncamiento (`MaxSpokenChars=600`); transferencia TTS bufferizada y acotada; rate limiting dedicado (`20/5m` STT y `20/5m` TTS); métricas privacy-safe en `GlobalCoachDiagnostics`; QA HTTP aislado con PostgreSQL desechable. | `03.D.0` cerrada | `Application/Coach/GlobalCoach/Voice/*`, `Infrastructure/Coach/Voice/*`, `GlobalCoachVoiceController.cs`, pruebas unitarias/integración | Suites STT/TTS + regresión completa de Coach Live + QA HTTP aislado + 0 mutaciones deportivas + 0 cambios frontend. |
| **03.D.2 — Frontend Voice Engine & Route Handlers** | Route Handlers Next.js (`/api/coach/global/voice/transcriptions` y `/speech`), servicio tipado, hook de captura/permisos/cancelación/limpieza (`useGlobalVoiceRecorder`), máquina de estados (incluyendo `TranscriptReview`, `RecoveringTurn`, `Interrupted`), reproducción segura + `PlaybackBlocked`, flag `NEXT_PUBLIC_GLOBAL_COACH_VOICE_ENABLED` (dependiente de `NEXT_PUBLIC_GLOBAL_COACH_ENABLED`). | `03.D.1` | `app/api/coach/global/voice/*`, `features/coach/global/voice/*` | Pruebas unitarias de máquina de estados, `clientTurnId`, cancelación, limpieza de recursos y flags `true`/`false`. |
| **03.D.3 — Global Voice UI & Entry Points** | Rutas `/coach/voice` y `/coach/c/[conversationId]/voice`, adaptación `ConversationComposer.trailingSlot` (micrófono vacío vs. enviar con texto), pantalla inmersiva (`CoachEyes`, `AudioWaveform`, `VoiceMicButton`), envío directo + revisión opcional (y revisión obligatoria al alcanzar límite automático `30 s`), aclaraciones, tarjetas estructuradas y handoff a Proposal Experience. | `03.D.2` | `app/(app)/coach/voice/page.tsx`, `app/(app)/coach/c/[conversationId]/voice/page.tsx`, `features/coach/global/voice/components/*` | Creación diferida sin hilos vacíos, preservación `ConversationId` y `ClientTurnId`, 0 confirmaciones por voz, responsive 6 viewports. |
| **03.D.4 — Voice Integration QA & Device Validation** | E2E completo (Home → voz → hilo nuevo, hilo existente, revisión opcional, aclaraciones, propuestas → revisión escrita, fallo TTS / `SpeechTextTooLong`, reinicio API, seguridad deportiva), matriz de latencias (STT/turno/TTS/TTFB), smoke test controlado con proveedores reales, costos/límites, accesibilidad y validación en hardware físico iOS Safari / Android Chrome. | `03.D.3` | `docs/qa/03d4-global-voice-integration-qa.md` + suites de regresión | Suites backend/frontend 100 % en verde, ambos flags (`true`/`false`), 0 fugas de `MediaStream`, informe de QA y bloqueantes de producción actualizados. |

---

## 7. Backlog obligatorio registrado para `03.E` (Calidad conversacional y personalidad)

Observaciones recopiladas durante el uso real en `03.D.3` (no se modifica el límite de `600` caracteres de TTS ni se truncan respuestas para ocultar el problema):

1. Respuestas excesivamente extensas (frecuentemente por encima del límite de `600` caracteres de TTS).
2. Tono institucional y poco natural.
3. Redundancia entre el texto de la respuesta y las tarjetas estructuradas.
4. Uso innecesario de términos técnicos internos.
5. Comprensión de referencias conversacionales (incluido el seguimiento contextual «¿Y la última vez?»).
6. Resolución más amplia de expresiones coloquiales de ejercicios y variantes.
7. Profundidad progresiva de las explicaciones (conciso por defecto, detalle a demanda).

> **Actualización `03.E.3`:** Se refinaron las respuestas determinísticas de `ActiveRoutineQuery`, `TrainingHistoryQuery`, `RoutinePlanning`, `SessionAdaptation`, `OutOfScope` y `GeneralGuidance` y las instrucciones de `GlobalCoachPersonality` manteniendo un único `turn.answer`, `MaxSpokenChars = 600` y sin truncamiento. El dataset `global-coach-03e3-personality-dataset.json` verifica la longitud tras `GlobalCoachSpeechTextNormalizer.Normalize` (`18/18` sintetizables dentro de `<= 600` chars).
> **Actualización `03.E.4` (Cierre `03.E`):** Validado en ciclo E2E real completo (`n = 1` en Chromium CDP, no SLA ni equivalencia con iOS Safari / Android Chrome físicos): `MediaRecorder` `audio/webm;codecs=opus` + Route Handler STT + Groq Whisper real + PostgreSQL 19 desechable + Route Handler TTS + ElevenLabs real + reproducción `HTMLAudioElement` `playing`/`ended` + continuidad por teclado en el mismo hilo (`stopToTextMs = 2,756 ms`, `stopToAudioPlayingMs = 4,223 ms`, `totalStopToDoneMs = 13,939 ms`, `0` mutaciones deportivas). Pronunciación de abreviaturas técnicas (`RIR`, `kg`, `reps`), decimales y rangos queda pendiente de validación auditiva real. Ver [`docs/qa/03e4-global-coach-conversational-evaluation.md`](../qa/03e4-global-coach-conversational-evaluation.md).
