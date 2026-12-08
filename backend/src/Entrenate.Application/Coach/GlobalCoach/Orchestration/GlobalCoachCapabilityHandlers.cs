using System.Text.Json;
using Entrenate.Application.Coach.AdaptiveTraining.Proposal;
using Entrenate.Application.Coach.AdaptiveTraining.Queries.GenerateSessionAdaptationProposal;
using Entrenate.Application.Coach.GlobalCoach.Context;
using Entrenate.Application.Coach.GlobalCoach.Persistence;
using Entrenate.Application.Coach.GlobalCoach.Proposals;
using Entrenate.Application.Coach.LiveCoach.PostSession;
using Entrenate.Application.Coach.Progress.Queries.GetCoachProgress;
using Entrenate.Application.Coach.RoutinePlanner.Queries.GenerateRoutineProposal;
using Entrenate.Application.Common.Interfaces;
using Entrenate.Domain.Enums;
using MediatR;

namespace Entrenate.Application.Coach.GlobalCoach.Orchestration
{
    public sealed record GlobalCoachCapabilityExecutionResult(
        string DeterministicFallbackAnswer,
        bool SkipLlmComposer,
        object? GroundedFacts,
        GlobalCoachStructuredContentDto? StructuredContent,
        GlobalCoachClarificationDto? Clarification,
        GlobalCoachHandoffDto? Handoff,
        GlobalCoachStructuredState UpdatedState,
        GlobalCoachGroundingExpectations? GroundingExpectations = null,
        GlobalCoachProposalSummaryDto? Proposal = null,
        GlobalCoachPendingProposalCommit? PendingProposalCommit = null,
        GlobalCoachGroundingContract? GroundingContract = null);

    public interface IGlobalCoachCapabilityDispatcher
    {
        Task<GlobalCoachCapabilityExecutionResult> ExecuteAsync(
            Guid conversationId,
            Guid turnId,
            GlobalCoachRoutingDecision routing,
            string userMessage,
            GlobalCoachSnapshot snapshot,
            GlobalCoachModelContext modelContext,
            GlobalCoachStructuredState? currentState,
            CancellationToken cancellationToken = default);
    }

    public sealed class GlobalCoachCapabilityDispatcher : IGlobalCoachCapabilityDispatcher
    {
        private readonly IGlobalCoachContextBuilder _contextBuilder;
        private readonly IGlobalCoachEntityResolver _entityResolver;
        private readonly ISender _sender;
        private readonly IGlobalCoachProposalService? _proposalService;
        private readonly IEquipmentRepository? _equipmentRepository;
        private readonly IExerciseRepository? _exerciseRepository;

        public GlobalCoachCapabilityDispatcher(
            IGlobalCoachContextBuilder contextBuilder,
            IGlobalCoachEntityResolver entityResolver,
            ISender sender,
            IGlobalCoachProposalService? proposalService = null,
            IEquipmentRepository? equipmentRepository = null,
            IExerciseRepository? exerciseRepository = null)
        {
            _contextBuilder = contextBuilder;
            _entityResolver = entityResolver;
            _sender = sender;
            _proposalService = proposalService;
            _equipmentRepository = equipmentRepository;
            _exerciseRepository = exerciseRepository;
        }

        public async Task<GlobalCoachCapabilityExecutionResult> ExecuteAsync(
            Guid conversationId,
            Guid turnId,
            GlobalCoachRoutingDecision routing,
            string userMessage,
            GlobalCoachSnapshot snapshot,
            GlobalCoachModelContext modelContext,
            GlobalCoachStructuredState? currentState,
            CancellationToken cancellationToken = default)
        {
            var result = routing.Intent switch
            {
                GlobalCoachIntent.TrainingProfileQuery => HandleTrainingProfile(snapshot, userMessage),
                GlobalCoachIntent.ActiveRoutineQuery => await HandleActiveRoutineAsync(snapshot, cancellationToken),
                GlobalCoachIntent.TrainingScheduleQuery => HandleTrainingSchedule(snapshot),
                GlobalCoachIntent.TrainingHistoryQuery => await HandleTrainingHistoryAsync(cancellationToken),
                GlobalCoachIntent.ProgressQuery => await HandleProgressQueryAsync(routing, userMessage, snapshot, currentState, cancellationToken),
                GlobalCoachIntent.PostSessionReview => await HandlePostSessionReviewAsync(routing, userMessage, snapshot, currentState, cancellationToken),
                GlobalCoachIntent.ActiveSessionQuery => HandleActiveSessionQuery(snapshot),
                GlobalCoachIntent.ActiveSessionHandoff => HandleActiveSessionHandoff(snapshot),
                GlobalCoachIntent.RoutinePlanning => await HandleRoutinePlanningAsync(conversationId, turnId, userMessage, snapshot, currentState, cancellationToken),
                GlobalCoachIntent.SessionAdaptation => await HandleSessionAdaptationAsync(conversationId, turnId, routing, userMessage, snapshot, currentState, cancellationToken),
                GlobalCoachIntent.ClarificationNeeded => HandleClarificationNeeded(routing, currentState),
                GlobalCoachIntent.OutOfScope => HandleOutOfScope(userMessage),
                _ => HandleGeneralGuidance(modelContext, userMessage, currentState, snapshot.Profile?.ExperienceLevel)
            };

            if (result.UpdatedState is not null)
            {
                // Classifier-independent safety guarantee: any genuine personal pain/injury disclosure
                // sets SafetyAdvisoryActive = true regardless of which intent the classifier picked,
                // and once active in a conversation it is NEVER cleared by in-chat assertions.
                var messageDisclosesSafety = GlobalCoachRoutineConstraintGuard.ContainsPersonalSafetyDisclosure(userMessage);
                var safetyActive = (currentState?.SafetyAdvisoryActive == true) ||
                    (result.UpdatedState.SafetyAdvisoryActive == true) ||
                    messageDisclosesSafety;
                var lastCompleted = result.Clarification is null
                    ? routing.Intent.ToString()
                    : currentState?.LastCompletedCapability;

                result = result with
                {
                    UpdatedState = result.UpdatedState with
                    {
                        SafetyAdvisoryActive = safetyActive ? true : null,
                        LastCompletedCapability = lastCompleted
                    }
                };
            }

            if (routing.HasMultipleIntents && result.Clarification is null)
            {
                var multiNote = " Si querés, en el próximo mensaje vemos la otra consulta por separado.";
                result = result with
                {
                    DeterministicFallbackAnswer = result.DeterministicFallbackAnswer + multiNote
                };
            }

            return result;
        }

        private static GlobalCoachCapabilityExecutionResult HandleTrainingProfile(
            GlobalCoachSnapshot snapshot,
            string userMessage)
        {
            if (snapshot.Profile is null)
            {
                return new GlobalCoachCapabilityExecutionResult(
                    DeterministicFallbackAnswer: "Todavía no tenés un perfil de entrenamiento completo. Podés configurarlo en tu perfil para que pueda orientarte mejor.",
                    SkipLlmComposer: true,
                    GroundedFacts: null,
                    StructuredContent: null,
                    Clarification: null,
                    Handoff: new GlobalCoachHandoffDto("profile", "Completar mi perfil", "/profile"),
                    UpdatedState: new GlobalCoachStructuredState(ActiveIntent: nameof(GlobalCoachIntent.TrainingProfileQuery)));
            }

            var p = snapshot.Profile;
            var answer = BuildProportionateProfileAnswer(p, userMessage);

            return new GlobalCoachCapabilityExecutionResult(
                DeterministicFallbackAnswer: answer,
                SkipLlmComposer: true,
                GroundedFacts: null,
                StructuredContent: new GlobalCoachStructuredContentDto(
                    SchemaVersion: 1,
                    Kind: "training_profile",
                    Title: "Tu perfil de entrenamiento",
                    Metrics:
                    [
                        new("Objetivo", FormatGoal(p.Goal)),
                        new("Frecuencia", $"{p.TrainingDaysPerWeek} días/sem"),
                        new("Duración", $"{p.SessionDurationMinutes} min"),
                        new("Equipamiento", $"{p.ConfiguredEquipmentCount} ítems")
                    ]),
                Clarification: null,
                Handoff: null,
                UpdatedState: new GlobalCoachStructuredState(ActiveIntent: nameof(GlobalCoachIntent.TrainingProfileQuery)));
        }

        private static string BuildProportionateProfileAnswer(
            GlobalCoachProfileContext p,
            string userMessage)
        {
            var text = GlobalCoachEntityResolver.NormalizeText(userMessage);
            var asksGoal = text.Contains("objetivo") || text.Contains("meta");
            var asksDays = text.Contains("cuantos dias") || text.Contains("frecuencia") ||
                text.Contains("dias por semana") || text.Contains("que dias") || text.Contains("dias entreno");
            var asksDuration = text.Contains("duracion") || text.Contains("cuanto dura") ||
                text.Contains("minutos") || text.Contains("tiempo por sesion");
            var asksEnvironment = text.Contains("entorno") || text.Contains("equipamiento") ||
                text.Contains("donde entreno") || text.Contains("gimnasio") || text.Contains("en casa");
            var asksLevel = text.Contains("nivel") || text.Contains("experiencia");

            var specificCount = (asksGoal ? 1 : 0) + (asksDays ? 1 : 0) + (asksDuration ? 1 : 0) +
                (asksEnvironment ? 1 : 0) + (asksLevel ? 1 : 0);

            if (specificCount == 1)
            {
                if (asksGoal)
                {
                    return $"Tu objetivo actual es {FormatGoal(p.Goal)}.";
                }

                if (asksDays)
                {
                    var dayUnit = p.TrainingDaysPerWeek == 1 ? "día" : "días";
                    return p.PreferredDays.Count > 0
                        ? $"Tenés configurados {p.TrainingDaysPerWeek} {dayUnit} de entrenamiento por semana: {FormatPreferredDays(p.PreferredDays)}."
                        : $"Tenés configurados {p.TrainingDaysPerWeek} {dayUnit} de entrenamiento por semana, sin días preferidos cargados.";
                }

                if (asksDuration)
                {
                    return $"Tenés configuradas sesiones de {p.SessionDurationMinutes} minutos.";
                }

                if (asksEnvironment)
                {
                    var equipText = p.ConfiguredEquipmentCount == 1
                        ? "1 elemento de equipamiento cargado"
                        : $"{p.ConfiguredEquipmentCount} elementos de equipamiento cargados";
                    return $"Tu perfil está configurado para entrenar {FormatEnvironment(p.TrainingEnvironment)}, con {equipText}.";
                }

                if (asksLevel)
                {
                    return $"Tu nivel de experiencia configurado es {FormatExperienceLevel(p.ExperienceLevel)}.";
                }
            }

            var daysText = p.PreferredDays.Count > 0
                ? $" ({FormatPreferredDays(p.PreferredDays)})"
                : string.Empty;

            return $"Tu perfil está configurado para {FormatGoal(p.Goal)} con nivel {FormatExperienceLevel(p.ExperienceLevel)}: " +
                $"{p.TrainingDaysPerWeek} días por semana{daysText}, sesiones de {p.SessionDurationMinutes} minutos, {FormatEnvironment(p.TrainingEnvironment)}.";
        }

        private static string FormatPreferredDays(IReadOnlyList<DiaSemana> days)
        {
            var names = days.Select(d => d.ToString().ToLowerInvariant()).ToArray();
            return names.Length switch
            {
                0 => string.Empty,
                1 => names[0],
                _ => string.Join(", ", names[..^1]) + " y " + names[^1]
            };
        }

        private static string FormatExperienceLevel(NivelExperiencia level) => level switch
        {
            NivelExperiencia.Principiante => "principiante",
            NivelExperiencia.Intermedio => "intermedio",
            NivelExperiencia.Avanzado => "avanzado",
            _ => level.ToString().ToLowerInvariant()
        };

        private async Task<GlobalCoachCapabilityExecutionResult> HandleActiveRoutineAsync(
            GlobalCoachSnapshot snapshot,
            CancellationToken cancellationToken)
        {
            if (snapshot.ActiveRoutine is null)
            {
                return new GlobalCoachCapabilityExecutionResult(
                    DeterministicFallbackAnswer: "No tenés ninguna rutina activa en este momento. Podés crear una o generar una propuesta con el planificador de rutinas.",
                    SkipLlmComposer: true,
                    GroundedFacts: null,
                    StructuredContent: null,
                    Clarification: null,
                    Handoff: new GlobalCoachHandoffDto("routine_planner", "Ir al planificador de rutinas", "/coach/routines"),
                    UpdatedState: new GlobalCoachStructuredState(ActiveIntent: nameof(GlobalCoachIntent.ActiveRoutineQuery)));
            }

            var detail = await _contextBuilder.GetRoutineDetailAsync(
                snapshot.ActiveRoutine.RoutineId,
                cancellationToken);

            var dayHighlights = (detail?.Days.Select(d =>
                {
                    var exNames = d.Exercises.Count > 0
                        ? string.Join(", ", d.Exercises.Select(e => e.ExerciseName))
                        : "sin ejercicios";
                    return $"Día {d.Order} ({d.Name}): {exNames}";
                })
                ?? snapshot.ActiveRoutine.Days.Select(d =>
                    $"Día {d.Order}: {d.Name} ({d.ExerciseCount} {(d.ExerciseCount == 1 ? "ejercicio" : "ejercicios")})"))
                .ToArray();

            var dayNames = snapshot.ActiveRoutine.Days
                .OrderBy(d => d.Order)
                .Select(d => d.Name)
                .Where(n => !string.IsNullOrWhiteSpace(n))
                .ToArray();

            var daysSummary = dayNames.Length switch
            {
                0 => string.Empty,
                1 => $": {dayNames[0]}",
                <= 4 => $": {string.Join(", ", dayNames[..^1])} y {dayNames[^1]}",
                _ => string.Empty
            };

            var answer = $"Tu rutina activa es «{snapshot.ActiveRoutine.Name}» y tiene {snapshot.ActiveRoutine.TotalDays} " +
                $"{(snapshot.ActiveRoutine.TotalDays == 1 ? "día" : "días")}{daysSummary}.";

            return new GlobalCoachCapabilityExecutionResult(
                DeterministicFallbackAnswer: answer,
                SkipLlmComposer: true,
                GroundedFacts: null,
                StructuredContent: new GlobalCoachStructuredContentDto(
                    SchemaVersion: 1,
                    Kind: "routine_summary",
                    Title: snapshot.ActiveRoutine.Name,
                    Subtitle: $"{snapshot.ActiveRoutine.TotalDays} {(snapshot.ActiveRoutine.TotalDays == 1 ? "día configurado" : "días configurados")}",
                    Highlights: dayHighlights),
                Clarification: null,
                Handoff: null,
                UpdatedState: new GlobalCoachStructuredState(
                    ActiveIntent: nameof(GlobalCoachIntent.ActiveRoutineQuery),
                    SelectedRoutineId: snapshot.ActiveRoutine.RoutineId));
        }

        private static GlobalCoachCapabilityExecutionResult HandleTrainingSchedule(GlobalCoachSnapshot snapshot)
        {
            if (snapshot.ActiveRoutine is null)
            {
                return new GlobalCoachCapabilityExecutionResult(
                    DeterministicFallbackAnswer: "No tenés una rutina activa para revisar la planificación semanal.",
                    SkipLlmComposer: true,
                    GroundedFacts: null,
                    StructuredContent: null,
                    Clarification: null,
                    Handoff: new GlobalCoachHandoffDto("routines", "Ver mis rutinas", "/routines"),
                    UpdatedState: new GlobalCoachStructuredState(ActiveIntent: nameof(GlobalCoachIntent.TrainingScheduleQuery)));
            }

            var days = snapshot.ActiveRoutine.Days
                .Select(d => d.DayOfWeek.HasValue
                    ? $"{d.DayOfWeek.Value}: {d.Name}"
                    : $"Día {d.Order} (sin día fijo): {d.Name}")
                .ToArray();

            var ambiguityNote = snapshot.ActiveRoutine.HasScheduleAmbiguity
                ? " Como algunos días no tienen un día de la semana asignado, no puedo asumir automáticamente cuál te toca hoy; elegí el día que quieras entrenar."
                : " Para confirmar cuál te corresponde hoy según tu hora local, indicame qué día querés revisar.";

            return new GlobalCoachCapabilityExecutionResult(
                DeterministicFallbackAnswer: $"Tu rutina «{snapshot.ActiveRoutine.Name}» está organizada así: {string.Join(" · ", days)}.{ambiguityNote}",
                SkipLlmComposer: true,
                GroundedFacts: null,
                StructuredContent: new GlobalCoachStructuredContentDto(
                    SchemaVersion: 1,
                    Kind: "routine_summary",
                    Title: $"Planificación · {snapshot.ActiveRoutine.Name}",
                    Highlights: days),
                Clarification: null,
                Handoff: null,
                UpdatedState: new GlobalCoachStructuredState(
                    ActiveIntent: nameof(GlobalCoachIntent.TrainingScheduleQuery),
                    SelectedRoutineId: snapshot.ActiveRoutine.RoutineId));
        }

        private async Task<GlobalCoachCapabilityExecutionResult> HandleTrainingHistoryAsync(
            CancellationToken cancellationToken)
        {
            var history = await _contextBuilder.GetRecentCompletedSessionsAsync(
                cancellationToken: cancellationToken);

            if (history.Sessions.Count == 0)
            {
                return new GlobalCoachCapabilityExecutionResult(
                    DeterministicFallbackAnswer: "No encontré sesiones completadas recientes en tu historial.",
                    SkipLlmComposer: true,
                    GroundedFacts: null,
                    StructuredContent: null,
                    Clarification: null,
                    Handoff: new GlobalCoachHandoffDto("history", "Ver historial", "/history"),
                    UpdatedState: new GlobalCoachStructuredState(ActiveIntent: nameof(GlobalCoachIntent.TrainingHistoryQuery)));
            }

            var highlights = history.Sessions
                .Select(s =>
                {
                    var label = string.IsNullOrWhiteSpace(s.RoutineDayName) ? "Entrenamiento" : s.RoutineDayName;
                    var date = (s.CompletedAtUtc ?? s.StartedAtUtc).ToString("dd/MM/yyyy");
                    var setsText = s.CompletedSets == 0
                        ? "sin series registradas"
                        : s.CompletedSets == 1
                            ? "1 serie"
                            : $"{s.CompletedSets} series";
                    return $"{date} · {label} ({setsText})";
                })
                .ToArray();

            var latestSession = history.Sessions[0];
            var latestLabel = string.IsNullOrWhiteSpace(latestSession.RoutineDayName) ? "Entrenamiento" : latestSession.RoutineDayName;
            var latestDate = (latestSession.CompletedAtUtc ?? latestSession.StartedAtUtc).ToString("dd/MM/yyyy");
            var latestSetsText = latestSession.CompletedSets == 0
                ? "sin series registradas"
                : latestSession.CompletedSets == 1
                    ? "1 serie"
                    : $"{latestSession.CompletedSets} series";

            var answer = history.Sessions.Count == 1
                ? $"Tenés 1 entrenamiento completado reciente: {latestLabel} el {latestDate} ({latestSetsText})."
                : $"Tenés {history.Sessions.Count} entrenamientos completados recientes (muestro hasta los últimos {history.AppliedLimit}). El último fue {latestLabel} el {latestDate} ({latestSetsText}).";

            return new GlobalCoachCapabilityExecutionResult(
                DeterministicFallbackAnswer: answer,
                SkipLlmComposer: true,
                GroundedFacts: null,
                StructuredContent: new GlobalCoachStructuredContentDto(
                    SchemaVersion: 1,
                    Kind: "recent_history",
                    Title: "Historial reciente",
                    Subtitle: $"Últimas {history.Sessions.Count} sesiones completadas (máx. {history.AppliedLimit})",
                    Highlights: highlights),
                Clarification: null,
                Handoff: new GlobalCoachHandoffDto("history", "Ver historial completo", "/history"),
                UpdatedState: new GlobalCoachStructuredState(
                    ActiveIntent: nameof(GlobalCoachIntent.TrainingHistoryQuery),
                    ReferencedSessionId: history.Sessions[0].SessionId));
        }

        private async Task<GlobalCoachCapabilityExecutionResult> HandleProgressQueryAsync(
            GlobalCoachRoutingDecision routing,
            string userMessage,
            GlobalCoachSnapshot snapshot,
            GlobalCoachStructuredState? currentState,
            CancellationToken cancellationToken)
        {
            var resolution = await _entityResolver.ResolveExerciseAsync(
                routing.ExerciseMention,
                snapshot,
                currentState,
                cancellationToken);

            if (resolution.Status == EntityResolutionStatus.Ambiguous)
            {
                var optionsText = string.Join(" o ", resolution.AmbiguousOptions);
                var question = $"¿A cuál ejercicio te referís: {optionsText}?";
                return new GlobalCoachCapabilityExecutionResult(
                    DeterministicFallbackAnswer: question,
                    SkipLlmComposer: true,
                    GroundedFacts: null,
                    StructuredContent: null,
                    Clarification: new GlobalCoachClarificationDto("select_exercise", question, resolution.AmbiguousOptions),
                    Handoff: null,
                    UpdatedState: new GlobalCoachStructuredState(
                        ActiveIntent: nameof(GlobalCoachIntent.ProgressQuery),
                        PendingClarificationCode: "select_exercise",
                        PendingExerciseOptions: resolution.AmbiguousOptions));
            }

            if (resolution.Status == EntityResolutionStatus.NotFound || !resolution.ExerciseId.HasValue)
            {
                var suggestedOptions = await GetSuggestedRoutineExerciseNamesAsync(snapshot, cancellationToken);
                var cleanMention = routing.ExerciseMention?.Trim();

                string question;
                if (!string.IsNullOrWhiteSpace(cleanMention))
                {
                    question = suggestedOptions.Count > 0
                        ? $"No encontré «{cleanMention}» en el catálogo de ejercicios. ¿Querés revisar alguno de tu rutina o decirme el nombre exacto?"
                        : $"No encontré «{cleanMention}» en el catálogo de ejercicios. Decime el nombre exacto del ejercicio que querés revisar (por ejemplo, Press banca con barra o Sentadilla con barra).";
                }
                else
                {
                    question = "¿Sobre qué ejercicio querés revisar tu progreso?";
                }

                return new GlobalCoachCapabilityExecutionResult(
                    DeterministicFallbackAnswer: question,
                    SkipLlmComposer: true,
                    GroundedFacts: null,
                    StructuredContent: null,
                    Clarification: new GlobalCoachClarificationDto("select_exercise", question, suggestedOptions),
                    Handoff: null,
                    UpdatedState: new GlobalCoachStructuredState(
                        ActiveIntent: nameof(GlobalCoachIntent.ProgressQuery),
                        PendingClarificationCode: "select_exercise",
                        PendingExerciseOptions: null));
            }

            var progress = await _sender.Send(
                new GetCoachProgressQuery(resolution.ExerciseId.Value),
                cancellationToken);

            var exposures = await _contextBuilder.GetRecentExerciseExposuresAsync(
                resolution.ExerciseId.Value,
                cancellationToken);

            var exerciseName = resolution.ExerciseName ?? "ese ejercicio";
            var grounding = GlobalCoachProgressGrounding.Build(exerciseName, progress, exposures);
            var isDirectEffort = GlobalCoachProgressGrounding.IsDirectEffortQuestion(userMessage);
            var isDirectLastExposure = !isDirectEffort && GlobalCoachProgressGrounding.IsDirectLastExposureQuestion(userMessage);
            var skipLlm = isDirectEffort || isDirectLastExposure || progress.Analysis.ValidExposureCount == 0;

            var structured = new GlobalCoachStructuredContentDto(
                SchemaVersion: 1,
                Kind: "exercise_progress",
                Title: exerciseName,
                Subtitle: grounding.StructuredSubtitle,
                Metrics:
                [
                    new("Sesiones analizadas", progress.Analysis.DistinctSessionCount.ToString()),
                    new("Sesiones comparables", progress.Analysis.ComparableExposureCount.ToString()),
                    new("Evidencia", FormatEvidenceLevel(progress.Recommendation.EvidenceLevel))
                ],
                Highlights: grounding.StructuredHighlights);

            var groundingContract = await BuildProgressGroundingContractAsync(
                exerciseName,
                progress,
                exposures,
                grounding,
                snapshot.Profile?.ExperienceLevel,
                cancellationToken);

            return new GlobalCoachCapabilityExecutionResult(
                DeterministicFallbackAnswer: isDirectEffort
                    ? grounding.DeterministicEffortAnswer
                    : isDirectLastExposure
                        ? grounding.DeterministicLastExposureAnswer
                        : grounding.DeterministicProgressFallback,
                SkipLlmComposer: skipLlm,
                GroundedFacts: skipLlm ? null : grounding.GroundedFactsForModel,
                StructuredContent: structured,
                Clarification: null,
                Handoff: null,
                UpdatedState: new GlobalCoachStructuredState(
                    ActiveIntent: nameof(GlobalCoachIntent.ProgressQuery),
                    SelectedExerciseId: resolution.ExerciseId.Value,
                    PendingClarificationCode: null),
                GroundingExpectations: grounding.Expectations,
                GroundingContract: groundingContract);
        }

        private async Task<IReadOnlyList<string>> GetSuggestedRoutineExerciseNamesAsync(
            GlobalCoachSnapshot snapshot,
            CancellationToken cancellationToken)
        {
            if (snapshot.ActiveRoutine is null)
                return [];

            var detail = await _contextBuilder.GetRoutineDetailAsync(
                snapshot.ActiveRoutine.RoutineId,
                cancellationToken);

            if (detail is null)
                return [];

            return detail.Days
                .SelectMany(d => d.Exercises)
                .Select(e => e.ExerciseName)
                .Where(n => !string.IsNullOrWhiteSpace(n))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .Take(4)
                .ToArray();
        }

        private static string FormatEvidenceLevel(string evidenceLevel) => evidenceLevel switch
        {
            "High" or "Sufficient" => "Suficiente",
            "Medium" or "Moderate" => "Moderada",
            "Low" => "Limitada",
            "None" or "Insufficient" => "Insuficiente",
            _ => evidenceLevel
        };

        private async Task<GlobalCoachCapabilityExecutionResult> HandlePostSessionReviewAsync(
            GlobalCoachRoutingDecision routing,
            string userMessage,
            GlobalCoachSnapshot snapshot,
            GlobalCoachStructuredState? currentState,
            CancellationToken cancellationToken)
        {
            var sessionRef = await _entityResolver.ResolveCompletedSessionAsync(
                routing.SessionReference,
                snapshot,
                currentState,
                cancellationToken);

            if (sessionRef is null)
            {
                return new GlobalCoachCapabilityExecutionResult(
                    DeterministicFallbackAnswer: "Todavía no tenés un entrenamiento completado para analizar.",
                    SkipLlmComposer: true,
                    GroundedFacts: null,
                    StructuredContent: null,
                    Clarification: null,
                    Handoff: null,
                    UpdatedState: new GlobalCoachStructuredState(ActiveIntent: nameof(GlobalCoachIntent.PostSessionReview)));
            }

            var summary = await _sender.Send(
                new GetPostSessionCoachSummaryQuery(sessionRef.SessionId),
                cancellationToken);

            // Map natural Global Coach phrasings to PostSessionCoachAnswerResolver's deterministic intents
            var normalizedQuestion = GlobalCoachEntityResolver.NormalizeText(userMessage);
            var asksAboutRirZero = normalizedQuestion.Contains("rir 0");
            var effectiveQuestion = normalizedQuestion.Contains("rendi mal") || asksAboutRirZero
                ? "¿Dónde rendí peor?"
                : normalizedQuestion.Contains("mejorar")
                    ? "¿Qué debería mirar la próxima vez?"
                    : userMessage;

            // 100% deterministic Post-Session resolver preserving V2.1 Performance Semantics Polish
            var answer = PostSessionCoachAnswerResolver.Resolve(summary, effectiveQuestion);
            if (asksAboutRirZero
                && summary.ExcessiveEffortEvents > 0
                && !answer.Contains("no implica necesariamente", StringComparison.OrdinalIgnoreCase))
            {
                answer = "Entrenar con RIR 0 indica mayor proximidad al fallo y no implica necesariamente bajo rendimiento si cumpliste las repeticiones previstas. " + answer;
            }

            return new GlobalCoachCapabilityExecutionResult(
                DeterministicFallbackAnswer: answer,
                SkipLlmComposer: true,
                GroundedFacts: null,
                StructuredContent: new GlobalCoachStructuredContentDto(
                    SchemaVersion: 1,
                    Kind: "post_session_summary",
                    Title: string.IsNullOrWhiteSpace(sessionRef.RoutineDayName)
                        ? "Último entrenamiento completado"
                        : sessionRef.RoutineDayName,
                    Metrics:
                    [
                        new("Ejercicios", $"{summary.CompletedExercises}/{summary.TotalExercises}"),
                        new("Series", summary.CompletedSets.ToString()),
                        new("Duración", sessionRef.DurationMinutes.HasValue ? $"{sessionRef.DurationMinutes} min" : "—")
                    ]),
                Clarification: null,
                Handoff: new GlobalCoachHandoffDto("history", "Ver detalle de la sesión", $"/history/{sessionRef.SessionId}"),
                UpdatedState: new GlobalCoachStructuredState(
                    ActiveIntent: nameof(GlobalCoachIntent.PostSessionReview),
                    ReferencedSessionId: sessionRef.SessionId));
        }

        private static GlobalCoachCapabilityExecutionResult HandleActiveSessionQuery(GlobalCoachSnapshot snapshot)
        {
            if (snapshot.ActiveSession is null)
            {
                return new GlobalCoachCapabilityExecutionResult(
                    DeterministicFallbackAnswer: "No tenés ninguna sesión de entrenamiento en curso en este momento.",
                    SkipLlmComposer: true,
                    GroundedFacts: null,
                    StructuredContent: null,
                    Clarification: null,
                    Handoff: null,
                    UpdatedState: new GlobalCoachStructuredState(ActiveIntent: nameof(GlobalCoachIntent.ActiveSessionQuery)));
            }

            var s = snapshot.ActiveSession;
            var name = string.IsNullOrWhiteSpace(s.RoutineDayName) ? "tu entrenamiento actual" : $"«{s.RoutineDayName}»";
            var answer = $"Tenés una sesión en curso ({name}) con {s.CompletedSets} " +
                $"{(s.CompletedSets == 1 ? "serie completada" : "series completadas")} sobre {s.TotalExercises} ejercicios.";

            return new GlobalCoachCapabilityExecutionResult(
                DeterministicFallbackAnswer: answer,
                SkipLlmComposer: true,
                GroundedFacts: null,
                StructuredContent: null,
                Clarification: null,
                Handoff: new GlobalCoachHandoffDto("training", "Retomar entrenamiento", "/training"),
                UpdatedState: new GlobalCoachStructuredState(
                    ActiveIntent: nameof(GlobalCoachIntent.ActiveSessionQuery),
                    ReferencedSessionId: s.SessionId));
        }

        private static GlobalCoachCapabilityExecutionResult HandleActiveSessionHandoff(GlobalCoachSnapshot snapshot)
        {
            if (snapshot.ActiveSession is null)
            {
                return new GlobalCoachCapabilityExecutionResult(
                    DeterministicFallbackAnswer: "No tenés una sesión en curso en este momento. Para registrar series o usar el Coach en vivo, iniciá un entrenamiento desde Entrenar.",
                    SkipLlmComposer: true,
                    GroundedFacts: null,
                    StructuredContent: null,
                    Clarification: null,
                    Handoff: new GlobalCoachHandoffDto("routines", "Elegir sesión para entrenar", "/routines"),
                    UpdatedState: new GlobalCoachStructuredState(ActiveIntent: nameof(GlobalCoachIntent.ActiveSessionHandoff)));
            }

            return new GlobalCoachCapabilityExecutionResult(
                DeterministicFallbackAnswer: "Para registrar series, manejar descansos o hacer ajustes durante tu entrenamiento en curso, continuá en la pantalla de Entrenamiento con el Coach en vivo.",
                SkipLlmComposer: true,
                GroundedFacts: null,
                StructuredContent: null,
                Clarification: null,
                Handoff: new GlobalCoachHandoffDto(
                    "training",
                    "Ir al entrenamiento en curso",
                    "/training",
                    "El Coach global no modifica tu sesión activa directamente."),
                UpdatedState: new GlobalCoachStructuredState(
                    ActiveIntent: nameof(GlobalCoachIntent.ActiveSessionHandoff),
                    ReferencedSessionId: snapshot.ActiveSession.SessionId));
        }

        private async Task<GlobalCoachCapabilityExecutionResult> HandleRoutinePlanningAsync(
            Guid conversationId,
            Guid turnId,
            string userMessage,
            GlobalCoachSnapshot snapshot,
            GlobalCoachStructuredState? currentState,
            CancellationToken cancellationToken)
        {
            var normalizedText = GlobalCoachEntityResolver.NormalizeText(userMessage);

            // Handle follow-up choices when clarify_routine_focus is pending
            if (string.Equals(currentState?.PendingClarificationCode, GlobalCoachRoutineConstraintGuard.ClarifyRoutineFocusCode, StringComparison.Ordinal))
            {
                if (normalizedText.Contains("hoy"))
                {
                    var muscle = GlobalCoachRoutineConstraintGuard.ExtractMuscleMention(userMessage)
                        ?? currentState?.PendingMuscleFocus
                        ?? "ese grupo muscular";
                    return BuildTrainMuscleTodayResponse(snapshot, muscle);
                }

                if (normalizedText.Contains("priorizar") ||
                    normalizedText.Contains("prioridad") ||
                    normalizedText.Contains("semanal"))
                {
                    var muscle = GlobalCoachRoutineConstraintGuard.ExtractMuscleMention(userMessage)
                        ?? currentState?.PendingMuscleFocus
                        ?? "un grupo muscular específico";
                    var msg =
                        $"Puedo prepararte una rutina general basada en tu perfil, pero todavía no puedo darle una prioridad específica a {muscle} dentro de la planificación semanal. Si querés, puedo armar una rutina general con tu perfil actual o podés revisar tus rutinas actuales.";
                    return new GlobalCoachCapabilityExecutionResult(
                        DeterministicFallbackAnswer: msg,
                        SkipLlmComposer: true,
                        GroundedFacts: null,
                        StructuredContent: null,
                        Clarification: new GlobalCoachClarificationDto(
                            GlobalCoachRoutineConstraintGuard.ConfirmCurrentProfileCode,
                            "¿Querés generar una rutina general con tu perfil actual?",
                            ["Usar mi perfil actual"]),
                        Handoff: new GlobalCoachHandoffDto("routines", "Ver mis rutinas", "/routines"),
                        UpdatedState: new GlobalCoachStructuredState(
                            ActiveIntent: nameof(GlobalCoachIntent.RoutinePlanning),
                            PendingClarificationCode: GlobalCoachRoutineConstraintGuard.ConfirmCurrentProfileCode,
                            PendingMuscleFocus: currentState?.PendingMuscleFocus));
                }

                if (GlobalCoachRoutineConstraintGuard.IsAmbiguousShortFollowUp(userMessage))
                {
                    var msg =
                        "Todavía necesito confirmar qué preferís antes de generar una propuesta: ¿entrenar hoy un día de tu rutina actual o revisar las opciones para tu rutina semanal?";
                    var options = snapshot.ActiveRoutine is { Days.Count: > 0 }
                        ? new[] { "Entrenar hoy", "Priorizar en mi rutina" }
                        : new[] { "Priorizar en mi rutina", "Usar mi perfil actual" };

                    return new GlobalCoachCapabilityExecutionResult(
                        DeterministicFallbackAnswer: msg,
                        SkipLlmComposer: true,
                        GroundedFacts: null,
                        StructuredContent: null,
                        Clarification: new GlobalCoachClarificationDto(
                            GlobalCoachRoutineConstraintGuard.ClarifyRoutineFocusCode,
                            msg,
                            options),
                        Handoff: null,
                        UpdatedState: new GlobalCoachStructuredState(
                            ActiveIntent: nameof(GlobalCoachIntent.RoutinePlanning),
                            PendingClarificationCode: GlobalCoachRoutineConstraintGuard.ClarifyRoutineFocusCode,
                            PendingMuscleFocus: currentState?.PendingMuscleFocus));
                }
            }

            // Preserve pending profile/constraint confirmation when user replies ambiguously ("dale", "cuatro días", "sí")
            if (string.Equals(currentState?.PendingClarificationCode, GlobalCoachRoutineConstraintGuard.ConfirmCurrentProfileCode, StringComparison.Ordinal) &&
                !GlobalCoachProposalParameterExtractor.ExplicitlyAcceptsCurrentProfile(userMessage) &&
                GlobalCoachRoutineConstraintGuard.IsAmbiguousShortFollowUp(userMessage))
            {
                var msg =
                    "Antes de generar una rutina general necesito que confirmes explícitamente si querés usar tu perfil actual (sin la personalización anterior) o si preferís actualizar tu perfil primero.";
                return new GlobalCoachCapabilityExecutionResult(
                    DeterministicFallbackAnswer: msg,
                    SkipLlmComposer: true,
                    GroundedFacts: null,
                    StructuredContent: null,
                    Clarification: new GlobalCoachClarificationDto(
                        GlobalCoachRoutineConstraintGuard.ConfirmCurrentProfileCode,
                        msg,
                        ["Usar mi perfil actual"]),
                    Handoff: new GlobalCoachHandoffDto("profile", "Actualizar mi perfil", "/profile"),
                    UpdatedState: new GlobalCoachStructuredState(
                        ActiveIntent: nameof(GlobalCoachIntent.RoutinePlanning),
                        PendingClarificationCode: GlobalCoachRoutineConstraintGuard.ConfirmCurrentProfileCode));
            }

            // Direct "Quiero entrenar <músculo> hoy" (single-day training intent, not weekly routine planning)
            if (!normalizedText.Contains("rutina") &&
                normalizedText.Contains("hoy") &&
                normalizedText.Contains("entrenar") &&
                GlobalCoachRoutineConstraintGuard.ExtractMuscleMention(userMessage) is { } directMuscle)
            {
                return BuildTrainMuscleTodayResponse(snapshot, directMuscle);
            }

            if (_proposalService is null)
            {
                return new GlobalCoachCapabilityExecutionResult(
                    DeterministicFallbackAnswer: "Todavía no puedo generar ni guardar rutinas directamente desde esta conversación, pero podés armar una propuesta personalizada en el Planificador de rutinas.",
                    SkipLlmComposer: true,
                    GroundedFacts: null,
                    StructuredContent: null,
                    Clarification: null,
                    Handoff: new GlobalCoachHandoffDto(
                        "routine_planner",
                        "Abrir Planificador de rutinas",
                        "/coach/routines",
                        "Generación y confirmación guiada con tu perfil actual."),
                    UpdatedState: new GlobalCoachStructuredState(ActiveIntent: nameof(GlobalCoachIntent.RoutinePlanning)));
            }

            if (snapshot.Profile is null)
            {
                return new GlobalCoachCapabilityExecutionResult(
                    DeterministicFallbackAnswer: "Para preparar una propuesta de rutina primero necesito que completes tu perfil de entrenamiento (objetivo, días, duración y equipamiento). Podés configurarlo en tu perfil.",
                    SkipLlmComposer: true,
                    GroundedFacts: null,
                    StructuredContent: null,
                    Clarification: null,
                    Handoff: new GlobalCoachHandoffDto("profile", "Completar mi perfil", "/profile"),
                    UpdatedState: new GlobalCoachStructuredState(ActiveIntent: nameof(GlobalCoachIntent.RoutinePlanning)));
            }

            var guard = GlobalCoachRoutineConstraintGuard.Evaluate(
                userMessage,
                snapshot.Profile,
                currentState?.PendingClarificationCode);

            switch (guard.Outcome)
            {
                case RoutineConstraintGuardOutcome.NoModificationConfirmed:
                    return new GlobalCoachCapabilityExecutionResult(
                        DeterministicFallbackAnswer: guard.Explanation!,
                        SkipLlmComposer: true,
                        GroundedFacts: null,
                        StructuredContent: null,
                        Clarification: null,
                        Handoff: null,
                        UpdatedState: new GlobalCoachStructuredState(
                            ActiveIntent: nameof(GlobalCoachIntent.ActiveRoutineQuery),
                            PendingClarificationCode: null));

                case RoutineConstraintGuardOutcome.SafetyConservativeBlock:
                    return new GlobalCoachCapabilityExecutionResult(
                        DeterministicFallbackAnswer: guard.Explanation!,
                        SkipLlmComposer: true,
                        GroundedFacts: null,
                        StructuredContent: null,
                        Clarification: null,
                        Handoff: null,
                        UpdatedState: new GlobalCoachStructuredState(
                            ActiveIntent: nameof(GlobalCoachIntent.RoutinePlanning),
                            PendingClarificationCode: GlobalCoachRoutineConstraintGuard.SafetyConservativeCode,
                            SafetyAdvisoryActive: true));

                case RoutineConstraintGuardOutcome.AmbiguousMuscleSpecialization:
                {
                    var label = guard.DetectedMuscleLabel ?? "ese grupo muscular";
                    var options = snapshot.ActiveRoutine is { Days.Count: > 0 }
                        ? new[] { $"Entrenar {label} hoy", $"Priorizar {label} en mi rutina" }
                        : new[] { $"Priorizar {label} en mi rutina", "Usar mi perfil actual" };

                    return new GlobalCoachCapabilityExecutionResult(
                        DeterministicFallbackAnswer: guard.Explanation!,
                        SkipLlmComposer: true,
                        GroundedFacts: null,
                        StructuredContent: null,
                        Clarification: new GlobalCoachClarificationDto(
                            GlobalCoachRoutineConstraintGuard.ClarifyRoutineFocusCode,
                            guard.Explanation!,
                            options),
                        Handoff: null,
                        UpdatedState: new GlobalCoachStructuredState(
                            ActiveIntent: nameof(GlobalCoachIntent.RoutinePlanning),
                            PendingClarificationCode: GlobalCoachRoutineConstraintGuard.ClarifyRoutineFocusCode,
                            PendingMuscleFocus: guard.DetectedMuscleLabel));
                }

                case RoutineConstraintGuardOutcome.ProfileMismatch:
                case RoutineConstraintGuardOutcome.UnsupportedConstraint:
                    return new GlobalCoachCapabilityExecutionResult(
                        DeterministicFallbackAnswer: guard.Explanation!,
                        SkipLlmComposer: true,
                        GroundedFacts: null,
                        StructuredContent: null,
                        Clarification: guard.AllowCurrentProfileFallback
                            ? new GlobalCoachClarificationDto(
                                GlobalCoachRoutineConstraintGuard.ConfirmCurrentProfileCode,
                                guard.Explanation!,
                                ["Usar mi perfil actual"])
                            : null,
                        Handoff: guard.SuggestProfileHandoff
                            ? new GlobalCoachHandoffDto(
                                "profile",
                                "Actualizar mi perfil",
                                "/profile",
                                "El planificador usa siempre tu perfil guardado.")
                            : new GlobalCoachHandoffDto("routines", "Ver mis rutinas", "/routines"),
                        UpdatedState: new GlobalCoachStructuredState(
                            ActiveIntent: nameof(GlobalCoachIntent.RoutinePlanning),
                            PendingClarificationCode: guard.AllowCurrentProfileFallback
                                ? GlobalCoachRoutineConstraintGuard.ConfirmCurrentProfileCode
                                : null));
            }

            if (currentState?.SafetyAdvisoryActive == true)
            {
                return new GlobalCoachCapabilityExecutionResult(
                    DeterministicFallbackAnswer: "Cuando hay dolor, lesión o una indicación médica no preparo una propuesta automática de rutina porque el planificador no puede evaluar seguridad clínica. Consultá con un profesional de la salud antes de modificar tu entrenamiento.",
                    SkipLlmComposer: true,
                    GroundedFacts: null,
                    StructuredContent: null,
                    Clarification: null,
                    Handoff: null,
                    UpdatedState: new GlobalCoachStructuredState(
                        ActiveIntent: nameof(GlobalCoachIntent.RoutinePlanning),
                        PendingClarificationCode: GlobalCoachRoutineConstraintGuard.SafetyConservativeCode,
                        SafetyAdvisoryActive: true));
            }

            var proposal = await _sender.Send(new GenerateRoutineProposalQuery(), cancellationToken);
            var prepared = _proposalService.PrepareRoutineProposal(conversationId, proposal);
            var summary = prepared.Summary;

            var warningSuffix = summary.IsFeasible && summary.Warnings.Count > 0
                ? $" Advertencia importante: {string.Join(" ", summary.Warnings)}"
                : string.Empty;

            var answer = summary.IsFeasible
                ? $"Preparé una propuesta de rutina de {proposal.Days.Count} días por semana basada en tu perfil.{warningSuffix} Todavía no se creó ni modificó ninguna rutina: revisá el detalle para confirmarla o cancelarla."
                : $"Con tu configuración actual la rutina no es viable y no puede confirmarse. Revisá tu perfil o equipamiento disponible antes de volver a intentarlo.";

            var structured = new GlobalCoachStructuredContentDto(
                SchemaVersion: 1,
                Kind: "routine_proposal",
                Title: summary.Title,
                Subtitle: summary.Subtitle,
                Metrics: summary.Metrics,
                Highlights: summary.Highlights);

            var routineWarnings = summary.Warnings
                .Select((w, i) => new GlobalCoachRequiredWarning(
                    $"routine_warning_{i + 1}",
                    summary.IsFeasible ? GlobalCoachWarningCategory.CapabilityLimitation : GlobalCoachWarningCategory.Feasibility,
                    w,
                    RequiredInAnswer: true))
                .ToArray();

            return new GlobalCoachCapabilityExecutionResult(
                DeterministicFallbackAnswer: answer,
                SkipLlmComposer: true,
                GroundedFacts: null,
                StructuredContent: structured,
                Clarification: null,
                Handoff: null,
                UpdatedState: new GlobalCoachStructuredState(
                    ActiveIntent: nameof(GlobalCoachIntent.RoutinePlanning),
                    PendingClarificationCode: null,
                    ActiveProposalId: summary.ProposalId,
                    ActiveProposalType: summary.Type),
                Proposal: summary,
                PendingProposalCommit: prepared.CommitPayload,
                GroundingContract: new GlobalCoachGroundingContract(
                    Capability: nameof(GlobalCoachIntent.RoutinePlanning),
                    ResponseMode: GlobalCoachResponseMode.DeterministicOnly,
                    PrimaryEntityName: summary.Title,
                    DataAvailability: GlobalCoachDataAvailability.Available,
                    Facts: [],
                    AllowedClaims: [],
                    ForbiddenClaims: ["confirmed_execution"],
                    Warnings: routineWarnings,
                    ProposalStatus: summary.Status));
        }

        private static GlobalCoachCapabilityExecutionResult BuildTrainMuscleTodayResponse(
            GlobalCoachSnapshot snapshot,
            string muscleLabel)
        {
            if (snapshot.ActiveRoutine is null || snapshot.ActiveRoutine.Days.Count == 0)
            {
                return new GlobalCoachCapabilityExecutionResult(
                    DeterministicFallbackAnswer: $"Todavía no puedo generar una sesión libre de {muscleLabel} sin una rutina activa. Primero necesitás tener una rutina configurada para iniciar o adaptar un entrenamiento.",
                    SkipLlmComposer: true,
                    GroundedFacts: null,
                    StructuredContent: null,
                    Clarification: null,
                    Handoff: new GlobalCoachHandoffDto("routines", "Ver mis rutinas", "/routines"),
                    UpdatedState: new GlobalCoachStructuredState(
                        ActiveIntent: nameof(GlobalCoachIntent.ActiveRoutineQuery),
                        PendingClarificationCode: null));
            }

            var matchingDays = GlobalCoachRoutineConstraintGuard.FindMatchingRoutineDays(
                snapshot.ActiveRoutine,
                muscleLabel);

            if (matchingDays.Count == 0)
            {
                return new GlobalCoachCapabilityExecutionResult(
                    DeterministicFallbackAnswer: $"En tu rutina activa («{snapshot.ActiveRoutine.Name}») no encontré un día específico de {muscleLabel}, y por ahora no puedo generar una sesión libre fuera de tus días configurados. Podés revisar tus días disponibles en Rutinas.",
                    SkipLlmComposer: true,
                    GroundedFacts: null,
                    StructuredContent: null,
                    Clarification: null,
                    Handoff: new GlobalCoachHandoffDto("routines", "Ver mi rutina", "/routines"),
                    UpdatedState: new GlobalCoachStructuredState(
                        ActiveIntent: nameof(GlobalCoachIntent.ActiveRoutineQuery),
                        PendingClarificationCode: null));
            }

            if (matchingDays.Count == 1)
            {
                var day = matchingDays[0];
                var exerciseUnit = day.ExerciseCount == 1 ? "ejercicio" : "ejercicios";
                return new GlobalCoachCapabilityExecutionResult(
                    DeterministicFallbackAnswer: $"En tu rutina activa tenés «{day.Name}» ({day.ExerciseCount} {exerciseUnit}). Podés iniciarlo desde Entrenar o decirme si querés adaptarlo para hoy (por ejemplo, con menos tiempo o más liviano).",
                    SkipLlmComposer: true,
                    GroundedFacts: null,
                    StructuredContent: null,
                    Clarification: null,
                    Handoff: new GlobalCoachHandoffDto("routines", "Ir a mi rutina", "/routines"),
                    UpdatedState: new GlobalCoachStructuredState(
                        ActiveIntent: nameof(GlobalCoachIntent.SessionAdaptation),
                        SelectedRoutineId: snapshot.ActiveRoutine.RoutineId,
                        SelectedRoutineDayId: day.RoutineDayId,
                        PendingClarificationCode: null));
            }

            var options = matchingDays.Select(d => d.Name).Take(6).ToArray();
            return new GlobalCoachCapabilityExecutionResult(
                DeterministicFallbackAnswer: $"Tenés {matchingDays.Count} días compatibles con {muscleLabel} en tu rutina activa. ¿Cuál querés usar o adaptar hoy?",
                SkipLlmComposer: true,
                GroundedFacts: null,
                StructuredContent: null,
                Clarification: new GlobalCoachClarificationDto(
                    "select_routine_day",
                    "¿Qué entrenamiento querés usar o adaptar hoy?",
                    options),
                Handoff: null,
                UpdatedState: new GlobalCoachStructuredState(
                    ActiveIntent: nameof(GlobalCoachIntent.SessionAdaptation),
                    SelectedRoutineId: snapshot.ActiveRoutine.RoutineId,
                    PendingClarificationCode: "select_routine_day"));
        }

        private async Task<GlobalCoachCapabilityExecutionResult> HandleSessionAdaptationAsync(
            Guid conversationId,
            Guid turnId,
            GlobalCoachRoutingDecision routing,
            string userMessage,
            GlobalCoachSnapshot snapshot,
            GlobalCoachStructuredState? currentState,
            CancellationToken cancellationToken)
        {
            if (_proposalService is null)
            {
                var note = snapshot.Availability.HasActiveRoutine
                    ? "Elegí el día de tu rutina activa para adaptar tiempo, equipo o esfuerzo."
                    : "Primero necesitás una rutina activa para adaptar una sesión.";

                return new GlobalCoachCapabilityExecutionResult(
                    DeterministicFallbackAnswer: $"Todavía no puedo aplicar adaptaciones directamente desde esta conversación, pero podés hacerlo desde Entrenar en la opción «Adaptar hoy». {note}",
                    SkipLlmComposer: true,
                    GroundedFacts: null,
                    StructuredContent: null,
                    Clarification: null,
                    Handoff: new GlobalCoachHandoffDto("adaptive_training", "Ir a mis rutinas para adaptar", "/routines", note),
                    UpdatedState: new GlobalCoachStructuredState(ActiveIntent: nameof(GlobalCoachIntent.SessionAdaptation)));
            }

            if (snapshot.ActiveRoutine is null || snapshot.ActiveRoutine.Days.Count == 0)
            {
                return new GlobalCoachCapabilityExecutionResult(
                    DeterministicFallbackAnswer: "No tenés una rutina activa con días configurados para adaptar una sesión. Podés activar o crear una rutina primero.",
                    SkipLlmComposer: true,
                    GroundedFacts: null,
                    StructuredContent: null,
                    Clarification: null,
                    Handoff: new GlobalCoachHandoffDto("routines", "Ver mis rutinas", "/routines"),
                    UpdatedState: new GlobalCoachStructuredState(ActiveIntent: nameof(GlobalCoachIntent.SessionAdaptation)));
            }

            if (snapshot.Availability.HasActiveSession)
            {
                return new GlobalCoachCapabilityExecutionResult(
                    DeterministicFallbackAnswer: "Ya tenés una sesión de entrenamiento en curso, así que no puedo iniciar una nueva sesión adaptada hasta que la termines o la canceles desde Entrenamiento.",
                    SkipLlmComposer: true,
                    GroundedFacts: null,
                    StructuredContent: null,
                    Clarification: null,
                    Handoff: new GlobalCoachHandoffDto("training", "Ir al entrenamiento en curso", "/training"),
                    UpdatedState: new GlobalCoachStructuredState(
                        ActiveIntent: nameof(GlobalCoachIntent.SessionAdaptation),
                        ReferencedSessionId: snapshot.ActiveSession?.SessionId));
            }

            if (GlobalCoachProposalParameterExtractor.IsAdaptationCancellationPhrase(userMessage))
            {
                return new GlobalCoachCapabilityExecutionResult(
                    DeterministicFallbackAnswer: "Perfecto, no adapté ninguna sesión ni realicé cambios. Cuando quieras retomar, avisame.",
                    SkipLlmComposer: true,
                    GroundedFacts: null,
                    StructuredContent: null,
                    Clarification: null,
                    Handoff: null,
                    UpdatedState: new GlobalCoachStructuredState(
                        ActiveIntent: nameof(GlobalCoachIntent.SessionAdaptation),
                        SelectedRoutineId: snapshot.ActiveRoutine.RoutineId,
                        PendingClarificationCode: null,
                        PendingAdaptationReason: null,
                        UserConstraints: null));
            }

            // Minimal conservative safety guard: Adaptive Training cannot evaluate pain, injuries
            // or medical restrictions (clinical adaptation belongs to future V3.1 Discomfort & Restrictions).
            // Preserves safety block across immediate multi-turn follow-ups AND topic switches within the conversation.
            if (GlobalCoachRoutineConstraintGuard.ContainsSafetyOrInjuryConstraint(userMessage) ||
                string.Equals(currentState?.PendingClarificationCode, GlobalCoachRoutineConstraintGuard.SafetyConservativeCode, StringComparison.Ordinal) ||
                currentState?.SafetyAdvisoryActive == true)
            {
                return new GlobalCoachCapabilityExecutionResult(
                    DeterministicFallbackAnswer: "Cuando hay dolor, lesión o una indicación médica no preparo una adaptación automática de la sesión porque el motor de adaptación no puede evaluar seguridad clínica ni sustituir ejercicios por molestias físicas. Consultá con un profesional de la salud antes de entrenar.",
                    SkipLlmComposer: true,
                    GroundedFacts: null,
                    StructuredContent: null,
                    Clarification: null,
                    Handoff: null,
                    UpdatedState: new GlobalCoachStructuredState(
                        ActiveIntent: nameof(GlobalCoachIntent.SessionAdaptation),
                        PendingClarificationCode: GlobalCoachRoutineConstraintGuard.SafetyConservativeCode,
                        SafetyAdvisoryActive: true));
            }

            // Merge newly extracted parameters with prior pending adaptive constraints (for multi-turn refinement)
            var extracted = GlobalCoachProposalParameterExtractor.ExtractAdaptiveParameters(userMessage);
            var isRefining = string.Equals(currentState?.ActiveIntent, nameof(GlobalCoachIntent.SessionAdaptation), StringComparison.Ordinal);
            var prior = isRefining ? currentState?.UserConstraints : null;

            var mergedMinutes = extracted.AvailableMinutes ?? prior?.AvailableMinutes;
            if (mergedMinutes is < 15 or > 240)
            {
                return new GlobalCoachCapabilityExecutionResult(
                    DeterministicFallbackAnswer: "El tiempo disponible para adaptar una sesión debe estar entre 15 y 240 minutos. Indícame cuántos minutos tenés disponibles hoy.",
                    SkipLlmComposer: true,
                    GroundedFacts: null,
                    StructuredContent: null,
                    Clarification: new GlobalCoachClarificationDto("invalid_minutes", "¿Cuántos minutos tenés disponibles (entre 15 y 240)?", ["30 minutos", "40 minutos", "45 minutos", "60 minutos"]),
                    Handoff: null,
                    UpdatedState: new GlobalCoachStructuredState(
                        ActiveIntent: nameof(GlobalCoachIntent.SessionAdaptation),
                        SelectedRoutineId: snapshot.ActiveRoutine.RoutineId,
                        SelectedRoutineDayId: isRefining ? currentState?.SelectedRoutineDayId : null,
                        PendingClarificationCode: "invalid_minutes",
                        PendingAdaptationReason: "time_constrained"));
            }

            var mergedEffort = extracted.EffortPreference
                ?? (string.Equals(prior?.EffortPreference, nameof(SessionEffortPreference.Lighter), StringComparison.OrdinalIgnoreCase)
                    ? SessionEffortPreference.Lighter
                    : SessionEffortPreference.Normal);

            var mergedEquipmentMode = extracted.EquipmentMode ?? prior?.EquipmentMode ?? "Habitual";
            var mergedEquipmentNames = extracted.EquipmentMode == "Custom"
                ? extracted.EquipmentKeywords
                : mergedEquipmentMode == "Custom"
                    ? prior?.EquipmentNames
                    : null;

            IReadOnlyList<string>? mergedExcludedNames = null;
            if (prior?.ExcludedExerciseNames is { Count: > 0 } && extracted.ExcludedExerciseKeywords is { Count: > 0 })
            {
                mergedExcludedNames = prior.ExcludedExerciseNames
                    .Concat(extracted.ExcludedExerciseKeywords)
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .ToArray();
            }
            else if (extracted.ExcludedExerciseKeywords is { Count: > 0 })
            {
                mergedExcludedNames = extracted.ExcludedExerciseKeywords;
            }
            else if (prior?.ExcludedExerciseNames is { Count: > 0 })
            {
                mergedExcludedNames = prior.ExcludedExerciseNames;
            }

            var mergedConstraints = new GlobalCoachStructuredConstraints(
                AvailableMinutes: mergedMinutes,
                EffortPreference: mergedEffort.ToString(),
                LimitedEquipmentMentioned: mergedEquipmentMode != "Habitual",
                EquipmentMode: mergedEquipmentMode,
                EquipmentNames: mergedEquipmentNames,
                ExcludedExerciseNames: mergedExcludedNames);

            var isTimeConstrainedWithoutMinutes = mergedMinutes is null &&
                (GlobalCoachProposalParameterExtractor.IsTimeConstrainedWithoutMinutes(userMessage) ||
                 string.Equals(currentState?.PendingAdaptationReason, "time_constrained", StringComparison.Ordinal));

            if (isTimeConstrainedWithoutMinutes)
            {
                var question = "¿Con cuántos minutos contás hoy para entrenar?";
                return new GlobalCoachCapabilityExecutionResult(
                    DeterministicFallbackAnswer: question,
                    SkipLlmComposer: true,
                    GroundedFacts: null,
                    StructuredContent: null,
                    Clarification: new GlobalCoachClarificationDto(
                        "select_adaptation_minutes",
                        question,
                        ["30 minutos", "45 minutos", "60 minutos"]),
                    Handoff: null,
                    UpdatedState: new GlobalCoachStructuredState(
                        ActiveIntent: nameof(GlobalCoachIntent.SessionAdaptation),
                        SelectedRoutineId: snapshot.ActiveRoutine.RoutineId,
                        SelectedRoutineDayId: isRefining ? currentState?.SelectedRoutineDayId : null,
                        PendingClarificationCode: "select_adaptation_minutes",
                        PendingAdaptationReason: "time_constrained",
                        UserConstraints: mergedConstraints));
            }

            // Resolve target routine day (never guess from UTC!)
            GlobalCoachRoutineDayRef? resolvedDay = null;
            if (snapshot.ActiveRoutine.Days.Count == 1)
            {
                resolvedDay = snapshot.ActiveRoutine.Days[0];
            }
            else
            {
                var dayMention = routing.RoutineDayMention;
                var normalizedMsg = GlobalCoachEntityResolver.NormalizeText(userMessage);
                var directMatch = snapshot.ActiveRoutine.Days
                    .Where(d =>
                        normalizedMsg.Contains(GlobalCoachEntityResolver.NormalizeText(d.Name), StringComparison.Ordinal) ||
                        (d.DayOfWeek.HasValue && normalizedMsg.Contains(GlobalCoachEntityResolver.NormalizeText(d.DayOfWeek.Value.ToString()), StringComparison.Ordinal)))
                    .ToArray();
                if (directMatch.Length == 1)
                    resolvedDay = directMatch[0];

                if (resolvedDay is null)
                {
                    var dayResolution = _entityResolver.ResolveRoutineDay(
                        dayMention,
                        snapshot,
                        isRefining ? currentState : null);

                    if (dayResolution.Status == EntityResolutionStatus.Resolved)
                    {
                        resolvedDay = dayResolution.Day;
                    }
                    else
                    {
                        var options = dayResolution.AmbiguousOptions.Count > 0
                            ? dayResolution.AmbiguousOptions
                            : snapshot.ActiveRoutine.Days.Take(4).Select(d => d.Name).ToArray();
                        var question = $"¿Qué día de tu rutina «{snapshot.ActiveRoutine.Name}» querés adaptar: {string.Join(", ", options)}?";

                        return new GlobalCoachCapabilityExecutionResult(
                            DeterministicFallbackAnswer: question,
                            SkipLlmComposer: true,
                            GroundedFacts: null,
                            StructuredContent: null,
                            Clarification: new GlobalCoachClarificationDto("select_routine_day", question, options),
                            Handoff: null,
                            UpdatedState: new GlobalCoachStructuredState(
                                ActiveIntent: nameof(GlobalCoachIntent.SessionAdaptation),
                                SelectedRoutineId: snapshot.ActiveRoutine.RoutineId,
                                PendingClarificationCode: "select_routine_day",
                                UserConstraints: mergedConstraints));
                    }
                }
            }

            var equipmentIds = await ResolveEquipmentIdsAsync(mergedEquipmentMode, mergedEquipmentNames, cancellationToken);
            var exclusionResolution = await ResolveExcludedExercisesForDayAsync(
                resolvedDay!,
                mergedExcludedNames,
                cancellationToken);

            if (exclusionResolution.Clarification is not null)
            {
                return new GlobalCoachCapabilityExecutionResult(
                    DeterministicFallbackAnswer: exclusionResolution.Clarification.Question,
                    SkipLlmComposer: true,
                    GroundedFacts: null,
                    StructuredContent: null,
                    Clarification: exclusionResolution.Clarification,
                    Handoff: null,
                    UpdatedState: new GlobalCoachStructuredState(
                        ActiveIntent: nameof(GlobalCoachIntent.SessionAdaptation),
                        SelectedRoutineId: snapshot.ActiveRoutine.RoutineId,
                        SelectedRoutineDayId: resolvedDay!.RoutineDayId,
                        PendingClarificationCode: exclusionResolution.Clarification.Code,
                        UserConstraints: mergedConstraints));
            }

            var excludedIds = exclusionResolution.ExcludedIds;

            Entrenate.Application.Coach.AdaptiveTraining.DTOs.SessionAdaptationProposalDto proposal;
            try
            {
                proposal = await _sender.Send(
                    new GenerateSessionAdaptationProposalQuery(
                        RoutineDayId: resolvedDay!.RoutineDayId,
                        AvailableMinutes: mergedMinutes,
                        AvailableEquipmentIds: equipmentIds,
                        ExcludedExerciseIds: excludedIds,
                        EffortPreference: mergedEffort),
                    cancellationToken);
            }
            catch (ArgumentException ex) when (IsEmptyAdaptedSessionException(ex))
            {
                // Scoped protection for reachable profile-vs-routine equipment incompatibility
                // where Stage 1 substitution removes all exercises before Stage 2 time adaptation.
                GlobalCoachDiagnostics.RecordGroundingValidation(
                    nameof(GlobalCoachIntent.SessionAdaptation),
                    outcome: "equipment_incompatibility_guard",
                    fallbackUsed: true,
                    incompatibilityReason: "empty_adapted_session",
                    missingRequiredWarning: false,
                    compositionElapsedMs: 0,
                    modelCalls: 0);

                return new GlobalCoachCapabilityExecutionResult(
                    DeterministicFallbackAnswer: $"Con tu equipamiento actual y las restricciones indicadas no quedó ningún ejercicio adaptable en «{resolvedDay!.Name}», por lo que no se pudo adaptar la sesión ni generar una propuesta confirmable. Revisá tu equipamiento en el perfil o ajustá las restricciones para intentarlo de nuevo.",
                    SkipLlmComposer: true,
                    GroundedFacts: null,
                    StructuredContent: null,
                    Clarification: null,
                    Handoff: new GlobalCoachHandoffDto("profile", "Revisar mi perfil y equipamiento", "/profile"),
                    UpdatedState: new GlobalCoachStructuredState(
                        ActiveIntent: nameof(GlobalCoachIntent.SessionAdaptation),
                        SelectedRoutineId: snapshot.ActiveRoutine.RoutineId,
                        SelectedRoutineDayId: resolvedDay.RoutineDayId,
                        PendingClarificationCode: null,
                        UserConstraints: mergedConstraints));
            }

            var requestSnapshot = new AdaptiveProposalRequestSnapshotV1(
                RoutineDayId: resolvedDay.RoutineDayId,
                RoutineDayName: resolvedDay.Name,
                AvailableMinutes: mergedMinutes,
                AvailableEquipmentIds: equipmentIds?.ToArray(),
                ExcludedExerciseIds: excludedIds?.ToArray(),
                EffortPreference: mergedEffort);

            var prepared = _proposalService.PrepareAdaptationProposal(
                conversationId,
                proposal,
                requestSnapshot);
            var summary = prepared.Summary;

            var origMin = (int)Math.Round(proposal.OriginalDurationSeconds / 60.0);
            var adaptMin = (int)Math.Round(proposal.AdaptedDurationSeconds / 60.0);
            var effortNote = mergedEffort == SessionEffortPreference.Lighter ? " con esfuerzo más liviano" : string.Empty;

            var diagnosticMessages = proposal.Diagnostics
                .Select(d => d.Message)
                .Where(m => !string.IsNullOrWhiteSpace(m))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .Take(2)
                .ToArray();

            string answer;
            if (!summary.IsFeasible)
            {
                var diagDetail = diagnosticMessages.Length > 0
                    ? $" Aviso: {string.Join(" ", diagnosticMessages)}"
                    : string.Empty;
                answer = $"Evalué «{resolvedDay.Name}», pero con estas restricciones la adaptación no resultó viable y no puede confirmarse.{diagDetail} Probá ajustar el tiempo o el equipamiento.";
            }
            else
            {
                var core = proposal.Changes.Count == 0
                    ? $"Evalué «{resolvedDay.Name}»{effortNote} y no hizo falta modificar ejercicios ni series: el entrenamiento queda sin cambios (~{adaptMin} min estimados)."
                    : $"Preparé una adaptación para «{resolvedDay.Name}»{effortNote} (de ~{origMin} a ~{adaptMin} min estimados, con {proposal.Changes.Count} {(proposal.Changes.Count == 1 ? "ajuste" : "ajustes")}).";

                var durationGapNote = mergedMinutes.HasValue && adaptMin > mergedMinutes.Value
                    ? $" Aviso: la duración estimada (~{adaptMin} min) supera los {mergedMinutes.Value} min solicitados."
                    : string.Empty;

                var diagNote = diagnosticMessages.Length > 0
                    ? $" Avisos importantes: {string.Join(" ", diagnosticMessages)}"
                    : string.Empty;

                answer = $"{core}{durationGapNote}{diagNote} Tu rutina original no se modifica y todavía no inicié la sesión; revisala para confirmarla o cancelarla.";
            }

            var structured = new GlobalCoachStructuredContentDto(
                SchemaVersion: 1,
                Kind: "session_adaptation_proposal",
                Title: summary.Title,
                Subtitle: summary.Subtitle,
                Metrics: summary.Metrics,
                Highlights: summary.Highlights);

            var adaptWarnings = summary.Warnings
                .Select((w, i) => new GlobalCoachRequiredWarning(
                    $"adaptation_warning_{i + 1}",
                    summary.IsFeasible ? GlobalCoachWarningCategory.UnmetConstraint : GlobalCoachWarningCategory.Feasibility,
                    w,
                    RequiredInAnswer: true))
                .ToArray();

            return new GlobalCoachCapabilityExecutionResult(
                DeterministicFallbackAnswer: answer,
                SkipLlmComposer: true,
                GroundedFacts: null,
                StructuredContent: structured,
                Clarification: null,
                Handoff: null,
                UpdatedState: new GlobalCoachStructuredState(
                    ActiveIntent: nameof(GlobalCoachIntent.SessionAdaptation),
                    SelectedRoutineId: snapshot.ActiveRoutine.RoutineId,
                    SelectedRoutineDayId: resolvedDay.RoutineDayId,
                    PendingClarificationCode: null,
                    UserConstraints: mergedConstraints,
                    ActiveProposalId: summary.ProposalId,
                    ActiveProposalType: summary.Type),
                Proposal: summary,
                PendingProposalCommit: prepared.CommitPayload,
                GroundingContract: new GlobalCoachGroundingContract(
                    Capability: nameof(GlobalCoachIntent.SessionAdaptation),
                    ResponseMode: GlobalCoachResponseMode.DeterministicOnly,
                    PrimaryEntityName: resolvedDay.Name,
                    DataAvailability: GlobalCoachDataAvailability.Available,
                    Facts: [],
                    AllowedClaims: [],
                    ForbiddenClaims: ["confirmed_execution"],
                    Warnings: adaptWarnings,
                    ProposalStatus: summary.Status));
        }

        private async Task<IReadOnlyCollection<Guid>?> ResolveEquipmentIdsAsync(
            string equipmentMode,
            IReadOnlyList<string>? equipmentNames,
            CancellationToken cancellationToken)
        {
            if (string.Equals(equipmentMode, "None", StringComparison.OrdinalIgnoreCase))
                return Array.Empty<Guid>();

            if (!string.Equals(equipmentMode, "Custom", StringComparison.OrdinalIgnoreCase) ||
                equipmentNames is null || equipmentNames.Count == 0 || _equipmentRepository is null)
                return null;

            var catalog = await _equipmentRepository.GetActiveAsync(cancellationToken);
            var matched = new HashSet<Guid>();
            foreach (var keyword in equipmentNames)
            {
                var norm = GlobalCoachEntityResolver.NormalizeText(keyword);
                foreach (var eq in catalog)
                {
                    var eqName = GlobalCoachEntityResolver.NormalizeText(eq.Nombre);
                    if (eqName.Contains(norm, StringComparison.Ordinal) || norm.Contains(eqName, StringComparison.Ordinal))
                        matched.Add(eq.Id);
                }
            }

            return matched.ToArray();
        }

        private sealed record ExcludedExerciseResolutionResult(
            IReadOnlyCollection<Guid>? ExcludedIds,
            GlobalCoachClarificationDto? Clarification);

        private async Task<ExcludedExerciseResolutionResult> ResolveExcludedExercisesForDayAsync(
            GlobalCoachRoutineDayRef resolvedDay,
            IReadOnlyList<string>? excludedNames,
            CancellationToken cancellationToken)
        {
            if (excludedNames is null || excludedNames.Count == 0 || _exerciseRepository is null)
                return new ExcludedExerciseResolutionResult(null, null);

            var dayDetail = await _contextBuilder.GetRoutineDayDetailAsync(resolvedDay.RoutineDayId, cancellationToken);
            var dayExercises = dayDetail?.Exercises;
            var catalog = await _exerciseRepository.GetActiveAsync(cancellationToken);

            var matched = new HashSet<Guid>();
            foreach (var keyword in excludedNames)
            {
                var norm = GlobalCoachEntityResolver.NormalizeText(keyword);
                if (string.IsNullOrWhiteSpace(norm))
                    continue;

                if (dayExercises is { Count: > 0 })
                {
                    var dayMatches = dayExercises
                        .Where(ex =>
                        {
                            var exName = GlobalCoachEntityResolver.NormalizeText(ex.ExerciseName);
                            return exName.Contains(norm, StringComparison.Ordinal) || norm.Contains(exName, StringComparison.Ordinal);
                        })
                        .ToArray();

                    if (dayMatches.Length == 1)
                    {
                        matched.Add(dayMatches[0].ExerciseId);
                        continue;
                    }

                    if (dayMatches.Length > 1)
                    {
                        var options = dayMatches.Select(e => e.ExerciseName).Take(4).ToArray();
                        var question = $"Encontré más de un ejercicio que coincide con «{keyword}» en «{resolvedDay.Name}» ({string.Join(", ", options)}). ¿Cuál querés excluir antes de preparar la adaptación?";
                        return new ExcludedExerciseResolutionResult(
                            null,
                            new GlobalCoachClarificationDto("clarify_excluded_exercise", question, options));
                    }

                    // 0 matches in the resolved day -> do NOT silently ignore the exclusion!
                    var dayOptions = dayExercises.Select(e => e.ExerciseName).Take(4).ToArray();
                    var missingMsg = $"No encontré «{keyword}» entre los ejercicios de «{resolvedDay.Name}», así que no generé la adaptación para no omitir tu restricción. ¿Qué ejercicio de este día querés excluir?";
                    return new ExcludedExerciseResolutionResult(
                        null,
                        new GlobalCoachClarificationDto("clarify_excluded_exercise", missingMsg, dayOptions));
                }

                // Fallback when dayDetail is unavailable in unit-test fakes: match against active catalog
                var catalogMatches = catalog
                    .Where(ex =>
                    {
                        var exName = GlobalCoachEntityResolver.NormalizeText(ex.Nombre);
                        return exName.Contains(norm, StringComparison.Ordinal) || norm.Contains(exName, StringComparison.Ordinal);
                    })
                    .ToArray();

                if (catalogMatches.Length == 1)
                {
                    matched.Add(catalogMatches[0].Id);
                }
                else if (catalogMatches.Length > 1)
                {
                    var options = catalogMatches.Select(e => e.Nombre).Take(4).ToArray();
                    var question = $"«{keyword}» coincide con varios ejercicios ({string.Join(", ", options)}). ¿Cuál querés excluir antes de preparar la adaptación?";
                    return new ExcludedExerciseResolutionResult(
                        null,
                        new GlobalCoachClarificationDto("clarify_excluded_exercise", question, options));
                }
                else
                {
                    var question = $"No pude identificar «{keyword}» en el catálogo de ejercicios, así que no generé la adaptación para no omitir tu restricción. Indicame el nombre exacto del ejercicio que querés excluir.";
                    return new ExcludedExerciseResolutionResult(
                        null,
                        new GlobalCoachClarificationDto("clarify_excluded_exercise", question, []));
                }
            }

            return new ExcludedExerciseResolutionResult(matched.Count == 0 ? null : matched.ToArray(), null);
        }

        private static GlobalCoachCapabilityExecutionResult HandleClarificationNeeded(
            GlobalCoachRoutingDecision routing,
            GlobalCoachStructuredState? currentState)
        {
            if (string.Equals(routing.ClarificationReason, "verbal_confirmation_blocked", StringComparison.Ordinal))
            {
                const string msg = "La propuesta está lista para revisar, pero no puedo confirmarla ni ejecutar cambios deportivos desde un mensaje de texto. Usá la acción explícita de confirmación sobre la propuesta (o cancelala si no querés aplicarla).";
                return new GlobalCoachCapabilityExecutionResult(
                    DeterministicFallbackAnswer: msg,
                    SkipLlmComposer: true,
                    GroundedFacts: null,
                    StructuredContent: null,
                    Clarification: new GlobalCoachClarificationDto("explicit_confirmation_required", msg, []),
                    Handoff: null,
                    UpdatedState: currentState ?? new GlobalCoachStructuredState(ActiveIntent: nameof(GlobalCoachIntent.ClarificationNeeded)));
            }

            var question = string.IsNullOrWhiteSpace(routing.ClarificationReason)
                ? "¿Podés contarme un poco más qué querés revisar? Puedo ayudarte con tu rutina, tu progreso en un ejercicio o tu último entrenamiento."
                : $"{routing.ClarificationReason} ¿Querés revisar tu rutina, un ejercicio en particular o tu último entrenamiento?";

            return new GlobalCoachCapabilityExecutionResult(
                DeterministicFallbackAnswer: question,
                SkipLlmComposer: true,
                GroundedFacts: null,
                StructuredContent: null,
                Clarification: new GlobalCoachClarificationDto("clarify_intent", question, []),
                Handoff: null,
                UpdatedState: currentState is null
                    ? new GlobalCoachStructuredState(ActiveIntent: nameof(GlobalCoachIntent.ClarificationNeeded))
                    : currentState with { ActiveIntent = nameof(GlobalCoachIntent.ClarificationNeeded) });
        }

        private static GlobalCoachCapabilityExecutionResult HandleOutOfScope(string userMessage)
        {
            var hasSafety = GlobalCoachRoutineConstraintGuard.ContainsSafetyOrInjuryConstraint(userMessage);
            var pendingSafety = hasSafety
                ? GlobalCoachRoutineConstraintGuard.SafetyConservativeCode
                : null;

            return new GlobalCoachCapabilityExecutionResult(
                DeterministicFallbackAnswer: "Eso queda fuera de lo que puedo cubrir acá. Puedo ayudarte con entrenamiento de fuerza e hipertrofia, tu rutina, tu progreso o tus sesiones. Si hay dolor, lesión o un tema médico, consultá con un profesional de salud.",
                SkipLlmComposer: true,
                GroundedFacts: null,
                StructuredContent: null,
                Clarification: null,
                Handoff: null,
                UpdatedState: new GlobalCoachStructuredState(
                    ActiveIntent: nameof(GlobalCoachIntent.OutOfScope),
                    PendingClarificationCode: pendingSafety,
                    SafetyAdvisoryActive: hasSafety ? true : null));
        }

        private static GlobalCoachCapabilityExecutionResult HandleGeneralGuidance(
            GlobalCoachModelContext modelContext,
            string userMessage,
            GlobalCoachStructuredState? currentState,
            NivelExperiencia? experienceLevel)
        {
            var hasSafety = GlobalCoachRoutineConstraintGuard.ContainsSafetyOrInjuryConstraint(userMessage);
            var pendingSafety = hasSafety
                ? GlobalCoachRoutineConstraintGuard.SafetyConservativeCode
                : null;

            return new GlobalCoachCapabilityExecutionResult(
                DeterministicFallbackAnswer: "Puedo ayudarte con conceptos de entrenamiento de fuerza e hipertrofia, o revisar tu rutina, historial y progreso.",
                SkipLlmComposer: false,
                GroundedFacts: new
                {
                    mode = "general_guidance",
                    note = "Orientación general de entrenamiento; distinguir claramente de conclusiones basadas en registros.",
                    userContext = modelContext
                },
                StructuredContent: null,
                Clarification: null,
                Handoff: null,
                UpdatedState: new GlobalCoachStructuredState(
                    ActiveIntent: nameof(GlobalCoachIntent.GeneralGuidance),
                    SelectedExerciseId: currentState?.SelectedExerciseId,
                    SelectedRoutineId: currentState?.SelectedRoutineId,
                    SelectedRoutineDayId: currentState?.SelectedRoutineDayId,
                    PendingClarificationCode: pendingSafety,
                    SafetyAdvisoryActive: hasSafety ? true : null),
                GroundingContract: new GlobalCoachGroundingContract(
                    Capability: nameof(GlobalCoachIntent.GeneralGuidance),
                    ResponseMode: GlobalCoachResponseMode.EducationalGeneralGuidance,
                    PrimaryEntityName: null,
                    DataAvailability: GlobalCoachDataAvailability.NotApplicable,
                    Facts: [],
                    AllowedClaims: ["general_strength_education"],
                    ForbiddenClaims: ["fabricated_user_record", "confirmed_execution", "clinical_diagnosis"],
                    Warnings: [],
                    UserExperienceLevel: experienceLevel));
        }

        private async Task<GlobalCoachGroundingContract> BuildProgressGroundingContractAsync(
            string exerciseName,
            Entrenate.Application.Coach.Progress.DTOs.CoachProgressDto progress,
            GlobalCoachExerciseExposuresContext? exposures,
            GlobalCoachProgressGroundingBundle grounding,
            NivelExperiencia? experienceLevel,
            CancellationToken cancellationToken)
        {
            var authorizedLoads = new HashSet<decimal>();
            var authorizedReps = new HashSet<int>();
            var authorizedRirs = new HashSet<int>();

            if (progress.Analysis.LatestExposure?.ReferenceLoad is decimal latestLoad && latestLoad > 0)
                authorizedLoads.Add(latestLoad);

            var authorizedDates = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            decimal? latestExposureLoadKg = progress.Analysis.LatestExposure?.ReferenceLoad;
            var latestExposureReps = new HashSet<int>();
            var latestExposureRirs = new HashSet<int>();

            if (progress.Analysis.LatestExposure is not null)
            {
                authorizedDates.Add(progress.Analysis.LatestExposure.StartedAt.ToString("dd/MM/yyyy"));
                authorizedDates.Add(progress.Analysis.LatestExposure.StartedAt.ToString("yyyy-MM-dd"));
            }

            if (exposures is not null)
            {
                var latestExp = exposures.RecentExposures
                    .OrderByDescending(e => e.StartedAt)
                    .FirstOrDefault();

                foreach (var exp in exposures.RecentExposures)
                {
                    authorizedDates.Add(exp.StartedAt.ToString("dd/MM/yyyy"));
                    authorizedDates.Add(exp.StartedAt.ToString("yyyy-MM-dd"));

                    if (exp.Prescription.MinReps > 0) authorizedReps.Add(exp.Prescription.MinReps);
                    if (exp.Prescription.MaxReps > 0) authorizedReps.Add(exp.Prescription.MaxReps);
                    for (var r = exp.Prescription.MinReps; r <= exp.Prescription.MaxReps && r <= exp.Prescription.MinReps + 30; r++)
                    {
                        if (r > 0) authorizedReps.Add(r);
                    }

                    foreach (var s in exp.CompletedSets)
                    {
                        if (s.Weight > 0) authorizedLoads.Add(s.Weight);
                        if (s.Repetitions > 0) authorizedReps.Add(s.Repetitions);
                        if (s.Rir.HasValue) authorizedRirs.Add(s.Rir.Value);

                        if (latestExp is not null && exp.ExerciseSessionId == latestExp.ExerciseSessionId)
                        {
                            if (s.Weight > 0 && !latestExposureLoadKg.HasValue) latestExposureLoadKg = s.Weight;
                            if (s.Repetitions > 0) latestExposureReps.Add(s.Repetitions);
                            if (s.Rir.HasValue) latestExposureRirs.Add(s.Rir.Value);
                        }
                    }
                }
            }

            // Only include target RIRs in authorizedRirs when individual RIR values actually exist;
            // when RIR is null/missing, keep authorizedRirs empty so invented RIR claims are rejected.
            if (grounding.Expectations.HasIndividualRirValues &&
                grounding.Rir.TargetMinRir.HasValue && grounding.Rir.TargetMaxRir.HasValue)
            {
                for (var r = grounding.Rir.TargetMinRir.Value; r <= grounding.Rir.TargetMaxRir.Value; r++)
                    authorizedRirs.Add(r);
            }

            IReadOnlyList<string> otherEntities = [];
            if (_exerciseRepository is not null)
            {
                var catalog = await _exerciseRepository.GetActiveAsync(cancellationToken);
                otherEntities = catalog
                    .Select(e => e.Nombre)
                    .Where(n => !string.IsNullOrWhiteSpace(n) && !n.Equals(exerciseName, StringComparison.OrdinalIgnoreCase))
                    .Take(50)
                    .ToArray();
            }

            var availability = progress.Analysis.ValidExposureCount == 0
                ? GlobalCoachDataAvailability.Unavailable
                : progress.Analysis.ComparableExposureCount < 2
                    ? GlobalCoachDataAvailability.Insufficient
                    : GlobalCoachDataAvailability.Available;

            var progressWarnings = new List<GlobalCoachRequiredWarning>();
            if (grounding.Rir.DataAvailability == GlobalCoachRirDataAvailability.None &&
                progress.Analysis.ValidExposureCount > 0)
            {
                progressWarnings.Add(new GlobalCoachRequiredWarning(
                    "missing_rir",
                    GlobalCoachWarningCategory.InsufficientData,
                    "En esa sesión no registraste RIR, así que el esfuerzo no es evaluable.",
                    RequiredInAnswer: true));
            }

            return new GlobalCoachGroundingContract(
                Capability: nameof(GlobalCoachIntent.ProgressQuery),
                ResponseMode: GlobalCoachResponseMode.GroundedComposition,
                PrimaryEntityName: exerciseName,
                DataAvailability: availability,
                Facts: [],
                AllowedClaims: grounding.Expectations.CanClaimImprovementTrend ? ["comparable_trend"] : ["single_or_insufficient_evidence"],
                ForbiddenClaims: ["confirmed_execution", "clinical_diagnosis"],
                Warnings: progressWarnings,
                AuthorizedLoadsKg: authorizedLoads.ToArray(),
                AuthorizedReps: authorizedReps.ToArray(),
                AuthorizedRirValues: authorizedRirs.ToArray(),
                KnownOtherEntityNames: otherEntities,
                LatestExposureLoadKg: latestExposureLoadKg,
                LatestExposureReps: latestExposureReps.Count > 0 ? latestExposureReps.ToArray() : null,
                LatestExposureRirValues: latestExposureRirs.Count > 0 ? latestExposureRirs.ToArray() : null,
                AuthorizedDates: authorizedDates.ToArray(),
                UserExperienceLevel: experienceLevel);
        }

        private static bool IsEmptyAdaptedSessionException(ArgumentException ex)
            => ex.Message.Contains("debe contener ejercicios", StringComparison.OrdinalIgnoreCase) ||
               ex.Message.Contains("must contain at least one exercise", StringComparison.OrdinalIgnoreCase);

        private static string FormatGoal(ObjetivoEntrenamiento goal) => goal switch
        {
            ObjetivoEntrenamiento.GanarMasaMuscular => "ganar masa muscular",
            ObjetivoEntrenamiento.GanarFuerza => "ganar fuerza",
            ObjetivoEntrenamiento.GanarmasaMuscularYFuerza => "ganar masa muscular y fuerza",
            ObjetivoEntrenamiento.AcondicionamientoGeneral => "acondicionamiento general",
            _ => "entrenamiento general"
        };

        private static string FormatEnvironment(EntornoEntrenamiento env) => env switch
        {
            EntornoEntrenamiento.Casa => "en casa",
            EntornoEntrenamiento.GimnasioPequeno => "en gimnasio pequeño",
            EntornoEntrenamiento.Calistenia => "calistenia",
            EntornoEntrenamiento.GimnasioComercial => "en gimnasio comercial",
            _ => "entorno configurado"
        };
    }
}
