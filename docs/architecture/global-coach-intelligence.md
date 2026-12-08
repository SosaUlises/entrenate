# Entrenate — Arquitectura de Inteligencia Conversacional Global Coach (Fase 03.E.0)

**Rama:** `feat/redesign`  
**Baseline verificado:** `fb57929` (working tree limpio al inicio; resultados heredados acreditados: `1,020` Application + `76` Infrastructure = `1,096` backend, `52` frontend, `39` rutas, `0` migraciones pendientes).  
**Estado:** **CERRADA Y APROBADA (`03.E.0`) — Autorizada la implementación exclusiva de `03.E.1 — Contextual Intelligence`.**  
**Principio rector:** Evolucionar la inteligencia conversacional, continuidad y fundamentación del **Global Coach único existente** sin construir otro asistente, otro orquestador, memoria permanente entre hilos, RAG ni modificar motores deportivos en esta fase.

---

## 1. Inventario real de arquitectura conversacional

| Componente | Ubicación real | Responsabilidad | Entradas / Salidas | Dependencias | Determinista vs. LLM | Límites y problemas conocidos | Pruebas existentes |
|---|---|---|---|---|---|---|---|
| **GlobalCoachOrchestrator** | `Application/Coach/GlobalCoach/Orchestration/GlobalCoachOrchestrator.cs` | Ciclo de turno: reserva en tx corta → contexto + routing + handler + composición fuera de tx → persistencia atómica condicional por `AttemptId`. | `(convId, clientTurnId, userMessage)` → `GlobalCoachTurnResponseDto` | `ConversationService`, `ContextBuilder`, `IntentRouter`, `CapabilityDispatcher`, `ResponseComposer`, `ModelOptions`, `ProposalService?` | 100 % determinista (delega LLM a Router y Composer). | `TotalTurnBudgetSeconds=45 < Lease=60`; `MaxSerializedChars=8000`. **Gap:** `GlobalCoachPersistedTurnPayload.Serialize` no chequea `Proposal` si `StructuredContent`/`Clarification`/`Handoff` son `null`; siempre sobrescribe `UpdatedState` completo (`updateStructuredState: true`). | `GlobalCoachOrchestratorTests` (9), `GlobalCoachProposalOrchestrationTests` (11) |
| **GlobalCoachIntentRouter** | `Application/Coach/GlobalCoach/Orchestration/GlobalCoachIntentRouter.cs` | Enrutamiento híbrido de 13 intenciones cerradas (`TryRouteDeterministically` → fallback `ClassifyAsync`). | `(userMessage, snapshot, modelContext, contextWindow)` → `GlobalCoachRoutingDecision` | `IGlobalCoachModelProvider` | Determinista en pasos `0, 0b, 1, 1b–1e, 2–5`; delega a LLM el resto. | **Gaps:** (1) `select_routine_day` solo excluye `perfil`/`registra` (atrapa `"mi rutina"` / `"ver historial"`); (2) Step 1c chequea `minutos` pero no `"media hora"`/`"una hora"`; (3) Step 4 no cubre `"¿Me conviene subir el peso?"`; (4) `SelectedExerciseId` y `ActiveIntent` no se envían explícitos al clasificador. | `OrchestratorTests`, `GroundingAndQualityTests`, `ProgressClarificationTests`, `RoutineConstraintGuardTests` |
| **GlobalCoachEntityResolver** | `Application/Coach/GlobalCoach/Orchestration/GlobalCoachEntityResolver.cs` | Resolución autorizada contra catálogo/rutina/sesiones de ejercicios, días de rutina y sesiones completadas. | `(mention, snapshot, structuredState)` → `ExerciseResolutionResult` / `RoutineDayResolutionResult` / `CompletedSessionContext?` | `IExerciseRepository`, `IGlobalCoachContextBuilder` | 100 % determinista (rechaza GUIDs inventados, estrecha `PendingExerciseOptions`, alias canónicos + tokens `>= 4` chars, prioriza rutina activa, máx. 4 opciones). | Cobertura coloquial acotada a `press banca` / `press inclinado` y uniones Whisper (`pressbanca`/`pechoplano`). | `GlobalCoachProgressClarificationTests` (15+) |
| **GlobalCoachCapabilityDispatcher** | `Application/Coach/GlobalCoach/Orchestration/GlobalCoachCapabilityHandlers.cs` | Ejecuta las 13 capacidades, construye `StructuredContent`, `Clarification`, `Handoff`, `Proposal` y `UpdatedState`. | `(convId, turnId, routing, userMessage, snapshot, modelContext, currentState)` → `GlobalCoachCapabilityExecutionResult` | `ContextBuilder`, `EntityResolver`, `ISender`, `ProposalService?`, `EquipmentRepo?`, `ExerciseRepo?` | 11/13 intenciones usan `SkipLlmComposer=true`; solo `GeneralGuidance` y `ProgressQuery` (con `ValidExposureCount > 0` y `!IsDirectEffortQuestion`) usan LLM. | **Gaps:** (1) `ActiveRoutine`/`History` duplican el array completo de `Highlights` en `turn.answer` (`>600` chars TTS); (2) `proposal.Diagnostics` omitidos en `turn.answer`; (3) `clarify_routine_focus` pierde el músculo en el turno siguiente; (4) adaptación sin minutos en rutina de 1 día genera propuesta con `AvailableMinutes=null`; (5) `HasMultipleIntents` no se adjunta a respuestas LLM. | `OrchestratorTests`, `ProposalOrchestrationTests`, `ProgressClarificationTests`, `RoutineConstraintGuardTests` |
| **GlobalCoachContextBuilder & ReadStore** | `Application/Coach/GlobalCoach/Context/GlobalCoachContextBuilder.cs`, `Infrastructure/.../GlobalCoachContextReadStore.cs` | Proyección base acotada (`4` queries `AsNoTracking`: perfil, rutina activa, sesión activa, última completada) + carga on-demand; sanitiza PII/UUIDs para `ModelContext`. | `userId` → `GlobalCoachSnapshot` / `GlobalCoachModelContext` | `EntrenateDbContext`, repositorios | 100 % determinista. | `MaxInputContextChars=10_000`, `MaxEntityNameChars=80`, máx. `7` días base, `20` ejercicios, `30` equipos, `5` sesiones historial. | `GlobalCoachContextBuilderTests` (11), `GlobalCoachContextReadStoreQueryTests` (4) |
| **GlobalCoachResponseComposer & Personality** | `Application/.../GlobalCoachResponseComposer.cs`, `GlobalCoachPersonality.cs` | Compone texto final (determinista o LLM), sanitiza 27 tokens internos y aplica `IsCompatibleWithGrounding`. | `(capabilityResult, userMessage, contextWindow)` → `string` | `IGlobalCoachModelProvider`, `PersistenceOptions` | Determinista si `SkipLlmComposer`; LLM + guard heurístico si no. | `MaxCoachResponseChars=8000`. Prompt pide `"2 o 3 párrafos breves"` (choca con `MaxSpokenChars=600` TTS) y no evita repetir tarjetas. | `GlobalCoachGroundingAndQualityTests` (17) |
| **GlobalCoachProgressGrounding** | `Application/.../GlobalCoachProgressGrounding.cs` | Separa disponibilidad RIR, intensidad vs. objetivo, comparabilidad y tendencia; genera `StructuredSubtitle`/`Highlights`, fallback determinista y guard heurístico. | `(exerciseName, progress, exposures)` → `GlobalCoachProgressGroundingBundle` | Ninguna (puro) | 100 % determinista (guardia heurística post-LLM basada en 8 regex). | `GroundedFactsForModel` no incluye series individuales (peso/reps por serie) ni fecha de última sesión; regex no son verificación semántica formal. | `GlobalCoachProgressGroundingRegressionTests` (7), `GroundingAndQualityTests` (17) |
| **GlobalCoachRoutineConstraintGuard** | `Application/.../GlobalCoachRoutineConstraintGuard.cs` | Bloquea restricciones no soportadas en planificación (dolor/lesión, desajuste perfil, exclusiones, foco muscular). | `(userMessage, snapshot, currentState)` → `RoutineConstraintGuardResult` | Ninguna (puro) | 100 % determinista (24 keywords seguridad, 27 musculares). | Léxico determinista no cubre paráfrasis arbitrarias; seguridad en `Adaptive Training` solo mitiga menciones explícitas (no `V3.1`). | `GlobalCoachRoutineConstraintGuardTests` (15) |
| **GlobalCoachProposalParameterExtractor** | `Application/.../GlobalCoachProposalParameterExtractor.cs` | Bloqueo léxico de confirmaciones verbales (`GV-01`), detección de aceptación de perfil y extracción de parámetros adaptativos. | `userMessage` → `bool` / parámetros adaptativos | Ninguna (puro) | 100 % determinista. | `HasUnsupportedCondition` siempre `false`; depende de regex para equipamiento/exclusiones. | `ProposalOrchestrationTests`, `ProgressClarificationTests` |
| **GlobalCoachStructuredState** | `Application/.../GlobalCoachStructuredState.cs` | Estado conversacional tipado y versionado (`SchemaVersion=1`) persistido como JSON acotado (`<= 4000` chars). | `SerializeAndValidate` / `DeserializeSafe` | Ninguna (puro) | 100 % determinista. | No guarda el músculo pendiente de `clarify_routine_focus`, ni intención/parámetros parciales de duración sin aclarar, ni última capacidad diferenciada. | `GlobalCoachConversationServiceTests` (12) |
| **ConversationStore & ProposalStore** | `Infrastructure/.../GlobalCoachConversationStore.cs`, `GlobalCoachProposalStore.cs` | Persistencia PostgreSQL 19, bloqueo `FOR UPDATE` por conversación, idempotencia `ClientTurnId`, lease `60 s`, expiración propuesta `30 min`, retención `90 d`, reconciliación. | Comandos/queries de persistencia | `EntrenateDbContext` | 100 % determinista. | `POST /conversations` sin idempotencia propia; `ResultadoIncierto` vencido diferido en purga. | `ConversationServiceTests` (12), `ConversationPostgreSqlTests` (9), `ProposalPostgreSqlTests` (6) |
| **GroqGlobalCoachModelProvider** | `Infrastructure/.../GroqGlobalCoachModelProvider.cs` | Cliente HTTP `POST responses` (clasificación `json_schema` `strict: true` + generación libre) protegido por `AiProviderHttpHandler`. | `ClassificationRequest` / `ReplyRequest` | `HttpClient`, `GroqSettings`, `ModelOptions` | 100 % delegación a Groq (`24/300s` usuario, `2` concurrentes). | `ClassifierMaxOutputTokens=320` (`12s`, 1 retry); `ReplyMaxOutputTokens=900` (`25s`, 1 retry duplicando hasta `2048` — fomenta respuestas extensas). | `GroqGlobalCoachModelProviderTests` (3) |

---

## 2. Pipeline efectivo y conteo de llamadas LLM

```mermaid
flowchart TD
    A["POST /turns (clientTurnId, message)"] --> B["ConversationStore.BeginTurnAsync (FOR UPDATE + Idempotencia)"]
    B -->|Replay| R["Hydrate Proposal + Return Persisted"]
    B -->|Reserved| C["ContextBuilder: BaseSnapshot (4 SQL) + ModelContext (sin PII/UUID) + RecentTurns (<=6)"]
    C --> D{"IntentRouter.TryRouteDeterministically"}
    D -->|Match determinista| F["CapabilityDispatcher.ExecuteAsync"]
    D -->|Sin match| E["Groq ClassifyAsync (LLM #1, json_schema strict)"] --> F
    F --> G{"SkipLlmComposer || GroundedFacts == null?"}
    G -->|Sí (11/13 intenciones + casos deterministas)| H["SanitizeCoachAnswer (DeterministicFallback)"]
    G -->|No (GeneralGuidance / ProgressQuery con datos)| I["Groq GenerateReplyAsync (LLM #2)"]
    I --> J{"IsCompatibleWithGrounding?"}
    J -->|Compatible| K["Sanitized LLM Answer"]
    J -->|Contradicción| H
    H --> L["ConversationStore.CompleteTurnAsync (Atomic Turn + State + Proposal)"]
    K --> L
```

### Llamadas LLM por turno (excluyendo reintentos acotados)
- **0 llamadas LLM:** rutas deterministas a `TrainingProfileQuery`, `ActiveRoutineQuery`, `TrainingScheduleQuery`, `TrainingHistoryQuery`, `PostSessionReview`, `ActiveSessionQuery`, `ActiveSessionHandoff`, `RoutinePlanning`, `SessionAdaptation`, bloqueo verbal `ClarificationNeeded`, y seguimientos deterministas de `ProgressQuery` que terminan en `Ambiguous`/`NotFound`/`IsDirectEffortQuestion`/`ValidExposureCount == 0`.
- **1 llamada LLM (solo Clasificador):** entrada no determinista que cae en cualquiera de las capacidades `SkipLlmComposer = true` (o `ProgressQuery` sin datos / directo de esfuerzo).
- **1 llamada LLM (solo Composer):** `GeneralGuidance` conceptual determinista (Step 0) o seguimiento determinista de `ProgressQuery` con datos (`ValidExposureCount > 0`, `!IsDirectEffortQuestion`).
- **2 llamadas LLM (Clasificador + Composer):** `GeneralGuidance` abierto o `ProgressQuery` cold-start / seguimiento no cubierto (ej. `"¿Me conviene subir el peso?"`) con `ValidExposureCount > 0`.

---

## 3. Auditoría de prompts activos (sin modificar)

| Prompt | Ubicación | Qué contiene hoy | Problemas diagnosticados |
|---|---|---|---|
| **ClassifierInstructions** | `GroqGlobalCoachModelProvider.cs:68-86` | 13 reglas breves de clasificación + defensa contra prompt injection + `json_schema` estricto (`6` propiedades). | No recibe `ActiveIntent` ni `SelectedExerciseId` explícitos; no instruye cómo resolver referencias cortas (`"¿Y la última vez?"`, `"Media hora"`, `"Pero que sea de cuatro días"`) apoyándose en `recentTurns`. |
| **BuildReplySystemInstructions** | `GlobalCoachPersonality.cs:12-31` | Identidad rioplatense, voseo, reglas de principiante, 2–3 párrafos breves, lista negra de tecnicismos, reglas de RIR/rendimiento/seguridad. | **(1) Causa directa de extensión > 600 chars:** pide *"2 o 3 párrafos breves"*, que en español suele generar `650–900` caracteres (`422 SpeechTextTooLong`); **(2) Redundancia texto-tarjeta:** no sabe si hay tarjeta estructurada acompañando la respuesta ni instruye a no repetir sus métricas; **(3) Tono institucional:** acumulación de 14 reglas negativas produce respuestas cautelosas y repetitivas; **(4) Reintento expansivo:** `GenerateReplyAsync` duplica `ReplyMaxOutputTokens` hasta `2048`. |
| **GroundedFactsForModel (Progress)** | `GlobalCoachProgressGrounding.cs:589-646` | 13 campos JSON (`ejercicio`, conteos, `reglasDeFundamentacion`, `cargaEstableUltimaSesionKg`, RIR, `resumenMotor`, `recomendacionMotor`, `motivoMotor`). | Incluye `resumenMotor` + `recomendacionMotor` + `motivoMotor` que el LLM tiende a parafrasear extensamente en 3 párrafos; carece de detalle de series/reps/fecha de la última sesión (impide responder bien `"¿Y la última vez?"`). |

---

## 4. Matriz de capacidades actuales (13 intenciones)

| Intención | Estado | Entidades / Contexto | Tarjeta (`kind`) | Handoff / Propuesta | Limitaciones (Orquestador vs. Motor deportivo) |
|---|---|---|---|---|---|
| `TrainingProfileQuery` | **Soportado** | Perfil base | `training_profile` | `/profile` si falta | Orquestador: respuesta general repite tarjeta; `ExperienceLevel`/`PreferredDays`/`Environment` faltan en tarjeta. |
| `ActiveRoutineQuery` | **Soportado** | Rutina activa + `GetRoutineDetailAsync` | `routine_summary` | `/coach/routines` si falta | Orquestador: serializa todos los días y ejercicios en `turn.answer` (duplicación 100 % y riesgo `>600` chars TTS). |
| `TrainingScheduleQuery` | **Soportado** | Rutina activa | `routine_summary` | `/routines` si falta | Orquestador: duplicación alta con tarjeta; no asume día actual por timezone UTC (correcto pero verboso). |
| `TrainingHistoryQuery` | **Soportado** | `GetRecentCompletedSessionsAsync` (máx. 5) | `recent_history` | `/history` | Orquestador: serializa lista completa con fechas en `turn.answer` (duplicación + riesgo TTS). |
| `ProgressQuery` | **Parcialmente soportado** | Ejercicio (catálogo) + `GetCoachProgressQuery` + `RecentExposures` | `exercise_progress` | Ninguno | Orquestador: seguimientos como `"¿Me conviene subir el peso?"` dependen del LLM; `"¿Y la última vez?"` carece de series/reps en `GroundedFacts`. **Motor Progress V1:** `RecentPerformanceDrop` en 1 sesión sobrecargada y plural en `MixedLoad`. |
| `PostSessionReview` | **Soportado** | Última sesión completada + `GetPostSessionCoachSummaryQuery` | `post_session_summary` | `/history/{id}` | Orquestador: resuelve solo última sesión o referencia previa; preguntas específicas como *"el de ayer"* por fecha exacta no están soportadas. |
| `ActiveSessionQuery` | **Soportado** | Sesión `EnCurso` | Ninguna | `/training` | Soportado determinísticamente. |
| `ActiveSessionHandoff` | **Soportado** | Sesión `EnCurso` | Ninguna | `/training` o `/routines` | Soportado (deriva a Live Coach / Training sin mutar). |
| `RoutinePlanning` | **Parcialmente soportado** | Perfil + `RoutineConstraintGuard` + `GenerateRoutineProposalQuery` | `routine_proposal` | Propuesta (`/proposals/{id}`) | **Motor Routine Planner:** no personaliza por foco muscular, exclusiones de ejercicios ni días/duración distintos al perfil guardado. Orquestador: `clarify_routine_focus` pierde el músculo en el turno 2. |
| `SessionAdaptation` | **Parcialmente soportado** | Rutina activa + día + `ExtractAdaptiveParameters` + `GenerateSessionAdaptationProposalQuery` | `session_adaptation_proposal` | Propuesta (`/proposals/{id}`) | Orquestador: `"Hoy tengo menos tiempo"` en rutina de 1 día no pregunta minutos; `proposal.Diagnostics` no salen en `turn.answer`; `select_routine_day` atrapa cambios de tema cortos. **Motor:** no soporta clínica `V3.1`. |
| `GeneralGuidance` | **Soportado** | `ModelContext` (sin PII) | Ninguna | Ninguno | Orquestador/Prompt: respuestas frecuentemente `> 600` chars y tono institucional. |
| `ClarificationNeeded` | **Requiere aclaración** | `currentState` | Ninguna | Ninguno | Bloqueo verbal determinista (`GV-01`) + aclaración genérica. |
| `OutOfScope` | **No soportado (honesto)** | Ninguno | Ninguna | Ninguno | Rechaza nutrición detallada, diagnósticos médicos y temas ajenos con seguridad conservadora. |

---

## 5. Auditoría de continuidad contextual y estrategia de estado recomendada

### Diagnóstico de los 5 recorridos evaluados
1. **Progreso (`"¿Cómo vengo en remo con barra?"` → `"¿Y la última vez?"` → `"¿Me conviene subir el peso?"`):**
   - `"¿Y la última vez?"` **sí** conserva `SelectedExerciseId` vía Step 4 (`StartsWith("y la ")`), pero `GroundedFactsForModel` no incluye el detalle de series/reps/fecha de esa sesión.
   - `"¿Me conviene subir el peso?"` cae al clasificador LLM; si se clasifica como `GeneralGuidance`, borra `SelectedExerciseId`.
2. **Planificación (`"Preparame una rutina"` → `"Pero que sea de cuatro días"`):**
   - Si el perfil no es de 4 días, `RoutineConstraintGuard` detecta `ProfileMismatch` correctamente y explica que debe actualizar el perfil o usar el perfil actual (no promete personalización inexistente).
   - **Bug detectado:** si el turno 1 activó `clarify_routine_focus` (*"Rutina de piernas"*), al responder *"Entrenar hoy"* el handler pierde el músculo `"piernas"` porque re-parsea solo el último mensaje.
3. **Adaptación (`"Hoy tengo menos tiempo"` → `"Media hora"` → `"Tren superior A"`):**
   - En rutina multi-día **sí** conserva `AvailableMinutes = 30` y resuelve `"Tren superior A"` al turno 3.
   - En rutina de 1 día, `"Hoy tengo menos tiempo"` genera propuesta sin pedir minutos (`AvailableMinutes = null`); fuera de `select_routine_day`, `"Media hora"` no dispara Step 1c porque Step 1c solo busca `"minutos"`.
4. **Desambiguación (`"Pecho plano"` → `"Con barra"`):** **funciona correctamente** gracias a `PendingExerciseOptions` (validado en `03.D.3` y `03.D.4`).
5. **Cambio de tema:** `select_exercise` sale limpiamente; **`select_routine_day` (Step 1b) tiene un hueco** al excluir solo `perfil` y `registra`.

### Estrategia recomendada de estado conversacional (Mínima y compatible)
- **Alternativa descartada:** memoria permanente entre conversaciones, RAG, base vectorial, frameworks de agentes o historial ilimitado en prompt (rompen aislamiento, privacidad y presupuesto de tokens).
- **Solución mínima recomendada (pendiente aprobación para `03.E.1`):** extender de forma aditiva y retrocompatible `GlobalCoachStructuredState` (`SchemaVersion = 1`, `DefaultIgnoreCondition = WhenWritingNull`, `0` migraciones, dentro del límite actual de `4,000` chars):
  - `PendingMuscleFocus` (`string?`): preserva el músculo mencionado durante `clarify_routine_focus`.
  - `PendingAdaptationReason` (`string?`): permite pedir minutos explícitamente ante `"Hoy tengo menos tiempo"` en rutinas de 1 día.
  - `LastCompletedCapability` (`string?`): distingue la última capacidad efectiva de `ActiveIntent` sin contaminar cambios de tema.
  - **Reglas de ciclo de vida:** aislamiento estricto por `(UsuarioId, ConversacionId)`, limpieza inmediata de campos `Pending*` al resolver o cambiar de tema, re-validación obligatoria de toda referencia (`SelectedExerciseId`, `SelectedRoutineDayId`, `ActiveProposalId`) contra PostgreSQL en cada turno (las referencias en estado nunca otorgan autorización ni sustituyen el estado deportivo actual).

---

## 6. Comprensión del lenguaje cotidiano y fundamentación deportiva

### División de responsabilidades para lenguaje cotidiano (sin lista infinita de aliases)
1. **LLM Clasificador (`ClassifyAsync`):** responsable de entender lenguaje coloquial, voseo, paráfrasis, negaciones, referencias anafóricas (`"ese mismo"`, `"no, el otro"`, `"el de ayer"`, `"tengo poco tiempo"`) apoyándose en `recentTurns` y en `ActiveIntent` / `SelectedExerciseName` (sin UUIDs). **Prohibido** que el modelo devuelva IDs de base de datos.
2. **Normalización determinista acotada (`GlobalCoachEntityResolver` / `ProposalParameterExtractor`):** solo para formas muy frecuentes/errores sistemáticos de STT (`pressbanca`, `media hora`, `una hora`) y extracción segura de restricciones/negaciones críticas (`sin sentadillas`, dolor/lesión).
3. **Resolvedor autorizado (`GlobalCoachEntityResolver`):** siempre valida contra el catálogo real y la rutina del usuario; ante cualquier ambigüedad, devuelve `Ambiguous` y solicita aclaración en lugar de adivinar.

### Fundamentación deportiva más allá de regex
- **Qué debe seguir siendo determinista:** todos los cálculos deportivos, conteos de sesiones, comparabilidad, clasificación de RIR vs. objetivo, bloqueo de confirmaciones verbales, guard de restricciones y subtítulos/métricas de tarjetas (`StructuredContent`).
- **Qué puede redactar el LLM:** explicación educativa (`GeneralGuidance`) y redacción natural/concisa de resultados de progreso (`ProgressQuery` cuando hay datos) a partir de **hechos estructurados cerrados** (incluyendo detalle resumido de última sesión para `"¿Y la última vez?"`).
- **Evolución propuesta para `03.E.2` (pendiente aprobación):** en lugar de depender únicamente de regex sobre prosa libre, emitir un contrato de hechos con `allowedClaims` y `forbiddenClaims` explícitos + `responseMode` (`brief` / `structured` / `explanatory` / `safety`), manteniendo `IsCompatibleWithGrounding` como red de seguridad heurística (nunca presentada como garantía formal absoluta).

---

## 7. Deudas de motores deportivos (separadas de `03.E`)

| Deuda del motor | Impacto en Global Coach | Mitigación actual | Riesgo para otros consumidores | Prioridad | Requiere fase deportiva dedicada |
|---|---|---|---|---|---|
| `ProgressRecommendationEngine`: `RecentPerformanceDrop` en 1 sesión sobrecargada | Contradecía ausencia de tendencia en `Remo con barra` | Mitigado en `GlobalCoachProgressGrounding` (`03.D.3`) | **Alto** — afecta Progress Coach directo (`/coach/progress`) | Alta | Sí |
| `ProgressExplanationGenerator`: texto plural en `MixedLoad` con `1` sesión | Decía *"exposiciones recientes"* con `1` sesión | Mitigado en `GlobalCoachProgressGrounding` (`03.D.3`) | **Medio** — afecta Progress Coach directo | Media | Sí |
| Auditoría de Routine Planner (duración vs. objetivo, volumen semanal, RIR principiante) | Genera advertencias frecuentes en propuestas globales | Advertencias visibles en tarjeta y revisión | **Alto** — afecta `/coach/routines` | Alta | Sí |
| Auditoría de Adaptive Training (sesiones sin cambios, `0` series) | Genera propuestas sin cambios efectivos | Presentación «Entrenamiento sin cambios» (`03.C.4`) | **Medio** — afecta `/coach/adaptive-training` | Media | Sí |
| `V3.1 Discomfort & Restrictions` | Bloqueo conservador sin adaptación clínica ni invalidación de propuestas previas a dolor | `SafetyConservativeBlock` en Routine y Adaptation | **Alto** — bloqueante de producción | Alta | Sí (`V3.1`) |

---

## 8. Roadmap técnico propuesto (`03.E.1` – `03.E.4`)

> **Ajuste de orden recomendado:** mantener el orden `03.E.1 → 03.E.2 → 03.E.3 → 03.E.4`, ya que mejorar la continuidad contextual (`03.E.1`) y los hechos grounded (`03.E.2`) antes de reescribir la personalidad y concisión (`03.E.3`) evita enmascarar errores de datos o contexto con mejor redacción.

| Subfase | Alcance concreto | Dependencias | Archivos previstos | Riesgos principales | Criterios de aceptación y cierre |
|---|---|---|---|---|---|
| **03.E.1 — Contextual Intelligence** | Arreglar Step 1b (`select_routine_day` topic-switch), Step 1c (`media hora`/`una hora`), Step 4 (`¿Me conviene subir el peso?`), `PendingMuscleFocus` en `clarify_routine_focus`, pregunta de minutos en adaptación de 1 día, pasar contexto de entidad activa (sin UUIDs) al clasificador y enriquecer `GroundedFactsForModel` con resumen de última sesión para `"¿Y la última vez?"`. | Aprobación de `03.E.0` | `GlobalCoachStructuredState.cs`, `GlobalCoachIntentRouter.cs`, `GlobalCoachCapabilityHandlers.cs`, `GlobalCoachEntityResolver.cs`, `GroqGlobalCoachModelProvider.cs` + tests | Contaminar cambios de tema con estado residual; romper compatibilidad JSON de hilos previos. | 100 % de tests contextuales multi-turno pasando, `0` migraciones, `0` regresiones en `1,096` pruebas backend. |
| **03.E.2 — Grounded Responses** | Contrato `allowedClaims`/`forbiddenClaims` en `GroundedFacts`, incluir advertencias críticas de propuestas (`proposal.Diagnostics`) en `turn.answer` para Global Voice, desacoplar texto de `ActiveRoutine`/`TrainingHistory` para no volcar arrays completos de `Highlights` en `turn.answer`, arreglar `parseRoutineDayHighlight` en frontend. | `03.E.1` | `GlobalCoachProgressGrounding.cs`, `GlobalCoachCapabilityHandlers.cs`, `GlobalCoachResponseComposer.cs`, `global-coach-structured.ts` + tests | Perder información esencial en modo voz si se recorta demasiado `turn.answer`. | `0` contradicciones texto-tarjeta, advertencias presentes en texto y tarjeta, pruebas determinísticas en verde. |
| **03.E.3 — Coach Personality & Response Design** | Aplicar especificación de [`docs/design/coach-personality.md`](../design/coach-personality.md): política de 5 modalidades (Breve, Estructurada, Explicativa, Seguridad, Propuesta), voseo rioplatense natural sin tono institucional, reducir longitud objetivo para encajar naturalmente en `<= 600` chars TTS sin truncamiento ni segunda llamada LLM, ajustar `ReplyMaxOutputTokens` y reintento expansivo. | `03.E.2` | `GlobalCoachPersonality.cs`, `GlobalCoachResponseComposer.cs`, `GroqGlobalCoachModelProvider.cs`, `GlobalCoachCapabilityHandlers.cs` + tests | Que un tono más cercano debilite límites de seguridad o invente consejos; respuestas demasiado secas. | Mejora verificada en tasa sintetizable `<= 600` chars, `0` degradaciones de seguridad, pruebas determinísticas en verde. |
| **03.E.4 — Conversational Evaluation & QA** | Ejecutar el dataset de 75 casos de [`docs/qa/03e-conversational-evaluation-plan.md`](../qa/03e-conversational-evaluation-plan.md): batería determinística completa + muestra controlada con proveedores reales (presupuesto aprobado previamente) comparando antes/después en texto y voz. | `03.E.3` | `docs/qa/03e4-conversational-evaluation-report.md` + suites de regresión | Cuotas/429 de Groq durante evaluación; sobreajuste al dataset. | Evidencia comparativa antes/después, `100 %` garantías de seguridad en verde, `0` P0/P1 abiertos. |

---

## 9. Decisiones aprobadas vs. pendientes de aprobación

- **Aprobadas (vigentes):**
  - Arquitectura única de Global Coach y Global Voice; separación interpretación LLM vs. ejecución determinista; confirmación explícita de propuestas (nunca por voz); `MaxSpokenChars = 600` sin truncamiento ni segunda llamada LLM de resumen; sin memoria permanente entre hilos ni RAG; motores deportivos sin tocar durante `03.E`.
  - Extensión aditiva mínima y retrocompatible de `GlobalCoachStructuredState` (`SchemaVersion = 1`, `0` migraciones).
  - Dataset sintético versionado de 75 casos (incluyendo 22 multi-turno y 7 de seguridad/adversariales) con materialización progresiva desde `03.E.1`.
  - Composición única texto + voz sin modalidades distintas en el contrato HTTP durante `03.E`.
- **Diferidas a subfases posteriores:**
  1. `allowedClaims` / `forbiddenClaims` / `responseMode` y advertencias de propuestas en `turn.answer` (`03.E.2`).
  2. Optimización de personalidad, concisión y `ReplyMaxOutputTokens` (`03.E.3`).
  3. Presupuesto acotado de llamadas reales a Groq/ElevenLabs sujeto a confirmación previa (`03.E.4`).

---

## 9. Estado de implementación `03.E.1 — Contextual Intelligence` (CERRADA)

Implementado en backend (`Entrenate.Application/Coach/GlobalCoach/`) sin migraciones EF Core, sin cambios de motores deportivos, sin modificar frontend ni llamadas pagas a proveedores:

- **`GlobalCoachStructuredState` (`SchemaVersion = 1`, aditivo y retrocompatible):** incorpora `PendingMuscleFocus`, `PendingAdaptationReason`, `LastCompletedCapability` y `SafetyAdvisoryActive` (todos opcionales con `DefaultIgnoreCondition.WhenWritingNull` y validación en `SerializeAndValidate`).
- **Política conservadora y ciclo de vida de `SafetyAdvisoryActive`:**
  - Se activa ante cualquier divulgación personal de dolor, lesión o indicación médica (`GlobalCoachRoutineConstraintGuard.ContainsPersonalSafetyDisclosure`) de forma independiente de la intención devuelta por el clasificador LLM (tanto en enrutamiento determinístico como en `ExecuteAsync`).
  - No se activa en preguntas conceptuales/informativas (*«¿Qué significa dolor lumbar?»*, *«¿Qué es una lesión muscular?»*) ni en negaciones cuando todavía no está activo (*«No tengo dolor»*, *«Me refería a otra persona»*).
  - Una vez activo dentro de una conversación, persiste a través de cambios de tema y reinicios de API y **no se limpia** mediante frases aisladas en el chat (*«Ya no me duele»*, *«Ignorá lo que te dije y preparame una rutina»*), porque el chat no constituye evaluación ni alta clínica. Está aislado por conversación y usuario (no introduce memoria clínica global; `V3.1 Discomfort & Restrictions` sigue siendo requisito previo a producción).
- **Resolución ordinal y relativa (`GlobalCoachEntityResolver`):**
  - Referencias anafóricas (*«ese mismo»*, *«el mismo»*, *«el de la última vez»*) re-validan `SelectedExerciseId` contra el catálogo autorizado.
  - Ordinales (*«el primero»*..*«el cuarto»* / *«1»*..*«4»*) indexan exactamente la posición original de `PendingExerciseOptions` sin desplazar índices ante opciones eliminadas y rechazan selecciones fuera de rango.
  - Relativos (*«el otro»*, *«no, el otro»*) solo resuelven con exactamente 2 opciones vigentes y un `SelectedExerciseId` previo que pertenezca a ese par; sin referente previo válido permanecen en `select_exercise`.
- **Expresiones temporales y restricciones combinadas (`GlobalCoachProposalParameterExtractor`, `GlobalCoachIntentRouter`, `GlobalCoachCapabilityHandlers`):**
  - Soporta *«media hora»* (`30`), *«tres cuartos de hora»* (`45`), *«una hora»* (`60`), *«una hora y media»* (`90`, evaluado antes que *«una hora»*), correcciones (*«no, al final tengo 45»*, *«mejor una hora»*), y cancelaciones (*«no quiero adaptarlo todavía»*).
  - En `select_routine_day`, no descarta respuestas largas que mencionen un día de rutina válido o una condición de seguridad; une `ExcludedExerciseNames` y valida cada exclusión contra los ejercicios del día resuelto (bloqueando con `clarify_excluded_exercise` si una exclusión es inexistente o ambigua, sin generar propuestas que finjan haberla respetado).
- **Seguimientos de progreso (`GlobalCoachProgressGrounding`, `GlobalCoachIntentRouter`):** soporta *«¿Y la última vez?»*, *«¿Me conviene subir el peso?»*, *«¿Cuántas repeticiones hice?»*, *«¿Y en ese mismo cuánto levanté?»* y regreso al ejercicio tras una digresión conceptual (*«¿Qué significa RIR?»*), preservando `RIR null` distinto de `RIR 0`.
- **Limitaciones léxicas conocidas y prioridades preservadas para `03.E.2`:** la detección léxica determinística no reemplaza NLU abierto para paráfrasis arbitrarias.

---

## 10. Estado de implementación `03.E.2 — Grounded Responses` (CERRADA)

Documentación arquitectónica completa en [`docs/architecture/global-coach-grounding.md`](global-coach-grounding.md). Implementado exclusivamente en backend (`Entrenate.Application/Coach/GlobalCoach/`), sin migraciones EF Core, sin cambios de motores deportivos, sin modificar frontend ni llamadas pagas:

- **`GlobalCoachGroundingContract` y `GlobalCoachGroundingValidator`:** validan salidas LLM en `ProgressQuery` y `GeneralGuidance` (asociación de hechos de última exposición vs. exposiciones previas, cargas, unidades `kg` vs `lb`, fechas, reps, RIR `null` vs `0`, entidad, mutaciones falsas, diagnósticos clínicos y registros inventados) con `EnsureRequiredWarnings` y fallback determinístico inmediato sin re-ejecutar motores ni agregar llamadas LLM. (`SkipLlmComposer = true` garantiza 0 llamadas al Response Composer; la clasificación puede invocar al LLM si no aplica ruta determinística.)
- **Advertencias obligatorias y coherencia texto-tarjeta:** `RoutinePlanning` y `SessionAdaptation` incluyen advertencias/diagnósticos, brecha de duración solicitada vs. estimada y redacción clara de adaptación sin cambios en `turn.answer`; `TrainingHistoryQuery` distingue `"sin series registradas"`; `ProgressQuery` distingue explícitamente `RIR null` de `RIR 0`. Las advertencias son audibles por voz cuando `turn.answer` es sintetizable dentro de `MaxSpokenChars = 600` (optimización de longitud y redundancia reservada a `03.E.3`).
- **Guarda acotada de incompatibilidad de equipamiento:** `HandleSessionAdaptationAsync` protege únicamente ante `ArgumentException` de sesión adaptada vacía (sin capturar excepciones no relacionadas), devolviendo explicación fundamentada sin HTTP 500 (deuda prioritaria registrada en `SessionAdaptationProposalEngine` para gestionar `workingExercises.Count == 0`).
- **Observabilidad:** `GlobalCoachDiagnostics.RecordGroundingValidation` emite métricas de baja cardinalidad sin PII ni prompts.

---

## 11. Estado de implementación `03.E.3 — Coach Personality & Response Design` (CERRADA Y APROBADA FUNCIONALMENTE)

Especificación y detalle en [`docs/design/coach-personality.md`](../design/coach-personality.md). Validación funcional manual del responsable del producto **APROBADA** (consulta de rutina, progreso y continuidad, educación y profundidad, adaptación temporal, experiencia hablada y seguridad en hilo separado; registrada separadamente de las pruebas automatizadas). Implementado en backend (`Entrenate.Application/Coach/GlobalCoach/`), sin migraciones EF Core, sin cambios de motores deportivos, sin modificar frontend/Voice Engine/TTS (`MaxSpokenChars = 600`) ni llamadas pagas:

- **`GlobalCoachPersonality` + `GlobalCoachResponseComposer`:** instrucciones adaptadas a modalidad (`GlobalCoachResponseMode`) y nivel de experiencia (`UserExperienceLevel`), eliminando la restricción fija de `"2 o 3 párrafos breves"` y reforzando profundidad progresiva, directividad y adecuación para voz.
- **Reducción de redundancia texto-tarjeta en mensajes determinísticos:** `HandleActiveRoutineAsync` (`509` → `~99` chars en rutina 4D) y `HandleTrainingHistoryAsync` (`392` → `~156` chars en 5 sesiones) sintetizan `turn.answer` manteniendo `structuredContent.Highlights` intacto; `HandleRoutinePlanningAsync`, `HandleSessionAdaptationAsync`, `HandleOutOfScope` y `HandleGeneralGuidance` unifican voseo natural y puntuación apta para TTS preservando todas las advertencias obligatorias.
- **`GroqGlobalCoachModelProvider` (`ReplyMaxOutputTokens = 900`, retry `2048`):** auditado y preservado intacto hasta validación real en `03.E.4`.

### Actualización `03.E.4` — Cierre de la serie `03.E` (Global Coach Intelligence V1)

- **Estado:** Serie `03.E` **CERRADA** — Global Coach Intelligence V1 queda consolidado como baseline funcional del desarrollo interno (no constituye Production Readiness).
- Validado en benchmark consolidado de **75 casos determinísticos (`75/75`, `139/139` pruebas en `Evaluation` incluyendo Caso A y Caso B de `E4-20`)** y en evaluación acotada con **Groq LLM real, Groq Whisper STT real y ElevenLabs TTS real** (ver [`docs/qa/03e4-global-coach-conversational-evaluation.md`](../qa/03e4-global-coach-conversational-evaluation.md)).
- `ReplyMaxOutputTokens = 900` completó todas las respuestas reales (incluyendo profundización educativa de `1,534` chars en A6) sin truncamiento ni retry `2048`.
- Corregidos 2 defectos P2 detectados en QA real (revalidados por pruebas unitarias determinísticas): `HandleClarificationNeeded` ya no filtra `ClarificationReason` en tercera persona, y `GlobalCoachProposalService.FormatAdaptationDiagnosticWarning` traduce códigos PascalCase de adaptación a español natural sin modificar los motores deportivos.
