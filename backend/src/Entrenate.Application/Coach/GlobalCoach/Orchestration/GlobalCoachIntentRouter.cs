using System.Text.Json;
using Entrenate.Application.Coach.GlobalCoach.Context;
using Entrenate.Application.Coach.GlobalCoach.Model;
using Entrenate.Application.Coach.GlobalCoach.Persistence;

namespace Entrenate.Application.Coach.GlobalCoach.Orchestration
{
    public sealed record GlobalCoachRoutingDecision(
        GlobalCoachIntent Intent,
        string? ExerciseMention,
        string? RoutineDayMention,
        string? SessionReference,
        bool HasMultipleIntents,
        string? ClarificationReason,
        bool UsedDeterministicRoute);

    public interface IGlobalCoachIntentRouter
    {
        Task<GlobalCoachRoutingDecision> RouteAsync(
            string userMessage,
            GlobalCoachSnapshot snapshot,
            GlobalCoachModelContext modelContext,
            GlobalCoachContextWindowDto contextWindow,
            CancellationToken cancellationToken = default);
    }

    public sealed class GlobalCoachIntentRouter : IGlobalCoachIntentRouter
    {
        private static readonly JsonSerializerOptions JsonOptions = new()
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase
        };

        private readonly IGlobalCoachModelProvider _modelProvider;

        public GlobalCoachIntentRouter(IGlobalCoachModelProvider modelProvider)
        {
            _modelProvider = modelProvider;
        }

        public async Task<GlobalCoachRoutingDecision> RouteAsync(
            string userMessage,
            GlobalCoachSnapshot snapshot,
            GlobalCoachModelContext modelContext,
            GlobalCoachContextWindowDto contextWindow,
            CancellationToken cancellationToken = default)
        {
            var deterministic = TryRouteDeterministically(
                userMessage,
                snapshot,
                contextWindow.StructuredState);

            if (deterministic is not null)
                return deterministic;

            var recentTurns = contextWindow.Turns
                .SelectMany(t => new[]
                {
                    new GlobalCoachModelTurn("user", t.UserMessage),
                    new GlobalCoachModelTurn("assistant", t.CoachResponse)
                })
                .ToArray();

            var classification = await _modelProvider.ClassifyAsync(
                new GlobalCoachClassificationRequest(
                    UserMessage: userMessage,
                    ModelContextJson: JsonSerializer.Serialize(modelContext, JsonOptions),
                    RecentTurns: recentTurns,
                    PendingClarificationCode: contextWindow.StructuredState?.PendingClarificationCode),
                cancellationToken);

            return new GlobalCoachRoutingDecision(
                Intent: classification.Intent,
                ExerciseMention: classification.ExerciseMention,
                RoutineDayMention: classification.RoutineDayMention,
                SessionReference: classification.SessionReference,
                HasMultipleIntents: classification.HasMultipleIntents,
                ClarificationReason: classification.ClarificationReason,
                UsedDeterministicRoute: false);
        }

        private static GlobalCoachRoutingDecision? TryRouteDeterministically(
            string userMessage,
            GlobalCoachSnapshot snapshot,
            GlobalCoachStructuredState? state)
        {
            var text = GlobalCoachEntityResolver.NormalizeText(userMessage);
            if (string.IsNullOrWhiteSpace(text))
                return null;

            var looksLikeQuestion = userMessage.Contains('?') ||
                text.StartsWith("que ", StringComparison.Ordinal) ||
                text.StartsWith("como ", StringComparison.Ordinal) ||
                text.StartsWith("cual ", StringComparison.Ordinal) ||
                text.StartsWith("cuantos ", StringComparison.Ordinal) ||
                text.StartsWith("donde ", StringComparison.Ordinal) ||
                text.StartsWith("tengo ", StringComparison.Ordinal) ||
                text.StartsWith("quiero ", StringComparison.Ordinal) ||
                text.StartsWith("es ", StringComparison.Ordinal);

            // 0. Clear conceptual/educational questions (no personal possessive, no specific exercise)
            // Checked BEFORE contextual ProgressQuery follow-ups so conceptual questions like
            // "¿Qué diferencia hay entre esfuerzo y rendimiento?" aren't hijacked by a prior exercise.
            if (IsConceptualGeneralGuidanceQuestion(text))
            {
                return new GlobalCoachRoutingDecision(
                    GlobalCoachIntent.GeneralGuidance,
                    null, null, null, false, null,
                    UsedDeterministicRoute: true);
            }

            // 0b. Verbal confirmation attempt while a proposal is active -> NEVER execute mutation!
            if (state?.ActiveProposalId is not null &&
                GlobalCoachProposalParameterExtractor.IsVerbalConfirmationPhrase(userMessage))
            {
                return new GlobalCoachRoutingDecision(
                    GlobalCoachIntent.ClarificationNeeded,
                    null, null, null, false,
                    ClarificationReason: "verbal_confirmation_blocked",
                    UsedDeterministicRoute: true);
            }

            // 1. Direct answer to a pending exercise clarification ONLY when the user did NOT switch topic
            if (string.Equals(state?.PendingClarificationCode, "select_exercise", StringComparison.Ordinal) &&
                !looksLikeQuestion &&
                text.Split(' ', StringSplitOptions.RemoveEmptyEntries).Length <= 6 &&
                !text.Contains("rutina") &&
                !text.Contains("entrenamiento") &&
                !text.Contains("perfil") &&
                !text.Contains("registra") &&
                !text.Contains("adapta") &&
                !text.Contains("minutos") &&
                !text.Contains("sesion") &&
                !text.Contains("historial"))
            {
                return new GlobalCoachRoutingDecision(
                    GlobalCoachIntent.ProgressQuery,
                    ExerciseMention: userMessage.Trim(),
                    RoutineDayMention: null,
                    SessionReference: null,
                    HasMultipleIntents: false,
                    ClarificationReason: null,
                    UsedDeterministicRoute: true);
            }

            // 1b. Direct answer to a pending routine-day clarification for Adaptive Training
            // Excludes explicit topic switches so pending clarifications never hijack unrelated queries.
            // Allows longer replies when they explicitly mention a routine day name or a personal safety disclosure
            // so combined constraints ("Tren superior A sin remo con barra ni press banca") are never lost.
            if (string.Equals(state?.PendingClarificationCode, "select_routine_day", StringComparison.Ordinal) &&
                !looksLikeQuestion &&
                !text.Contains("perfil") &&
                !text.Contains("registra") &&
                !text.Contains("rutina") &&
                !text.Contains("historial") &&
                !text.Contains("progreso") &&
                !text.Contains("como vengo") &&
                !text.Contains("armame") &&
                !text.Contains("preparame") &&
                !text.Contains("ultimo entrenamiento"))
            {
                var wordCount = text.Split(' ', StringSplitOptions.RemoveEmptyEntries).Length;
                var mentionsRoutineDay = snapshot.ActiveRoutine?.Days.Any(d =>
                    text.Contains(GlobalCoachEntityResolver.NormalizeText(d.Name), StringComparison.Ordinal)) == true;
                var mentionsPersonalSafety = GlobalCoachRoutineConstraintGuard.ContainsPersonalSafetyDisclosure(userMessage);

                if (wordCount <= 8 || mentionsRoutineDay || mentionsPersonalSafety)
                {
                    return new GlobalCoachRoutingDecision(
                        GlobalCoachIntent.SessionAdaptation,
                        ExerciseMention: null,
                        RoutineDayMention: userMessage.Trim(),
                        SessionReference: null,
                        HasMultipleIntents: false,
                        ClarificationReason: null,
                        UsedDeterministicRoute: true);
                }
            }

            // 1b-bis. Direct answer to a pending adaptation-minutes clarification (e.g. "Media hora", "45 minutos", "Tres cuartos de hora", "No quiero adaptarlo")
            if (string.Equals(state?.PendingClarificationCode, "select_adaptation_minutes", StringComparison.Ordinal) &&
                (GlobalCoachProposalParameterExtractor.ExtractAdaptiveParameters(userMessage).AvailableMinutes.HasValue ||
                 GlobalCoachProposalParameterExtractor.IsAdaptationCancellationPhrase(userMessage)))
            {
                return new GlobalCoachRoutingDecision(
                    GlobalCoachIntent.SessionAdaptation,
                    null, null, null, false, null,
                    UsedDeterministicRoute: true);
            }

            // 1c. Adaptive training multi-turn refinement (e.g. "Hacela más liviana también", "Media hora", "No, al final tengo 45", "No quiero adaptarlo")
            if (string.Equals(state?.ActiveIntent, nameof(GlobalCoachIntent.SessionAdaptation), StringComparison.Ordinal) &&
                (text.Contains("mas livian") ||
                 text.Contains("menor esfuerzo") ||
                 text.Contains("esfuerzo normal") ||
                 text.Contains("sin equip") ||
                 text.Contains("peso corporal") ||
                 text.Contains("equipo habitual") ||
                 text.Contains("solo tengo") ||
                 text.Contains("exclui") ||
                 text.Contains("saca ") ||
                 text.Contains("evita ") ||
                 text.Contains("media hora") ||
                 text.Contains("una hora") ||
                 text.Contains("tres cuartos de hora") ||
                 text.Contains("al final tengo") ||
                 GlobalCoachProposalParameterExtractor.IsAdaptationCancellationPhrase(userMessage) ||
                 (text.Contains("minutos") && !text.Contains("duran mis sesiones"))))
            {
                return new GlobalCoachRoutingDecision(
                    GlobalCoachIntent.SessionAdaptation,
                    null, null, null, false, null,
                    UsedDeterministicRoute: true);
            }

            // 1d. Follow-ups on pending RoutinePlanning clarifications (explicit profile acceptance,
            // focus clarification choice, safety block follow-up, or short ambiguous replies that
            // must NOT silently discard constraints or bypass safety)
            if (string.Equals(state?.PendingClarificationCode, GlobalCoachRoutineConstraintGuard.SafetyConservativeCode, StringComparison.Ordinal) &&
                (GlobalCoachProposalParameterExtractor.ExplicitlyAcceptsCurrentProfile(userMessage) ||
                 GlobalCoachRoutineConstraintGuard.IsAmbiguousShortFollowUp(userMessage)))
            {
                return new GlobalCoachRoutingDecision(
                    GlobalCoachIntent.RoutinePlanning,
                    null, null, null, false, null,
                    UsedDeterministicRoute: true);
            }

            if (string.Equals(state?.PendingClarificationCode, GlobalCoachRoutineConstraintGuard.ConfirmCurrentProfileCode, StringComparison.Ordinal) &&
                (GlobalCoachProposalParameterExtractor.ExplicitlyAcceptsCurrentProfile(userMessage) ||
                 GlobalCoachRoutineConstraintGuard.IsAmbiguousShortFollowUp(userMessage) ||
                 text.StartsWith("dale pero ", StringComparison.Ordinal) ||
                 text.StartsWith("si pero ", StringComparison.Ordinal) ||
                 text.StartsWith("ok pero ", StringComparison.Ordinal)))
            {
                return new GlobalCoachRoutingDecision(
                    GlobalCoachIntent.RoutinePlanning,
                    null, null, null, false, null,
                    UsedDeterministicRoute: true);
            }

            if (string.Equals(state?.PendingClarificationCode, GlobalCoachRoutineConstraintGuard.ClarifyRoutineFocusCode, StringComparison.Ordinal) &&
                !looksLikeQuestion &&
                (text.Contains("hoy") ||
                 text.Contains("priorizar") ||
                 text.Contains("prioridad") ||
                 text.Contains("semanal") ||
                 GlobalCoachProposalParameterExtractor.ExplicitlyAcceptsCurrentProfile(userMessage) ||
                 GlobalCoachRoutineConstraintGuard.IsAmbiguousShortFollowUp(userMessage)))
            {
                return new GlobalCoachRoutingDecision(
                    GlobalCoachIntent.RoutinePlanning,
                    null, null, null, false, null,
                    UsedDeterministicRoute: true);
            }

            // 1e. Explicit refusal to change routine, directed substitution, or "entrenar <músculo> hoy"
            if (text.Contains("no quiero cambiar mi rutina") ||
                text.Contains("no cambies mi rutina") ||
                text.Contains("cambiame el ") ||
                text.Contains("cambiame la ") ||
                text.Contains("por otro ejercicio"))
            {
                return new GlobalCoachRoutingDecision(
                    GlobalCoachIntent.RoutinePlanning,
                    null, null, null, false, null,
                    UsedDeterministicRoute: true);
            }

            if (!text.Contains("rutina") &&
                text.Contains("hoy") &&
                text.Contains("entrenar") &&
                !text.Contains("livian") &&
                !text.Contains("minutos") &&
                GlobalCoachRoutineConstraintGuard.ExtractMuscleMention(userMessage) is not null)
            {
                return new GlobalCoachRoutingDecision(
                    GlobalCoachIntent.RoutinePlanning,
                    null, null, null, false, null,
                    UsedDeterministicRoute: true);
            }

            // 2. Active-session operational commands ONLY when a session is actually EnCurso
            if (snapshot.Availability.HasActiveSession &&
                (text.Contains("registra la serie") ||
                 text.Contains("registra la siguiente serie") ||
                 text.Contains("registra una serie") ||
                 text.Contains("anota la serie") ||
                 text.Contains("arranca el descanso") ||
                 text.Contains("inicia el descanso") ||
                 text.Contains("salta este ejercicio") ||
                 text.Contains("omiti este ejercicio") ||
                 text.Contains("continuar entrenando") ||
                 text.Contains("retomar el entrenamiento")))
            {
                return new GlobalCoachRoutingDecision(
                    GlobalCoachIntent.ActiveSessionHandoff,
                    null, null, null, false, null,
                    UsedDeterministicRoute: true);
            }

            // 3. Explicit multi-turn follow-up on PostSessionReview (100% deterministic, 0 LLM calls)
            if (string.Equals(state?.ActiveIntent, nameof(GlobalCoachIntent.PostSessionReview), StringComparison.Ordinal) &&
                (text.Contains("rendi") ||
                 text.Contains("salio bien") ||
                 text.Contains("mejor serie") ||
                 text.Contains("deberia mejorar") ||
                 text.Contains("deberia mirar") ||
                 text.Contains("rir 0") ||
                 text.Contains("adaptacion")))
            {
                return new GlobalCoachRoutingDecision(
                    GlobalCoachIntent.PostSessionReview,
                    null, null, null, false, null,
                    UsedDeterministicRoute: true);
            }

            // 4. Explicit multi-turn follow-up on remembered exercise (e.g. "¿y con el esfuerzo?", "¿y la última vez?", "¿me conviene subir el peso?", "¿cuántas repeticiones hice?")
            if (state?.SelectedExerciseId is not null &&
                (string.Equals(state.ActiveIntent, nameof(GlobalCoachIntent.ProgressQuery), StringComparison.Ordinal) ||
                 string.Equals(state.ActiveIntent, nameof(GlobalCoachIntent.GeneralGuidance), StringComparison.Ordinal)) &&
                (text.StartsWith("y con ", StringComparison.Ordinal) ||
                 text.StartsWith("y el ", StringComparison.Ordinal) ||
                 text.StartsWith("y la ", StringComparison.Ordinal) ||
                 text.StartsWith("y como ", StringComparison.Ordinal) ||
                 text.Contains("ese ejercicio") ||
                 text.Contains("ese mismo") ||
                 text.Contains("el de la ultima vez") ||
                 text.Contains("en mi caso") ||
                 text.Contains("estoy mejorando") ||
                 text.Contains("subir el peso") ||
                 text.Contains("subir la carga") ||
                 text.Contains("subo el peso") ||
                 text.Contains("subo la carga") ||
                 text.Contains("bajar el peso") ||
                 text.Contains("cuantas repeticiones") ||
                 text.Contains("cuanto levante") ||
                 text.Contains("que peso use") ||
                 text.Contains("que carga use") ||
                 text.Contains("ultima carga") ||
                 text is "y la ultima vez" or "la ultima vez" ||
                 text.Contains("observar la proxima") ||
                 text.Contains("como vengo con el esfuerzo")))
            {
                return new GlobalCoachRoutingDecision(
                    GlobalCoachIntent.ProgressQuery,
                    ExerciseMention: null, // EntityResolver will re-validate remembered SelectedExerciseId
                    RoutineDayMention: null,
                    SessionReference: null,
                    HasMultipleIntents: false,
                    ClarificationReason: null,
                    UsedDeterministicRoute: true);
            }

            // 5. Unambiguous single-intent direct queries (preserves Groq quota for nuanced/open queries)
            if (GlobalCoachRoutineConstraintGuard.ContainsPersonalSafetyDisclosure(userMessage) &&
                !text.Contains("rutina") &&
                !text.Contains("adapta") &&
                !text.Contains("entrenar") &&
                !text.Contains("perfil") &&
                !text.Contains("historial") &&
                !text.Contains("progreso"))
            {
                return new GlobalCoachRoutingDecision(
                    GlobalCoachIntent.OutOfScope,
                    null, null, null, false, null,
                    UsedDeterministicRoute: true);
            }

            if (text is "mi perfil" or "mostrame mi perfil" or "ver mi perfil" or "cual es mi perfil" or "que perfil tengo" or "como esta mi perfil" ||
                text.Contains("objetivo actual") ||
                text.Contains("objetivo deportivo") ||
                text.Contains("cuantos dias entreno") ||
                text.Contains("cuantos dias por semana") ||
                text.Contains("frecuencia de entrenamiento") ||
                text.Contains("duracion de mis sesiones") ||
                text.Contains("cuanto duran mis sesiones"))
            {
                return new GlobalCoachRoutingDecision(
                    GlobalCoachIntent.TrainingProfileQuery,
                    null, null, null, false, null,
                    UsedDeterministicRoute: true);
            }

            if (text is "mi rutina" or "cual es mi rutina" or "cual es mi rutina activa" or "que rutina tengo" or "que rutina tengo activa" ||
                text.Contains("que ejercicios tengo en mi rutina") ||
                (text.Contains("que ejercicios") && text.Contains("mi rutina")))
            {
                return new GlobalCoachRoutingDecision(
                    GlobalCoachIntent.ActiveRoutineQuery,
                    null, null, null, false, null,
                    UsedDeterministicRoute: true);
            }

            if (text.Contains("que me toca entrenar hoy") || text.Contains("que entreno hoy"))
            {
                return new GlobalCoachRoutingDecision(
                    GlobalCoachIntent.TrainingScheduleQuery,
                    null, null, null, false, null,
                    UsedDeterministicRoute: true);
            }

            if (text.Contains("entrenamiento iniciado") || text.Contains("sesion activa") || text.Contains("sesion en curso"))
            {
                return new GlobalCoachRoutingDecision(
                    GlobalCoachIntent.ActiveSessionQuery,
                    null, null, null, false, null,
                    UsedDeterministicRoute: true);
            }

            if (text.Contains("ultimo entrenamiento") ||
                text.Contains("ultima sesion") ||
                text is "como me fue hoy" or "como me fue ayer" or "como me fue en mi ultimo entrenamiento")
            {
                return new GlobalCoachRoutingDecision(
                    GlobalCoachIntent.PostSessionReview,
                    null, null, "ultimo", false, null,
                    UsedDeterministicRoute: true);
            }

            if (text.Contains("historial") || text.Contains("ultimos entrenamientos") || text.Contains("ultimas sesiones"))
            {
                return new GlobalCoachRoutingDecision(
                    GlobalCoachIntent.TrainingHistoryQuery,
                    null, null, null, false, null,
                    UsedDeterministicRoute: true);
            }

            if (text.Contains("armame una rutina") ||
                text.Contains("creame una rutina") ||
                text.Contains("preparame una rutina") ||
                text.Contains("generame una rutina") ||
                text.Contains("quiero una rutina nueva") ||
                text.Contains("cambiame mi rutina"))
            {
                return new GlobalCoachRoutingDecision(
                    GlobalCoachIntent.RoutinePlanning,
                    null, null, null, false, null,
                    UsedDeterministicRoute: true);
            }

            if (text.Contains("adapta mi sesion") ||
                text.Contains("adaptar mi entrenamiento") ||
                text.Contains("adapta el entrenamiento") ||
                text.Contains("adapta la sesion") ||
                text.Contains("adaptar la sesion") ||
                text.Contains("entrenar mas liviano") ||
                text.Contains("entrenar mas liviana") ||
                text.Contains("algo mas liviano") ||
                text.Contains("entrenar sin equipamiento") ||
                text.Contains("entrenar sin equipo") ||
                GlobalCoachProposalParameterExtractor.IsTimeConstrainedWithoutMinutes(userMessage) ||
                (text.Contains("minutos") && (text.Contains("entrenar") || text.Contains("sesion") || text.Contains("hoy"))))
            {
                return new GlobalCoachRoutingDecision(
                    GlobalCoachIntent.SessionAdaptation,
                    null, null, null, false, null,
                    UsedDeterministicRoute: true);
            }

            if (text.Contains("registra una serie") || text.Contains("registra la serie"))
            {
                return new GlobalCoachRoutingDecision(
                    GlobalCoachIntent.ActiveSessionHandoff,
                    null, null, null, false, null,
                    UsedDeterministicRoute: true);
            }

            return null;
        }

        private static bool IsConceptualGeneralGuidanceQuestion(string normalizedText)
        {
            // Never classify as pure conceptual guidance if the user refers to their own records,
            // routine, profile, or a specific named exercise context ("en press", "en sentadilla", etc.)
            var hasPersonalOrExerciseScope =
                normalizedText.Contains("mi rutina") ||
                normalizedText.Contains("mi perfil") ||
                normalizedText.Contains("mi ultimo") ||
                normalizedText.Contains("en mi caso") ||
                normalizedText.Contains("como vengo") ||
                normalizedText.Contains("estoy mejorando") ||
                normalizedText.Contains("press") ||
                normalizedText.Contains("sentadilla") ||
                normalizedText.Contains("peso muerto") ||
                normalizedText.Contains("remo") ||
                normalizedText.Contains("dominada") ||
                normalizedText.Contains("banca");

            if (hasPersonalOrExerciseScope)
                return false;

            return normalizedText.StartsWith("que significa ", StringComparison.Ordinal) ||
                normalizedText.StartsWith("y que significa ", StringComparison.Ordinal) ||
                normalizedText.StartsWith("que es ", StringComparison.Ordinal) ||
                normalizedText.StartsWith("y que es ", StringComparison.Ordinal) ||
                normalizedText.StartsWith("que diferencia hay entre ", StringComparison.Ordinal) ||
                normalizedText.Contains("diferencia entre fuerza e hipertrofia") ||
                normalizedText.Contains("diferencia entre esfuerzo y rendimiento") ||
                normalizedText.Contains("sobrecarga progresiva") ||
                normalizedText.Contains("es necesario aumentar el peso") ||
                normalizedText.Contains("subir el peso todas las semanas") ||
                normalizedText.Contains("subir el peso en todos los entrenamientos") ||
                normalizedText.Contains("siempre tengo que entrenar al fallo") ||
                normalizedText.Contains("entrenar al fallo es malo") ||
                normalizedText.Contains("como se cuando aumentar el peso") ||
                normalizedText.Contains("como se cuando subir el peso");
        }
    }
}
