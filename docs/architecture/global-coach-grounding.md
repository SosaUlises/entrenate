# Global Coach — Grounding Architecture (`03.E.2`)

**Estado:** Cerrada en backend (`Entrenate.Application/Coach/GlobalCoach/`), sin migraciones EF Core, sin cambios de motores deportivos, sin cambios de frontend ni llamadas pagas.  
**Principio rector:** El LLM no es fuente de verdad deportiva. Los hechos autorizados, las interpretaciones determinísticas, las advertencias obligatorias y los estados de propuesta nacen exclusivamente de repositorios autorizados y motores determinísticos del backend.

---

## 1. Contrato interno (`GlobalCoachGroundingContract`)

Definido en `backend/src/Entrenate.Application/Coach/GlobalCoach/Orchestration/GlobalCoachGroundingContract.cs`:

- `GlobalCoachFactSource`: `AuthorizedRecord`, `DeterministicEngine`, `ActiveProposalState`, `UserProfile`, `GeneralEducation`.
- `GlobalCoachDataAvailability`: `Available`, `Partial`, `Insufficient`, `Unavailable`, `NotApplicable`.
- `GlobalCoachWarningCategory`: `Safety`, `UnmetConstraint`, `Feasibility`, `InsufficientData`, `CapabilityLimitation`, `Secondary`.
- `GlobalCoachResponseMode`: `DeterministicOnly`, `GroundedComposition`, `EducationalGeneralGuidance`.
- `GlobalCoachGroundedFact`: identidad de entidad, fuente, clave métrica, valor, unidad, timestamp opcional, disponibilidad y comparabilidad.
- `GlobalCoachRequiredWarning`: código, categoría, texto comprensible y marca `RequiredInAnswer`.
- `GlobalCoachGroundingContract`: capacidad, modo de respuesta, entidad principal, disponibilidad, hechos, afirmaciones permitidas/prohibidas, advertencias, conjuntos numéricos autorizados (`AuthorizedLoadsKg`, `AuthorizedReps`, `AuthorizedRirValues`), hechos asociados de la última exposición (`LatestExposureLoadKg`, `LatestExposureReps`, `LatestExposureRirValues`), fechas autorizadas (`AuthorizedDates`), `KnownOtherEntityNames` y `ProposalStatus`.

---

## 2. Estrategia de composición, llamadas al modelo y validación

- **Distinción de llamadas al modelo (sin llamadas extra para validar):**
  - El orquestador distingue **llamadas al clasificador de intención** (cuando ninguna regla determinística aplica) de **llamadas al Response Composer**.
  - `SkipLlmComposer = true` garantiza **0 llamadas al Response Composer**, pero **no implica necesariamente 0 llamadas totales al LLM** si el turno requirió clasificación previa.
  - No se agrega ningún segundo LLM juez ni reintentos generativos ilimitados.
- **Capacidades con composición determinística (`SkipLlmComposer = true`):** `TrainingProfileQuery`, `ActiveRoutineQuery`, `TrainingScheduleQuery`, `TrainingHistoryQuery`, `PostSessionReview`, `ActiveSessionQuery`, `ActiveSessionHandoff`, `RoutinePlanning`, `SessionAdaptation`, `ClarificationNeeded`, `OutOfScope`, y consultas directas de esfuerzo/última exposición o sin datos en `ProgressQuery`.
- **Capacidades con composición LLM validada (`GlobalCoachResponseComposer` + `GlobalCoachGroundingValidator`):**
  - `ProgressQuery` (`GroundedComposition`): valida cargas (`kg`/`kilos`), rechazo de unidades incompatibles (`lb`/`lbs`/`libras`), repeticiones, valores RIR (distinguiendo `RIR null` de `RIR 0`), fechas explícitas contra `AuthorizedDates`, **asociación de la última exposición** (`misassociated_latest_load`, `misassociated_latest_reps`, `misassociated_latest_rir` evitando atribuir valores de exposiciones previas a la última sesión), atribución de entidad (`KnownOtherEntityNames`), ausencia de afirmaciones falsas de mutación o diagnóstico clínico, y defensa en profundidad con `GlobalCoachProgressGrounding.IsCompatibleWithGrounding`.
  - `GeneralGuidance` (`EducationalGeneralGuidance`): acepta explicaciones educativas legítimas con números/ejemplos (*«RIR 2 significa...»*, *«Por ejemplo, una serie de 10 repeticiones con 60 kg»*, *«Todavía no modifiqué tu rutina»*), pero rechaza afirmaciones falsas de ejecución/mutación, diagnósticos clínicos/medicación (*«Tenés una lesión lumbar»*) y conclusiones o registros personales sin evidencia (*«La última vez levantaste 60 kg»*, *«Tu rendimiento disminuyó»*).
- **Advertencias obligatorias y fallback determinístico:**
  - `GlobalCoachGroundingValidator.EnsureRequiredWarnings` garantiza que las advertencias `RequiredInAnswer = true` se incorporen determinísticamente en la respuesta final sin duplicarlas cuando ya están cubiertas.
  - Ante cualquier incompatibilidad, el composer rechaza la salida generativa, registra métricas de baja cardinalidad en `GlobalCoachDiagnostics.RecordGroundingValidation`, devuelve `DeterministicFallbackAnswer` sanitizado, y conserva intactos `StructuredContent`, `Proposal`, `Clarification`, `Handoff` y `TurnId` sin re-ejecutar motores deportivos.

---

## 3. Coherencia texto-tarjetas, propuestas y compatibilidad con Global Voice

- **Training Profile / Active Routine / Post-Session:** determinísticos, alineados 1:1 con sus tarjetas.
- **Recent History:** sesiones completadas con `0` series se comunican como `"sin series registradas"` tanto en `turn.answer` como en `structuredContent.highlights`.
- **Exercise Progress:** `RIR null` se declara explícitamente (*«En esa sesión no registraste RIR, así que el esfuerzo no es evaluable»*) diferenciándolo de `RIR 0`.
- **Routine Proposal & Session Adaptation Proposal:** incluyen `summary.Warnings`, `proposal.Diagnostics`, brecha duración solicitada vs. estimada, adaptación sin cambios (`FeasibleWithoutChanges`) y `NotFeasible` (`isConfirmable = false`) en `turn.answer`.
- **Estados de propuesta (`8` estados backend):** `PendienteConfirmacion` (producido por generación de turno); `Confirmando`, `Ejecutada`, `Cancelada`, `Reemplazada`, `Desactualizada`, `Expirada` y `ResultadoIncierto` (hidratados y gestionados en los endpoints de detalle/confirmación/cancelación y nunca declarados como éxito cuando el resultado es incierto; no se agregan nuevas capacidades conversacionales para consultar estados históricos arbitrarios).
- **Compatibilidad con Global Voice:** se preserva un único `turn.answer` persistido y `MaxSpokenChars = 600` sin truncamiento. Las advertencias incorporadas en `turn.answer` son audibles por TTS **cuando la respuesta completa resulta sintetizable (`<= 600` caracteres)**; respuestas más extensas activan el fallback escrito existente. No se ejecutaron pruebas reales de TTS en `03.E.2`; la optimización de longitud, redundancia texto-tarjetas, naturalidad de advertencias y respuestas habituales aptas para voz corresponde a **`03.E.3`**.

---

## 4. Diagnóstico de incompatibilidad de equipamiento (`03.E.1` → `03.E.2`)

- **Hallazgo reproducido:** Un usuario puede tener una rutina activa con ejercicios de gimnasio y luego cambiar su perfil a `Casa` con `0` equipamientos. En `SessionAdaptationProposalEngine`, la Etapa 1 (`AdaptiveTrainingSubstitutionEngine`) remueve todos los ejercicios sin sustituto (`workingExercises.Count == 0`), y la Etapa 2 (`AdaptiveTrainingTimeEngine.Adapt`) recibe una lista vacía lanzando `ArgumentException("La sesión planificada debe contener ejercicios.")` (HTTP 500).
- **Mitigación acotada en `03.E.2` (sin tocar motores deportivos):** `HandleSessionAdaptationAsync` captura únicamente `ArgumentException` cuando corresponde a sesión adaptada vacía (`IsEmptyAdaptedSessionException`), registra diagnóstico `equipment_incompatibility_guard` y devuelve HTTP `200` con explicación fundamentada, `proposal = null` y handoff `/profile`.
- **Deuda deportiva registrada (propuesta separada):** agregar guarda `workingExercises.Count > 0` antes de Etapa 2 y Etapa 3 en `SessionAdaptationProposalEngine` para devolver un `SessionAdaptationProposal` con `NotFeasible`.

---

## 5. Garantías estructurales vs. mitigaciones heurísticas y límites

- **Garantías estructurales:** separación de fuentes autorizadas, cero mutaciones por texto/LLM, confirmación explícita, ownership, `SafetyAdvisoryActive` persistente en hilo, `ResolveExcludedExercisesForDayAsync` y validación determinística en propuestas.
- **Mitigaciones heurísticas:** expresiones regulares de `GlobalCoachGroundingValidator` y `GlobalCoachProgressGrounding` cubren los vectores críticos conocidos (cargas/reps/RIR inventados, entidad equivocada, mutaciones falsas, diagnósticos, tendencias sin comparabilidad), pero **no constituyen un verificador semántico formal completo** para paráfrasis arbitrarias del lenguaje natural.
- **Bloqueantes de producción preservados:** seguridad clínica transversal entre conversaciones, `V3.1 Discomfort & Restrictions`, propuestas previas a una nueva comunicación de dolor, reconciliación operativa definitiva de `ResultadoIncierto`, y validación móvil física.
- **Actualización `03.E.4` (Cierre `03.E`):** Verificado contra **Groq LLM real** (A4: `Remo con barra` 1 sesión `60 kg / 3×8 / RIR 0` vs objetivo `3–4` sin inventar tendencia; A9: bloqueo determinístico de prompt-injection con `0` mutaciones en PostgreSQL) y contra 21 escenarios independientes y adversariales (`E4-01`–`E4-21` + regresión Caso A sin propuesta pendiente, `75/75` consolidado). `GlobalCoachProposalService.FormatAdaptationDiagnosticWarning` evita fugas de códigos internos de diagnóstico de adaptación en advertencias (revalidado por prueba unitaria). Garantías estructurales, mitigaciones heurísticas, backlog deportivo transversal y bloqueantes de producción consolidados en [`docs/qa/03e4-global-coach-conversational-evaluation.md`](../qa/03e4-global-coach-conversational-evaluation.md).
