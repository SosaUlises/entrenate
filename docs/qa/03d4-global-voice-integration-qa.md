# Entrenate — Informe de Integration QA & Stabilization · Global Voice (Fase 03.D.4)

**Rama:** `feat/redesign`  
**Baseline:** `11bb748` (`051bed7` fix deportivo + `11bb748` Global Voice UI; `1002` Application, `76` Infrastructure, `1078` backend, `52` frontend, `39` rutas, `0` migraciones pendientes)  
**Estado:** **CERRADA (validada para desarrollo interno; flags de voz en `false` por defecto en configuración versionada). No declara Production Readiness.**

---

## 1. Consistencia de la evidencia de QA y limpieza de entorno

### Resumen de ejecuciones finales satisfactorias (`exit code 0` explícito)
- **Suite A (API .NET Release real + PostgreSQL 19 desechable + ElevenLabs simulado local):** `QA_03D4_API_SUITE_ALL_PASSED` — **11 / 11 escenarios, `exit code 0`**, `0` llamadas a proveedores externos reales (`SKIP_GROQ_TURNS=1`).
- **Suite B (Next.js real + Chromium headless CDP + `MediaRecorder` real + backend HTTP simulado):** `QA_03D4_BROWSER_SIMULATED_ALL_PASSED` — **9 / 9 flujos, `6 / 6` viewports, `exit code 0`**, `0` `MediaStreamTrack` vivos y `0` `ObjectURL` fugadas tras salir.
- **Suite C (Ciclo completo real: Home → `MediaRecorder` → Route Handler STT → API .NET Release → Groq Whisper real → PostgreSQL 19 desechable → Groq LLM real → Route Handler TTS → ElevenLabs real → `HTMLAudioElement` real → Teclado):** `QA_03D4_REAL_VOICE_E2E_PASSED` — **3 / 3 turnos reales, `exit code 0`**, `1` conversación, `3` turnos persistidos, `0` mutaciones deportivas no autorizadas.
- **Limpieza verificada tras QA:**
  - Bases desechables `entrenate_qa_03d4_api` y `entrenate_qa_03d4_real_voice` eliminadas (`0` bases `entrenate_qa_*` presentes en PostgreSQL 19 local).
  - Carpeta temporal de WAVs (`%TEMP%\entrenate-qa-03d4-wavs`) eliminada (`WAV_DIR_EXISTS=False`).

### Matriz explícita por tipo de evidencia (sin ampliar alcance)

| Tipo de verificación | Qué demuestra exactamente | Qué NO demuestra |
|---|---|---|
| **API .NET Release + PostgreSQL 19 real + Proveedores reales (Suite C + turnos `t1–t3` de Suite A preliminar)** | Persistencia real, ownership, contratos HTTP, transcripción real con Groq Whisper, orquestación con Groq LLM real, síntesis real con ElevenLabs y ausencia de mutaciones deportivas en PostgreSQL. | No equivale a SLA de producción, carga concurrente masiva ni validación en hardware móvil físico. |
| **API .NET Release + PostgreSQL 19 real + Proveedores simulados (Suite A final `exit 0`)** | Feature flag `false` → `404`, `401`, ownership cruzado TTS `404`, validaciones STT pre-proveedor (`EmptyAudio`, `UnsupportedAudio`, `413`, `AudioDurationExceeded`), body arbitrario TTS ignorado, headers `no-store`/`nosniff`, error TTS `503` sin perder texto, seguridad deportiva (dolor + confirmaciones verbales bloqueadas), `GET /api/coach/progress` sobre sesiones reales en PostgreSQL, reinicio real de API + replay idempotente + TTS post-reinicio, `0` transcripciones en logs. | No mide latencia real de ElevenLabs ni reconocimiento fonético de Groq Whisper. |
| **Next.js + Chromium headless CDP + Backend simulado (Suite B `exit 0`)** | Captura `MediaRecorder` real (`audio/webm;codecs=opus`), cancelación (`0` STT/`0` conv), `422 EmptyTranscript`, `> 500` chars sin truncar en `TranscriptReview`, replay sin 2da llamada TTS, `422 SpeechTextTooLong`, `503` TTS preservando texto, cambio voz → texto, permiso denegado, liberación de `MediaStreamTrack`/`ObjectURL`, responsive y accesibilidad en 6 viewports (`320×568`–`1440×900`) + `prefers-reduced-motion`. | No prueba Safari iOS, Chrome Android ni backends reales. |
| **Pruebas unitarias y relacionales versionadas (`1,020` Application + `76` Infrastructure + `52` Frontend)** | Reglas determinísticas de `GlobalCoachProgressGrounding`, `GlobalCoachEntityResolver` (incluyendo **GV-02**), `GlobalCoachProposalParameterExtractor` (incluyendo **GV-01**), `GlobalCoachSpeechTextNormalizer`, máquina de estados frontend, concurrencia/ownership en PostgreSQL 19 real y regresión de Coach Live. | No sustituyen pruebas con LLM/STT/TTS reales. |
| **Inspecciones estáticas** | Compatibilidad de código para Edge, Firefox, Safari iOS (`audio/mp4`, `audio_blocked`) y Chrome Android. | **No ejecutado** en esos navegadores/dispositivos físicos. |
| **No ejecutado en 03.D.4** | Hardware físico iOS Safari / Android Chrome, binarios Firefox/Edge separados, re-ejecución de **GV-02** contra Groq Whisper real tras el fix, pruebas de carga distribuida y expiración wall-clock de `30 min`/`60 min`. | Quedan explícitamente como limitaciones/pendientes. |

---

## 2. Revalidación transparente de Progress Grounding y Entity Resolution

### Trazabilidad de ejecuciones preliminares fallidas y resolución
1. **Cierre `03.D.3` (`qa-03d3-grounding.mjs`, 2 ejecuciones `exit 1`):**
   - Run 1: el harness llamó a `PUT /api/training-profile/me` (`405`) en lugar de `POST /api/training-profile`.
   - Run 2: el harness envió `pesoKg: 60` en lugar del campo real `peso: 60` de `UpsertTrainingSetRequest`, registrando carga `0` (`ZeroLoad`) y fallando la aserción `60 kg`.
2. **Suite A en `03.D.4` (`qa-03d4-api-suite.mjs`):**
   - Run 1 (`task-4769`, `exit 1` con Groq LLM real): **pasaron** `t1` (`"Pecho plano"` → `Ambiguous` + `PendingExerciseOptions` persistido en PostgreSQL), `t2` (`"Con barra"` → `Press banca con barra`, `1` sesión / `0` comparables `MixedLoad`, sin `"exposiciones recientes"`, `PendingExerciseOptions` limpiado en PostgreSQL) y `t3` (`"Remo con barra"`, `1` sesión, `60 kg`, `RIR 0` vs objetivo `3–4`, sin `"por debajo de tu rendimiento comparable"` ni `"caída aislada"`). **Falló** en `t4` por ráfaga contra Groq free-tier (`429 ProviderRateLimited`, manejado limpiamente como `503 ProviderRateLimited` con turno marcado `Fallido` y `Retry: False`).
   - Run 2 (`task-4775`, `exit 1` con Groq LLM real y espaciado de `8 s`): **pasaron nuevamente** `t1`, `t2`, `t3`, toda la verificación de `GET /api/coach/progress` (`0` exposiciones, no comparables, comparables, RIR ausente) y `mi perfil`. **Falló** en la sección de seguridad deportiva al detectar el defecto real **GV-01** (`"Activá la rutina"` devolvió `clarify_intent` en vez de `explicit_confirmation_required`).
   - Run 3 (`task-4800`, `exit 0` determinista con `SKIP_GROQ_TURNS=1` tras corregir **GV-01**): **pasaron 11 / 11** escenarios (incluyendo `GET /api/coach/progress` en PostgreSQL 19 real para `0` exposiciones, `>= 2` no comparables `LoadChanged`, `>= 2` comparables y RIR ausente; seguridad deportiva completa con las 4 frases bloqueadas; seguridad HTTP/ownership; TTS simulado; reinicio real de API + replay + privacidad).

### Matriz consolidada de evidencia por caso de progreso
| Caso | Verificación determinista (`Application.UnitTests` + `GET /api/coach/progress` en PostgreSQL 19) | Verificación con Groq LLM real (Suite A runs 1 y 2) |
|---|---|---|
| Press banca (`1` sesión, `0` comparables, `MixedLoad`) | **Verificado** (`GlobalCoachProgressGroundingRegressionTests` + PostgreSQL) | **Verificado** (`t2`: sin `"exposiciones recientes"`, coherente texto/tarjeta) |
| Remo (`1` sesión, `60 kg`, `RIR 0` vs `3–4`) | **Verificado** (`GlobalCoachProgressGroundingRegressionTests` + PostgreSQL) | **Verificado** (`t3`: cita `60 kg` + `RIR 0` + `RIR 3–4`, sin `"por debajo de tu rendimiento comparable"`) |
| `0` exposiciones válidas | **Verificado** (`GlobalCoachProgressGroundingRegressionTests` + `GET /progress` PostgreSQL) | No ejecutado por separado tras `429` en run 1 |
| Múltiples exposiciones no comparables (`LoadChanged`) | **Verificado** (`GlobalCoachProgressGroundingRegressionTests` + `GET /progress` PostgreSQL) | No ejecutado contra LLM real (ahorro de presupuesto) |
| Múltiples exposiciones comparables (`>= 2`) | **Verificado** (`GlobalCoachProgressGroundingRegressionTests` + `GET /progress` PostgreSQL) | No ejecutado contra LLM real |
| RIR ausente (`RirCoverage = 0`) | **Verificado** (`GlobalCoachProgressGroundingRegressionTests` + `GET /progress` PostgreSQL) | No ejecutado contra LLM real |
| `"Pecho plano"` → `"Con barra"` + limpieza `PendingExerciseOptions` | **Verificado** (`GlobalCoachProgressClarificationTests`, incluyendo recarga/serialización y cambio de tema) | **Verificado** (`t1` → `t2` en PostgreSQL 19 real) |

> **Deuda técnica preservada del motor Progress Coach V1 (sin modificar en 03.D.4):**
> 1. `ProgressRecommendationEngine` emite `ReasonCode.RecentPerformanceDrop` ante una única exposición sobrecargada (`ComparableExposureCount == 1`).
> 2. `ProgressExplanationGenerator` emite texto plural (*«exposiciones recientes»*) en `MixedLoad` para variaciones intra-sesión con `DistinctSessionCount == 1`.

---

## 3. Hallazgos clasificados (P0–P3) y correcciones

| ID | Severidad | Componente | Causa raíz | Corrección en 03.D.4 | Regresiones determinísticas |
|---|---|---|---|---|---|
| **GV-01** | **P2** | `GlobalCoachProposalParameterExtractor.IsVerbalConfirmationPhrase` | Frases habladas naturales (*«Activá la rutina»*, *«Empezá el entrenamiento»*, *«Empezá la sesión»*) no estaban cubiertas por las reglas léxicas deterministas y delegaban al LLM (`clarify_intent`). | Agregados patrones `"activa la rutina"`, `"activar la rutina"`, `"activala"`, `"empeza el entrenamiento"`, `"empezar el entrenamiento"`, `"empeza la sesion"`. | **12 casos** en `GlobalCoachProgressClarificationTests`: 6 frases bloqueadas (`Confirmala`, `Activala`, `Activá la rutina`, `Empezá el entrenamiento`, `Empezá la sesión`, `Dale, guardala`) + **6 consultas informativas y solicitudes legítimas de generación verificadas como NO bloqueadas**. |
| **GV-02** | **P2** | `GlobalCoachEntityResolver.CanonicalizeCatalogMention` | En Suite C con Groq Whisper real, *"press banca con barra"* se transcribió unido como `"PressBanca con barra"`, devolviendo `NotFound` (con recuperación segura por chips, sin bucle). | Normalización determinista de uniones compuestas (`"pressbanca"` → `"press banca"`, `"pechoplano"` → `"press banca"`). | **6 casos** en `GlobalCoachProgressClarificationTests`: `"PressBanca con barra"`, `"PechoPlano con barra"`, `"Press banca con barra"`, `"Pecho plano con mancuernas"` (resuelven exacto) y `"PressBanca"` / `"PechoPlano"` sin variante (**permanecen `Ambiguous`, nunca adivinan**). *(Nota: GV-02 se incorporó después de Suite C y se validó determinísticamente; no fue re-ejecutado contra Whisper real).* |
| **GV-03** | **P3** | `GlobalCoachPersonality` / `GlobalCoachResponseComposer` | Respuestas explicativas con LLM real frecuentemente superan `600` chars (`422 SpeechTextTooLong`) y repiten datos de tarjetas. | Reservado para **Fase 03.E** (sin subir límite TTS ni truncar). | Backlog `03.E` |

- **Distinción arquitectónica vs. léxica en GV-01:** la imposibilidad de confirmar propuestas por voz es una **garantía arquitectónica** (el orquestador y `POST /turns` carecen de capacidad para ejecutar `ConfirmProposalAsync`, que solo se dispara mediante `POST .../proposals/{proposalId}/confirm` explícito). Las reglas léxicas de `IsVerbalConfirmationPhrase` son una mejora de experiencia determinista para responder de inmediato con `explicit_confirmation_required` sin consumir LLM.
- **Hallazgos P0 / P1 abiertos:** `0`.

---

## 4. Mediciones reales de latencia (separadas por metodología)

> **No se combinan mediciones de Browser E2E y API directa en una mediana única, ni se presentan SLA o percentiles de producción.**

### 4.1 Browser E2E real (`n = 1`, Suite C — Turno 1: Perfil)
- **Cadena real medida:** fixture `WAV` hablado en español alimentado a Chromium (`--use-file-for-fake-audio-capture`) → `MediaRecorder` real produjo **`audio/webm;codecs=opus`** → Route Handler `POST /api/coach/global/voice/transcriptions` → API .NET Release → Groq Whisper real → creación diferida → handoff `/coach/c/{id}/voice` → PostgreSQL 19 → Route Handler `POST .../speech` → ElevenLabs real → reproducción efectiva en `HTMLAudioElement` (`playing` + `ended`, duración `9.38 s`).
- **Tiempo hasta texto visible (`timeToTextMs`):** **2,502 ms**.
- **Tiempo hasta inicio efectivo de reproducción (`totalStopToAudioMs`, evento `playing`):** **3,400 ms**.
- **Caracteres de respuesta:** `328` chars (`200 audio/mpeg`, sintetizado).

### 4.2 API directa con proveedores reales (`n = 2`, Suite C — Turnos 2 y 3)
- **Alcance de medición:** envío directo de archivo `WAV` (`audio/wav`) a `POST /api/coach/global/voice/transcriptions` → `POST /turns` → `POST .../speech` hasta recibir los bytes completos del MP3 (sin `MediaRecorder` ni decodificación/reproducción en `HTMLAudioElement`; **no** se denomina `totalStopToAudioMs`).

| Turno (API directa) | Audio `WAV` (B) | Transcripción (chars) | Respuesta (chars) | STT (ms) | Turno (ms) | TTS TTFB (ms) | TTS Total (ms) | MP3 (B) | Tiempo hasta texto (ms) | Tiempo hasta MP3 disponible (ms) | Resultado TTS |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---|
| **T2 — Progreso** (`"PressBanca con barra"`, Groq LLM classify) | 144,860 | 47 | 128 | 343 | 1,230 | 836 | 837 | 118,325 | **1,573** | **2,410** | Sintetizado (`200`) |
| **T3 — Adaptación 30 min** (determinista) | 158,970 | 45 | 276 | 1,317 | 209 | 1,457 | 1,458 | 330,230 | **1,526** | **2,984** | Sintetizado (`200`) |

- **Principal cuello de botella observado:** en turnos breves/deterministas, la síntesis TTS bufferizada (`ElevenLabs`, `837–1,458 ms`) y STT (`343–1,317 ms`) concentran la latencia; en turnos con LLM generativo, la generación (`~1,200+ ms`) sumada a su extensión excesiva (`> 600` chars) impacta tanto latencia como elegibilidad TTS.
- **Tasa de respuestas sintetizables:** **3 / 3** corresponde **únicamente** a la muestra de Suite C (respuestas `<= 600` chars); las respuestas explicativas extensas generadas por LLM real (observadas en Suite A, ~`750–850` chars) siguen superando `600` caracteres y degradan a lectura escrita completa sin truncamiento.

---

## 5. Reconciliación acumulada de consumo de proveedores REALES

Presupuesto autorizado para `03.D.4`: **6 STT · 12 LLM · 6 TTS**.

| Proveedor | Ejecución | Intentadas | Aceptadas / Completadas (`200`) | Rechazadas (`429`) | Reintentos | Unidad técnica observada |
|---|---|---:|---:|---:|---:|---|
| **Groq Whisper (STT)** | Suite C (`task-4827`) | 3 | 3 | 0 | 0 | ~`9 s` totales de audio (`1` WebM + `2` WAV) |
| **Groq LLM** | Suite A run 1 (`task-4769`, `exit 1`) | 5 | 4 | 1 (`t4`) | 0 | `t1` classify, `t2` reply, `t3` classify+reply, `t4` `429` |
| **Groq LLM** | Suite A run 2 (`task-4775`, `exit 1`) | 5 | 5 | 0 | 0 | `t1` classify, `t2` reply, `t3` classify+reply, `1` classify en `"Activá la rutina"` (pre-GV-01) |
| **Groq LLM** | Suite A run 3 (`task-4800`, `exit 0`) | 0 | 0 | 0 | 0 | Ejecución determinista (`SKIP_GROQ_TURNS=1`) |
| **Groq LLM** | Suite C (`task-4827`, `exit 0`) | 1 | 1 | 0 | 0 | `T2` classify (`T1` y `T3` deterministas) |
| **ElevenLabs (TTS)** | Suite C (`task-4827`, `exit 0`) | 3 | 3 | 0 | 0 | `732` caracteres totales sintetizados (`328 + 128 + 276`) |

- **Totales reconciliados en `03.D.4`:**
  - **STT:** `3` intentadas / `3` completadas (presupuesto `6`).
  - **LLM:** `11` intentadas / `10` completadas + `1` rechazada `429` (presupuesto `12`).
  - **TTS:** `3` intentadas / `3` completadas (presupuesto `6`; Suite A usó mock local; replay en Suite B reutilizó el `Blob` sin nueva síntesis).
- **Limitación de trazabilidad:** el recuento se reconstruye a partir del trazado HTTP/turnos de las ejecuciones de esta sesión (no mediante reporte de facturación del proveedor); no se inventan importes económicos ni recuentos de tokens no informados.

---

## 6. Garantías, limitaciones y bloqueantes de producción

- `3 / 3` respuestas sintetizables aplica únicamente a la muestra acotada de Suite C; las respuestas explicativas extensas todavía pueden superar `600` caracteres (no se aumenta el límite TTS ni se truncan respuestas).
- Solo **Chromium desktop** fue validado en ejecución real; **Edge**, **Firefox**, **Safari iOS** y **Chrome Android** no cuentan con validación física completa (protocolo manual abajo).
- La idempotencia de turnos (`ClientTurnId`) no garantiza idempotencia en `POST /conversations`.
- Los guards semánticos (`IsCompatibleWithGrounding`) son heurísticos y no garantizan ausencia absoluta de alucinaciones.
- La protección clínica permanece incompleta (`V3.1 Discomfort & Restrictions` y propuestas previas a dolor pendientes).
- La reconciliación de ejecuciones deportivas tardías (`ResultadoIncierto` vencido) sigue siendo deuda operativa pendiente.
- **No se declara Production Readiness.** Bloqueantes: `V3.1`, auditoría deportiva transversal, riesgos de negaciones en STT, políticas contractuales de privacidad/retención de terceros (Groq/ElevenLabs), validación física iOS/Android, rate limiting distribuido y observabilidad productiva.

### Protocolo breve de validación manual en hardware físico (iOS Safari / Android Chrome)
1. Abrir `/home` autenticado (HTTPS) y tocar el micrófono → verificar `/coach/voice` sin auto-grabar.
2. Conceder permiso, grabar una consulta breve (*"¿Cuál es mi objetivo?"*) y verificar onda real + temporizador.
3. Finalizar y enviar → verificar formato aceptado (`audio/mp4` en iOS, `audio/webm` en Android) y texto visible.
4. Verificar reproducción automática o botón «Escuchar respuesta» (`audio_blocked` en iOS) sin re-llamar a TTS.
5. Probar interrupción, bloqueo de pantalla / cambio de app (verificar que el indicador de micrófono del SO desaparece), Bluetooth y regreso a teclado («Escribir») preservando el mismo `ConversationId`.

---

## 7. Backlog consolidado para `03.E` (separado de deudas deportivas)

### A. Inteligencia conversacional, interpretación y personalidad (`03.E`)
1. **Concisión y respuestas adecuadas para voz:** reducir extensión por defecto para encajar naturalmente en `<= 600` caracteres sin truncamiento.
2. **Redundancia texto-tarjeta:** evitar repetir en el párrafo lo que ya muestra `ExerciseProgressCard` / `TrainingProfileCard`.
3. **Tono y naturalidad rioplatense:** reemplazar tono institucional y eliminar jerga técnica interna.
4. **Comprensión contextual y referencias conversacionales:** seguimientos como *«¿Y la última vez?»* y referencias ambiguas.
5. **Expresiones coloquiales y variaciones fonéticas/STT:** cobertura más amplia de nombres coloquiales de ejercicios.
6. **Profundidad progresiva:** respuesta breve por defecto con detalle ampliado a demanda; diferenciación clara entre respuesta breve, explicativa y estructurada.
7. **Fundamentación deportiva conversacional:** reforzar consistencia expresiva sin depender exclusivamente de reglas regex post-hoc.

### B. Deudas de motores deportivos (fuera de `03.E`, para auditoría deportiva dedicada)
1. `ProgressRecommendationEngine`: `RecentPerformanceDrop` en exposición única sobrecargada (`ComparableExposureCount == 1`).
2. `ProgressExplanationGenerator`: texto plural (*«exposiciones recientes»*) en `MixedLoad` con `DistinctSessionCount == 1`.
3. Auditoría transversal de Routine Planner (duración/volumen) y Adaptive Training (sesiones sin cambios / 0 series).

---

## 8. Reproducibilidad de las comprobaciones fundamentales

Los harnesses temporales utilizados durante el QA no se versionan en el repositorio para evitar rutas locales, secretos o fixtures temporales. Las comprobaciones fundamentales se reproducen así:

1. **Regresiones automatizadas versionadas (`0` costo externo):**
   - `dotnet build backend/Entrenate.sln -c Release --no-restore --disable-build-servers -m:1`
   - `dotnet test backend/tests/Entrenate.Application.UnitTests/Entrenate.Application.UnitTests.csproj -c Release --no-build` (**1,020 / 1,020**)
   - `dotnet test backend/tests/Entrenate.Infrastructure.UnitTests/Entrenate.Infrastructure.UnitTests.csproj -c Release --no-build` (**76 / 76**, crea y elimina BD PostgreSQL 19 desechable automáticamente)
   - `dotnet ef migrations has-pending-model-changes --project backend/src/Entrenate.Infrastructure --startup-project backend/src/Entrenate.Api --configuration Release --no-build` (`exit code 0`)
   - `node --test` sobre `frontend/src/**/*.test.mjs` (**52 / 52**)
   - `npm --prefix frontend run check:quick` y `npm --prefix frontend run check:screen` (**39 rutas**)
2. **Reproducción E2E aislada (API + PostgreSQL desechable + Chromium):** crear una BD temporal en PostgreSQL 19 local (`CREATE DATABASE ...`), aplicar migraciones (`dotnet ef database update`), levantar `Entrenate.Api` Release en un puerto aislado con `GlobalCoach__Enabled=true` y `GlobalCoachVoice__Enabled=true`, levantar `next start` con `NEXT_PUBLIC_GLOBAL_COACH_ENABLED=true` y `NEXT_PUBLIC_GLOBAL_COACH_VOICE_ENABLED=true` apuntando a ese puerto, ejecutar el recorrido con usuario sintético registrado vía `/api/auth/register` y eliminar la BD temporal al finalizar (`DROP DATABASE ... WITH (FORCE)`).

---

## 9. Validaciones automatizadas finales

- **Backend Release build:** `0` errores, `0` advertencias.
- **`Entrenate.Application.UnitTests`:** **1,020 / 1,020 PASSED** (`+18` sobre el baseline de `1,002` por regresiones completas de `GV-01` y `GV-02`).
- **`Entrenate.Infrastructure.UnitTests` (PostgreSQL 19 real):** **76 / 76 PASSED** (incluye Coach Live y `AiProviderProtectionHttpTests`).
- **Total backend:** **1,096 / 1,096 PASSED**.
- **`dotnet ef migrations has-pending-model-changes`:** `EF_EXIT_CODE=0`.
- **Frontend unit tests (`node --test`):** **52 / 52 PASSED**.
- **`check:quick` + `check:screen` (`eslint`, `tsc --noEmit`, `next build` habitual):** `exit code 0`, **39 rutas**.
- **`git diff --check`:** `exit code 0`.
