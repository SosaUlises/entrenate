# Entrenate — Informe de Integration QA & Stabilization (Fase 03.C.6)

**Rama:** `feat/redesign`  
**Baseline:** `38cc1b1` (`993` backend tests, `38` frontend tests, `35` rutas, `0` migraciones pendientes)  
**Estado:** **CLOSED** — Integration QA finalizado y verificado con `exit code 0` (`11/11` escenarios finales). **No declara Production Readiness.**

---

## 0. Causa raíz de las ejecuciones iniciales fallidas del harness (transparencia)

Durante el desarrollo de la fase, 3 ejecuciones preliminares del script temporal de QA terminaron con `exit code 1`:
1. **Ejecución 1 (`qa-03c6-integration.mjs`):** `404` en `POST /api/training-sessions/{id}/sets` — error del harness al usar una ruta inexistente en vez de las rutas reales de `TrainingSessionsController` (`PUT /api/training-sessions/{id}/exercises/{exId}/sets/1` y `POST .../complete`).
2. **Ejecuciones 2 y 3 (diagnóstico de 4 aserciones):**
   - `routineProposalWithPriorPreservesOld` (`false`): expectativa incorrecta del harness al confirmar dos veces la misma propuesta determinística de `GenerateRoutineProposalQuery` para el mismo perfil sin rutina previa distinta (el backend ejecutó replay idempotente `1` rutina, `0` duplicados, que es el comportamiento contractual esperado).
   - `resultadoInciertoExplicitRetrySucceeds` y `resultadoInciertoExpiredUnblocksDelete` (`false`): error de aislamiento del harness al reutilizar `UserA`, que ya tenía confirmada una rutina con el mismo `PlannerProposalId`; por ello `FindReconciledResourceAsync` reconcilió inmediatamente el recurso existente en lugar de ejercitar la rama no confirmada.
   - `adaptiveToTrainingToPostSessionFlow` (`false`): el mensaje `"Quiero adaptar otro entrenamiento para hoy"` fue clasificado por Groq como `ActiveSessionQuery` (sin `handoff.route === "/training"`), mientras que `"Hoy tengo 30 minutos para entrenar"` enruta a `SessionAdaptation` y emite `handoff.route === "/training"`.
3. **Ejecución final limpia (`run-qa-03c6-final.ps1`):** con 4 usuarios sintéticos independientes (`UserA`–`UserD`), rutas reales de `TrainingSessionsController` y verificación directa en PostgreSQL 19 → **`11 / 11` escenarios PASSED, `exit code 0`, `QA_03C6_FINAL_CLEANED`**.

---

## 1. Hallazgos clasificados (P0–P3) y resoluciones

| ID | Severidad | Componente | Causa raíz | Resolución en 03.C.6 | Estado |
|---|---|---|---|---|---|
| **IQ-01** | **P1** | `GlobalCoachProposalService` / `GlobalCoachProposalStore` | Tras verificar `FindReconciledResourceAsync == null` en una propuesta `ResultadoIncierto` (no expirada), `ConfirmProposalAsync` re-invocaba `BeginConfirmationAsync`, pero este devolvía nuevamente `NeedsReconciliation` en lugar de re-reservar atómicamente, provocando un bucle `409 Conflict` hasta la expiración de 30 min. | Agregado `bool allowTakeoverFromReconciliation = false` a `BeginConfirmationAsync`: primera llamada siempre reconcilia (`FindReconciledResourceAsync`) y valida expiración; segunda llamada (solo tras reconciliación negativa y dentro de vigencia) realiza transición atómica `ResultadoIncierto / Confirmando(lease vencido) → Confirmando` con nuevo `AttemptId`, protegida por el índice único parcial en PostgreSQL. | **Corregido y verificado** (`GlobalCoachProposalPostgreSqlTests` + QA E2E) |
| **IQ-02** | **P1** | `GlobalCoachCapabilityHandlers.HandleSessionAdaptationAsync` | `GlobalCoachRoutineConstraintGuard` protegía `RoutinePlanning`, pero `SessionAdaptation` no verificaba menciones de dolor, lesión o indicación médica, permitiendo generar propuestas confirmables ante frases como *«Tengo dolor lumbar y solo tengo 30 minutos»*. | Expuesto `GlobalCoachRoutineConstraintGuard.ContainsSafetyOrInjuryConstraint` y aplicada mitigación conservadora al inicio de `HandleSessionAdaptationAsync`: bloquea la generación automática sin ofrecer bypass, recomendando consulta con un profesional de la salud. | **Corregido y verificado** (`GlobalCoachRoutineConstraintGuardTests` + QA E2E) |
| **IQ-03** | **P2** | `useGlobalCoachConversation` / `GlobalCoachNewConversationView` / `GlobalCoachHistoryView` / `AppShell` | Los borradores no enviados del `ConversationComposer` vivían solo en `useState` local y se perdían al navegar a `/coach/history` o cambiar de hilo. | Creado `global-coach-composer-draft.ts` efímero (memoria + `sessionStorage`, aislado por `userScope` + `conversationKey`), sin `localStorage`, sin auto-envío, preservando cambios escritos durante un envío en vuelo y limpiando al enviar, al eliminar el hilo o al cerrar sesión. | **Corregido y verificado** (`global-coach-history.test.mjs` + Chrome headless CDP E2E) |
| **IQ-04** | **P2** | `GlobalCoachProposalService` / `RetentionCleanupService` | Propuestas en `ResultadoIncierto` que vencen sin recibir nunca un reintento explícito permanecen diferidas en la purga de retención (comportamiento conservador por diseño). | Documentado como pendiente operativo de Production Readiness (reconciliación periódica de propuestas inciertas vencidas). | **Pendiente (Production Readiness)** |
| **IQ-05** | **P3** | `GlobalCoachResponseComposer` / `GlobalCoachPersonality` | Redundancia ocasional texto vs. tarjeta y concisión conversacional. | Reservado explícitamente para **Fase 03.E — Conversation Intelligence & Personality**. | **Diferido a 03.E** |

---

## 2. Validaciones automatizadas y QA integral

- **Backend Release build:** `0` errores, `0` advertencias.
- **`Entrenate.Application.UnitTests`:** **929 / 929 PASSED** (`+5` pruebas del guard de seguridad en adaptación).
- **`Entrenate.Infrastructure.UnitTests` (PostgreSQL 19 real):** **70 / 70 PASSED** (`+1` prueba relacional de re-reserva atómica de `ResultadoIncierto` y rechazo `AlreadyConfirming` concurrente).
- **Total backend:** **999 / 999 PASSED**.
- **EF Core `has-pending-model-changes`:** `No changes have been made to the model since the last migration.`
- **Frontend unit tests (`node --test`):** **39 / 39 PASSED** (`+1` prueba de aislamiento/limpieza de borradores).
- **`check:quick`:** `exit code 0`.
- **`check:screen` (`eslint` + `tsc --noEmit` + `next build` 35/35 rutas):** `exit code 0` (ambas configuraciones `flag=false` y `flag=true` verificadas; build habitual restaurado).

---

## 3. Línea base de rendimiento local (entorno aislado, muestra n=1 por operación)

> Medido sobre `Entrenate.Api.exe` Release + PostgreSQL 19 local + Groq API real (no extrapolable a SLA de producción):

| Operación | Latencia medida (ms) | Tipo |
|---|---:|---|
| `POST .../proposals/{id}/cancel` | 20 ms | API + PostgreSQL |
| `GET /conversations?limit=20&paged=true` | 30 ms | API + PostgreSQL (1 consulta SQL) |
| `GET /conversations/{id}/turns` | 39 ms | API + PostgreSQL + hidratación |
| `GET .../proposals/{id}` | 58 ms | API + PostgreSQL |
| `POST .../proposals/{id}/confirm` (Routine) | 203 ms | API + MediatR + PostgreSQL |
| `POST /turns` (Routine Proposal) | 679 ms | API + Groq + Routine Planner |
| `POST /turns` (Conversacional / Prompt Injection) | 1081 ms | API + Groq (clasificación + respuesta) |

---

## 4. Auditoría de preparación para Global Voice (Fase 03.D — solo lectura)

### Inventario reutilizable existente
- **UI compartida (Fase 01.B):** `VoiceMicButton` (`44/56/76 px`, 7 estados, cancelación separada), `AudioWaveform` (reactividad a señal real), `CoachEyes` (expresiones + estados operativos) y `ConversationComposer.trailingSlot`.
- **Backend STT/TTS existente en Live Coach:**
  - `ILiveCoachSpeechToText` / `GroqLiveCoachSpeechToTextAdapter` (Groq Whisper, validación de firma binaria `LiveAudioSignature`, límite `MaxAudioBytes`).
  - `ILiveCoachTextToSpeech` / `ElevenLabsLiveCoachTextToSpeechAdapter` (stream `audio/mpeg`, protección `AiProviderProtection`).
  - Proxy Next.js `frontend/src/app/api/coach/live/speech/route.ts` (streaming binario autenticado).

### Riesgos, dependencias y decisiones pendientes para diseñar `03.D`
1. **Desacoplamiento de Live Coach:** `CoachLiveController` (`/api/coach/live/transcriptions` y `/api/coach/live/speech`) está acoplado a `LiveCoach` (`responseId` efímero en `MemoryLiveCoachResponseCache`). Para `03.D` se requerirá decidir si exponer endpoints dedicados bajo `/api/coach/global/voice/...` (o reutilizar los adaptadores `ILiveCoachSpeechToText` / `ILiveCoachTextToSpeech` detrás de una fachada neutral) sin mezclar los stores en memoria de Live Coach.
2. **Integración con `ConversationComposer` e idempotencia:** el texto transcripto deberá volcarse al Composer o enviarse explícitamente con `ClientTurnId` estable (sin doble envío ni creación de hilos vacíos).
3. **Prohibición de confirmaciones deportivas por voz:** toda propuesta generada tras una entrada por voz debe seguir exigiendo revisión visual y confirmación táctil explícita (`POST .../confirm`).
4. **Privacidad y seguridad del audio:** no persistir archivos de audio crudos, validar magic bytes (`LiveAudioSignature`) y límites de tamaño/rate limit.
5. **Restricciones móviles reales:** permisos de micrófono (`MediaRecorder` MIME `audio/webm` vs `audio/mp4` en iOS Safari), políticas de autoplay de `HTMLAudioElement` y liberación estricta de `MediaStream` tracks al navegar o cancelar requieren validación en dispositivos físicos iOS/Android.
