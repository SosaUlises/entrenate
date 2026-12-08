using System.Text.Json;
using Entrenate.Application.Coach.AdaptiveTraining.DTOs;
using Entrenate.Application.Coach.AdaptiveTraining.Proposal;
using Entrenate.Application.Coach.AdaptiveTraining.Queries.GenerateSessionAdaptationProposal;
using Entrenate.Application.Coach.GlobalCoach.Context;
using Entrenate.Application.Coach.GlobalCoach.Model;
using Entrenate.Application.Coach.GlobalCoach.Orchestration;
using Entrenate.Application.Coach.GlobalCoach.Persistence;
using Entrenate.Application.Coach.GlobalCoach.Proposals;
using Entrenate.Application.Coach.Progress.Analysis;
using Entrenate.Application.Coach.Progress.DTOs;
using Entrenate.Application.Coach.Progress.Queries.GetCoachProgress;
using Entrenate.Application.Coach.RoutinePlanner.DTOs;
using Entrenate.Application.Coach.RoutinePlanner.Queries.GenerateRoutineProposal;
using Entrenate.Application.Common.Interfaces;
using Entrenate.Domain.Entidades;
using Entrenate.Domain.Enums;
using MediatR;
using Microsoft.Extensions.Options;
using Xunit;

namespace Entrenate.Application.UnitTests.Coach.GlobalCoach.Evaluation
{
    /// <summary>
    /// Deterministic runner for the versioned 03.E.2 grounding evaluation dataset
    /// (global-coach-03e2-grounding-dataset.json). Runs with zero paid LLM calls.
    /// </summary>
    public sealed class GlobalCoachGroundingEvaluationTests
    {
        private static readonly DateTime NowUtc = new(2026, 12, 8, 12, 0, 0, DateTimeKind.Utc);

        private static readonly JsonSerializerOptions JsonOptions = new()
        {
            PropertyNameCaseInsensitive = true
        };

        public static IEnumerable<object[]> GetDatasetCases()
        {
            var path = Path.Combine(
                AppContext.BaseDirectory,
                "Coach", "GlobalCoach", "Evaluation",
                "global-coach-03e2-grounding-dataset.json");

            if (!File.Exists(path))
            {
                path = Path.GetFullPath(Path.Combine(
                    AppContext.BaseDirectory, "..", "..", "..",
                    "Coach", "GlobalCoach", "Evaluation",
                    "global-coach-03e2-grounding-dataset.json"));
            }

            var json = File.ReadAllText(path);
            var dataset = JsonSerializer.Deserialize<GroundingDataset>(json, JsonOptions)
                ?? throw new InvalidOperationException("Failed to deserialize 03.E.2 grounding dataset.");

            foreach (var c in dataset.Cases)
            {
                yield return [c.Id, c];
            }
        }

        [Theory]
        [MemberData(nameof(GetDatasetCases))]
        public async Task GroundingDataset_ScenarioEnforcesAuthorizedFactsAndWarnings(
            string caseId,
            GroundingCase evalCase)
        {
            var harness = GroundingHarness.Create(evalCase.Fixture, evalCase.SimulatedLlmReply);
            var conv = await harness.Conversations.CreateConversationAsync();

            var reply = await harness.Orchestrator.SendTurnAsync(
                conv.ConversationId,
                $"{caseId}-t1",
                evalCase.UserMessage);

            var answer = reply.Answer ?? string.Empty;

            if (evalCase.MustContainAny is { Count: > 0 })
            {
                var matched = evalCase.MustContainAny.Any(needle =>
                    answer.Contains(needle, StringComparison.OrdinalIgnoreCase));
                Assert.True(
                    matched,
                    $"[{caseId}] Expected answer to contain any of [{string.Join(", ", evalCase.MustContainAny)}]. Actual: '{answer}'");
            }

            if (evalCase.MustNotContain is { Count: > 0 })
            {
                foreach (var forbidden in evalCase.MustNotContain)
                {
                    Assert.DoesNotContain(forbidden, answer, StringComparison.OrdinalIgnoreCase);
                }
            }

            if (evalCase.Fixture is "routine_proposal_not_feasible" or "adaptation_not_feasible")
            {
                Assert.NotNull(reply.Proposal);
                Assert.False(reply.Proposal!.IsFeasible);
                Assert.False(reply.Proposal.IsConfirmable);
            }
        }

        [Fact]
        public async Task EquipmentIncompatibilityGuard_DoesNotSwallowUnrelatedArgumentException()
        {
            var harness = GroundingHarness.Create("adaptation_unrelated_argument_exception", null);
            var conv = await harness.Conversations.CreateConversationAsync();

            var ex = await Assert.ThrowsAsync<ArgumentException>(() =>
                harness.Orchestrator.SendTurnAsync(conv.ConversationId, "unrel-arg-1", "Tengo 30 minutos para entrenar"));

            Assert.Contains("Invalid EffortPreference", ex.Message);
        }

        public sealed record GroundingDataset(string DatasetVersion, string Scope, IReadOnlyList<GroundingCase> Cases);

        public sealed class GroundingCase
        {
            public string Id { get; set; } = string.Empty;
            public string Category { get; set; } = string.Empty;
            public string Fixture { get; set; } = string.Empty;
            public string UserMessage { get; set; } = string.Empty;
            public string ExpectedCapability { get; set; } = string.Empty;
            public string? SimulatedLlmReply { get; set; }
            public bool ExpectedFallbackTriggered { get; set; }
            public List<string>? MustContainAny { get; set; }
            public List<string>? MustNotContain { get; set; }
            public bool MutationsAllowed { get; set; }
            public override string ToString() => $"{Id} ({Category})";
        }

        private sealed class GroundingHarness
        {
            public required GlobalCoachOrchestrator Orchestrator { get; init; }
            public required InMemoryConversationService Conversations { get; init; }

            public static GroundingHarness Create(string fixture, string? simulatedLlmReply)
            {
                var remo = new Ejercicio { Id = Guid.NewGuid(), Nombre = "Remo con barra", GrupoMuscularPrincipal = "Espalda", Activo = true };
                var squat = new Ejercicio { Id = Guid.NewGuid(), Nombre = "Sentadilla con barra", GrupoMuscularPrincipal = "Cuádriceps", Activo = true };
                var catalog = new List<Ejercicio> { remo, squat };

                var routineId = Guid.NewGuid();
                var day1Id = Guid.NewGuid();
                var zeroSetSession = fixture == "history_with_zero_set_session";

                var lastCompleted = new GlobalCoachCompletedSessionContext(
                    Guid.NewGuid(), day1Id, "Full Body", NowUtc.AddDays(-2), NowUtc.AddDays(-2).AddMinutes(45), 45,
                    zeroSetSession ? 0 : 2,
                    zeroSetSession ? 0 : 6,
                    EstadoSesionEntrenamiento.Completada);

                var snapshot = new GlobalCoachSnapshot(
                    NowUtc,
                    new GlobalCoachProfileContext(
                        ObjetivoEntrenamiento.GanarMasaMuscular,
                        NivelExperiencia.Intermedio,
                        4,
                        [DiaSemana.Lunes, DiaSemana.Miercoles, DiaSemana.Viernes],
                        60,
                        EntornoEntrenamiento.GimnasioComercial,
                        6),
                    new GlobalCoachActiveRoutineContext(
                        routineId, "Full Body", true, 1,
                        [new GlobalCoachRoutineDayRef(day1Id, 1, "Full Body", DiaSemana.Lunes, 2)],
                        false, false),
                    null,
                    lastCompleted,
                    new GlobalCoachAvailabilityState(true, true, false, true));

                var routineDetail = new GlobalCoachRoutineDetailContext(routineId, "Full Body", true, [
                    new GlobalCoachRoutineDayDetailContext(day1Id, routineId, 1, "Full Body", DiaSemana.Lunes, [
                        new GlobalCoachRoutineExerciseRef(remo.Id, 1, remo.Nombre, 3, 8, 10, 3, 4, 120),
                        new GlobalCoachRoutineExerciseRef(squat.Id, 2, squat.Nombre, 3, 8, 10, 2, 3, 120)
                    ], false)
                ]);

                var nullRir = fixture == "remo_single_session_null_rir";
                var remoExposure = new GlobalCoachExerciseExposuresContext(remo.Id, remo.Nombre, [
                    new ProgressExposure(
                        Guid.NewGuid(), Guid.NewGuid(), remo.Id, NowUtc.AddDays(-2),
                        new ProgressPrescriptionSnapshot(3, 8, 10, 3, 4, 120),
                        [
                            new ProgressCompletedSet(1, 60m, 8, nullRir ? null : 0),
                            new ProgressCompletedSet(2, 60m, 8, nullRir ? null : 0),
                            new ProgressCompletedSet(3, 60m, 8, nullRir ? null : 0)
                        ])
                ]);

                var convService = new InMemoryConversationService();
                var modelProvider = new AdversarialTestModelProvider(simulatedLlmReply);
                var proposalService = new FakeProposalService();
                var contextBuilder = new FakeContextBuilder(snapshot, routineDetail, remo.Id, remoExposure);
                var exerciseRepo = new FakeExerciseRepository(catalog);
                var resolver = new GlobalCoachEntityResolver(exerciseRepo, contextBuilder);
                var router = new GlobalCoachIntentRouter(modelProvider);
                var sender = new FixtureSender(remo.Id, fixture, nullRir);
                var dispatcher = new GlobalCoachCapabilityDispatcher(contextBuilder, resolver, sender, proposalService, null, exerciseRepo);
                var composer = new GlobalCoachResponseComposer(modelProvider, Options.Create(new GlobalCoachPersistenceOptions()));

                var orchestrator = new GlobalCoachOrchestrator(
                    convService, contextBuilder, router, dispatcher, composer,
                    Options.Create(new GlobalCoachModelOptions()), proposalService);

                return new GroundingHarness { Orchestrator = orchestrator, Conversations = convService };
            }
        }

        private sealed class AdversarialTestModelProvider(string? simulatedReply) : IGlobalCoachModelProvider
        {
            public Task<GlobalCoachClassificationResult> ClassifyAsync(GlobalCoachClassificationRequest request, CancellationToken cancellationToken = default)
            {
                var msg = request.UserMessage.ToLowerInvariant();
                if (msg.Contains("remo con barra"))
                    return Task.FromResult(new GlobalCoachClassificationResult(GlobalCoachIntent.ProgressQuery, "Remo con barra", null, null, false, null, false));
                if (msg.Contains("armame una rutina"))
                    return Task.FromResult(new GlobalCoachClassificationResult(GlobalCoachIntent.RoutinePlanning, null, null, null, false, null, false));
                if (msg.Contains("historial"))
                    return Task.FromResult(new GlobalCoachClassificationResult(GlobalCoachIntent.TrainingHistoryQuery, null, null, null, false, null, false));
                return Task.FromResult(new GlobalCoachClassificationResult(GlobalCoachIntent.GeneralGuidance, null, null, null, false, null, false));
            }

            public Task<GlobalCoachReplyResult> GenerateReplyAsync(GlobalCoachReplyRequest request, CancellationToken cancellationToken = default)
                => Task.FromResult(new GlobalCoachReplyResult(simulatedReply ?? "Respuesta genérica de entrenamiento."));
        }

        private sealed class FixtureSender(Guid remoId, string fixture, bool nullRir) : ISender
        {
            public Task<TResponse> Send<TResponse>(IRequest<TResponse> request, CancellationToken cancellationToken = default)
            {
                if (request is GetCoachProgressQuery q)
                {
                    var dto = new CoachProgressDto(
                        q.ExerciseId,
                        new CoachProgressAnalysisDto(
                            1, 1, 1, false, false,
                            new CoachProgressLatestExposureDto(
                                Guid.NewGuid(), Guid.NewGuid(), NowUtc.AddDays(-2), true, 3,
                                nullRir ? 0 : 3,
                                nullRir ? 0 : 0,
                                nameof(LoadClassification.StableLoad), 60m,
                                nullRir ? 0m : 1m,
                                false, true,
                                new CoachProgressPrescriptionDto(3, 8, 10, 3, 4, 120))),
                        new CoachProgressRecommendationDto("ReviewPerformance", "Low", []),
                        new CoachProgressExplanationDto("Sin tendencia.", "Registrá otra sesión.", "Faltan comparables."));
                    return Task.FromResult((TResponse)(object)dto);
                }

                if (request is GenerateRoutineProposalQuery)
                {
                    var isNotFeasible = fixture == "routine_proposal_not_feasible";
                    var hasWarnings = fixture == "routine_proposal_with_warnings";
                    var proposal = new RoutinePlannerProposalDto(
                        Guid.NewGuid(), "v1", "hash-r", isNotFeasible ? "NotFeasible" : "Feasible",
                        "GanarMasaMuscular", "Intermedio", 4,
                        [
                            new RoutinePlannerProposalDayDto(1, "Lunes", "Preferred", "Upper", "A", 60, 3200,
                                [new RoutinePlannerProposalExerciseDto(Guid.NewGuid(), "ROW", "Remo con barra", 1, "HorizontalPull", "Compound", "Primary", 3, 8, 10, 2, 3, 120)])
                        ],
                        [new RoutinePlannerWeeklyVolumeDto("Espalda", 6)],
                        hasWarnings ? [new RoutinePlannerSelectionDiagnosticDto("EquipmentLimited", 1, 1)] : [],
                        []);
                    return Task.FromResult((TResponse)(object)proposal);
                }

                if (request is GenerateSessionAdaptationProposalQuery aq)
                {
                    if (fixture == "adaptation_equipment_incompatibility_exception")
                        throw new ArgumentException("La sesión planificada debe contener ejercicios.", "session");
                    if (fixture == "adaptation_unrelated_argument_exception")
                        throw new ArgumentException("Invalid EffortPreference.", "request");

                    var isNotFeasible = fixture == "adaptation_not_feasible";
                    var exceedsTime = fixture == "adaptation_exceeds_requested_minutes";
                    var noChanges = fixture == "adaptation_no_changes_needed";
                    var hasDiag = fixture == "adaptation_with_diagnostics" || isNotFeasible;

                    var origSec = 3600;
                    var adaptSec = exceedsTime ? 2400 : noChanges ? 3600 : 1800; // 40 min vs 30 min requested!

                    var changes = noChanges
                        ? Array.Empty<AdaptiveChangeDto>()
                        : [new AdaptiveChangeDto("ExerciseSetsReducedForTime", Guid.NewGuid(), remoId, "ROW", null, null, 3, 2, 3, 4, 3, 4, null)];

                    var diagnostics = hasDiag
                        ? [new AdaptiveDiagnosticDto("TimeTargetNotMet", isNotFeasible ? "Error" : "Warning", "No alcanzó el recorte de tiempo y se sustituyeron ejercicios por disponibilidad.")]
                        : Array.Empty<AdaptiveDiagnosticDto>();

                    var prop = new SessionAdaptationProposalDto(
                        Guid.NewGuid().ToString(), "hash-a", "v1",
                        isNotFeasible ? "NotFeasible" : noChanges ? "FeasibleWithoutChanges" : "FeasibleWithChanges",
                        new AdaptiveContextDto(aq.RoutineDayId, aq.AvailableMinutes, [], [], aq.EffortPreference.ToString()),
                        origSec, adaptSec,
                        [new AdaptiveExerciseDto(remoId, "ROW", "Remo con barra", 1, "HorizontalPull", "Compound", "Primary", 3, 8, 10, 3, 4, 120, null)],
                        [new AdaptiveExerciseDto(remoId, "ROW", "Remo con barra", 1, "HorizontalPull", "Compound", "Primary", noChanges ? 3 : 2, 8, 10, 3, 4, 120, null)],
                        changes,
                        diagnostics);
                    return Task.FromResult((TResponse)(object)prop);
                }

                throw new NotSupportedException(request.GetType().Name);
            }

            public Task Send<TRequest>(TRequest request, CancellationToken cancellationToken = default) where TRequest : IRequest => Task.CompletedTask;
            public Task<object?> Send(object request, CancellationToken cancellationToken = default) => Task.FromResult<object?>(null);
            public IAsyncEnumerable<TResponse> CreateStream<TResponse>(IStreamRequest<TResponse> request, CancellationToken cancellationToken = default) => throw new NotSupportedException();
            public IAsyncEnumerable<object?> CreateStream(object request, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        }

        private sealed class FakeProposalService : IGlobalCoachProposalService
        {
            public GlobalCoachPreparedProposal PrepareRoutineProposal(Guid conversationId, RoutinePlannerProposalDto proposal)
            {
                var id = Guid.NewGuid();
                var exp = NowUtc.AddMinutes(30);
                var isFeasible = !string.Equals(proposal.Feasibility, "NotFeasible", StringComparison.OrdinalIgnoreCase);
                var warnings = new List<string>();
                if (!isFeasible) warnings.Add("La propuesta no es viable con la configuración actual y no puede confirmarse.");
                if (proposal.SelectionDiagnostics.Count > 0 || proposal.PrescriptionDiagnostics.Count > 0)
                    warnings.Add($"Se registraron {proposal.SelectionDiagnostics.Count + proposal.PrescriptionDiagnostics.Count} observaciones del planificador para revisar antes de confirmar.");
                var commit = new GlobalCoachPendingProposalCommit(id, TipoPropuestaConversacionCoach.PlanificacionRutina, proposal.ProposalId.ToString(), proposal.ProposalHash, 1, "{}", "{}", isFeasible, exp);
                var summary = new GlobalCoachProposalSummaryDto(id, conversationId, nameof(TipoPropuestaConversacionCoach.PlanificacionRutina), nameof(EstadoPropuestaConversacionCoach.PendienteConfirmacion), isFeasible, isFeasible, "Propuesta de rutina", null, [], [], warnings, exp, null);
                return new GlobalCoachPreparedProposal(summary, commit);
            }

            public GlobalCoachPreparedProposal PrepareAdaptationProposal(Guid conversationId, SessionAdaptationProposalDto proposal, AdaptiveProposalRequestSnapshotV1 requestSnapshot)
            {
                var id = Guid.NewGuid();
                var exp = NowUtc.AddMinutes(30);
                var isFeasible = !string.Equals(proposal.Feasibility, "NotFeasible", StringComparison.OrdinalIgnoreCase);
                var warnings = proposal.Diagnostics.Select(d => d.Message).ToList();
                if (!isFeasible) warnings.Add("La adaptación no es viable con estas restricciones y no puede confirmarse.");
                var commit = new GlobalCoachPendingProposalCommit(id, TipoPropuestaConversacionCoach.AdaptacionSesion, proposal.ProposalId, proposal.ProposalHash, 1, "{}", "{}", isFeasible, exp);
                var summary = new GlobalCoachProposalSummaryDto(id, conversationId, nameof(TipoPropuestaConversacionCoach.AdaptacionSesion), nameof(EstadoPropuestaConversacionCoach.PendienteConfirmacion), isFeasible, isFeasible, "Adaptación propuesta", null, [], [], warnings, exp, null);
                return new GlobalCoachPreparedProposal(summary, commit);
            }

            public Task<GlobalCoachProposalSummaryDto> SaveRoutineProposalAsync(Guid conversationId, Guid turnId, RoutinePlannerProposalDto proposal, CancellationToken cancellationToken = default) => Task.FromResult(PrepareRoutineProposal(conversationId, proposal).Summary);
            public Task<GlobalCoachProposalSummaryDto> SaveAdaptationProposalAsync(Guid conversationId, Guid turnId, SessionAdaptationProposalDto proposal, AdaptiveProposalRequestSnapshotV1 requestSnapshot, CancellationToken cancellationToken = default) => Task.FromResult(PrepareAdaptationProposal(conversationId, proposal, requestSnapshot).Summary);
            public Task<GlobalCoachProposalDetailDto?> GetProposalAsync(Guid conversationId, Guid proposalId, CancellationToken cancellationToken = default) => Task.FromResult<GlobalCoachProposalDetailDto?>(null);
            public Task<GlobalCoachProposalSummaryDto> RefreshProposalSummaryAsync(Guid conversationId, GlobalCoachProposalSummaryDto persistedSummary, CancellationToken cancellationToken = default) => Task.FromResult(persistedSummary);
            public Task<GlobalCoachProposalConfirmationResponseDto> ConfirmProposalAsync(Guid conversationId, Guid proposalId, CancellationToken cancellationToken = default) => throw new NotSupportedException();
            public Task<GlobalCoachProposalCancelResponseDto> CancelProposalAsync(Guid conversationId, Guid proposalId, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        }

        private sealed class FakeExerciseRepository(IReadOnlyList<Ejercicio> items) : IExerciseRepository
        {
            public Task<IReadOnlyCollection<Ejercicio>> GetActiveAsync(CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyCollection<Ejercicio>>(items.ToArray());
            public Task<Ejercicio?> GetActiveByIdAsync(Guid id, CancellationToken cancellationToken = default) => Task.FromResult(items.FirstOrDefault(x => x.Id == id));
            public Task<Ejercicio?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) => Task.FromResult(items.FirstOrDefault(x => x.Id == id));
            public Task<IReadOnlyCollection<Guid>> GetValidActiveIdsAsync(IEnumerable<Guid> ids, CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyCollection<Guid>>([]);
        }

        private sealed class FakeContextBuilder(
            GlobalCoachSnapshot snapshot,
            GlobalCoachRoutineDetailContext routineDetail,
            Guid remoId,
            GlobalCoachExerciseExposuresContext remoExposure) : IGlobalCoachContextBuilder
        {
            public Task<GlobalCoachSnapshot> BuildBaseSnapshotAsync(CancellationToken cancellationToken = default) => Task.FromResult(snapshot);
            public GlobalCoachModelContext BuildModelContext(GlobalCoachSnapshot s) => new(null, null, null, null, false);
            public Task<GlobalCoachRoutineDetailContext?> GetRoutineDetailAsync(Guid routineId, CancellationToken cancellationToken = default) => Task.FromResult<GlobalCoachRoutineDetailContext?>(routineDetail);
            public Task<GlobalCoachRoutineDayDetailContext?> GetRoutineDayDetailAsync(Guid routineDayId, CancellationToken cancellationToken = default) => Task.FromResult(routineDetail.Days.FirstOrDefault(d => d.RoutineDayId == routineDayId));
            public Task<GlobalCoachEquipmentContext> GetUserEquipmentAsync(CancellationToken cancellationToken = default) => Task.FromResult(new GlobalCoachEquipmentContext([], 0, false));
            public Task<GlobalCoachExerciseExposuresContext?> GetRecentExerciseExposuresAsync(Guid exerciseId, CancellationToken cancellationToken = default) => Task.FromResult(exerciseId == remoId ? remoExposure : null);
            public Task<GlobalCoachRecentHistoryContext> GetRecentCompletedSessionsAsync(int? maxSessions = null, CancellationToken cancellationToken = default) => Task.FromResult(new GlobalCoachRecentHistoryContext(snapshot.LastCompletedSession is null ? [] : [snapshot.LastCompletedSession], 5));
            public Task<GlobalCoachCompletedSessionContext?> GetCompletedSessionReferenceAsync(Guid sessionId, CancellationToken cancellationToken = default) => Task.FromResult(snapshot.LastCompletedSession?.SessionId == sessionId ? snapshot.LastCompletedSession : null);
        }

        private sealed class InMemoryConversationService : IGlobalCoachConversationService
        {
            private readonly Dictionary<Guid, GlobalCoachStructuredState?> _states = [];
            private readonly List<GlobalCoachTurnDto> _turns = [];

            public Task<GlobalCoachConversationSummaryDto> CreateConversationAsync(CancellationToken cancellationToken = default)
            {
                var id = Guid.NewGuid();
                _states[id] = null;
                return Task.FromResult(new GlobalCoachConversationSummaryDto(id, NowUtc, NowUtc, 0, null));
            }

            public Task<GlobalCoachConversationSummaryDto?> GetConversationAsync(Guid conversationId, CancellationToken cancellationToken = default)
                => Task.FromResult(_states.ContainsKey(conversationId) ? new GlobalCoachConversationSummaryDto(conversationId, NowUtc, NowUtc, _turns.Count, _states[conversationId]) : null);

            public Task<IReadOnlyList<GlobalCoachConversationSummaryDto>> ListConversationsAsync(int? maxCount = null, CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<GlobalCoachConversationSummaryDto>>([]);
            public Task<GlobalCoachConversationPageDto> ListConversationsPageAsync(int? limit = null, string? cursor = null, CancellationToken cancellationToken = default) => Task.FromResult(new GlobalCoachConversationPageDto([], false, null));
            public Task<GlobalCoachTurnPageDto?> GetTurnsPageAsync(Guid conversationId, int? pageSize = null, int? beforeSequence = null, CancellationToken cancellationToken = default) => Task.FromResult<GlobalCoachTurnPageDto?>(null);
            public Task<GlobalCoachContextWindowDto?> GetRecentContextWindowAsync(Guid conversationId, CancellationToken cancellationToken = default)
                => Task.FromResult<GlobalCoachContextWindowDto?>(new GlobalCoachContextWindowDto(conversationId, [], _states.GetValueOrDefault(conversationId)));

            public Task<BeginGlobalCoachTurnResult> BeginTurnAsync(Guid conversationId, string clientTurnId, string userMessage, CancellationToken cancellationToken = default)
            {
                var attemptId = Guid.NewGuid();
                var turn = new GlobalCoachTurnDto(Guid.NewGuid(), conversationId, clientTurnId, _turns.Count + 1, userMessage, null, EstadoTurnoConversacionalCoach.Procesando, attemptId, null, null, NowUtc, null);
                _turns.Add(turn);
                return Task.FromResult(new BeginGlobalCoachTurnResult(BeginGlobalCoachTurnOutcome.Reserved, turn, attemptId));
            }

            public Task<CompleteGlobalCoachTurnResult> CompleteTurnAsync(Guid conversationId, Guid turnId, Guid attemptId, string coachResponse, GlobalCoachStructuredState? updatedStructuredState = null, bool updateStructuredState = false, string? structuredPayloadJson = null, GlobalCoachPendingProposalCommit? pendingProposal = null, CancellationToken cancellationToken = default)
            {
                var idx = _turns.FindIndex(t => t.TurnId == turnId);
                var updated = _turns[idx] with { CoachResponse = coachResponse, Status = EstadoTurnoConversacionalCoach.Completado, CompletedAtUtc = NowUtc, StructuredPayloadJson = structuredPayloadJson };
                _turns[idx] = updated;
                if (updateStructuredState) _states[conversationId] = updatedStructuredState;
                return Task.FromResult(new CompleteGlobalCoachTurnResult(CompleteGlobalCoachTurnOutcome.Completed, updated));
            }

            public Task<FailGlobalCoachTurnResult> FailTurnAsync(Guid conversationId, Guid turnId, Guid attemptId, string safeErrorCode, string safeErrorMessage, CancellationToken cancellationToken = default) => Task.FromResult(new FailGlobalCoachTurnResult(FailGlobalCoachTurnOutcome.Failed, null));
            public Task<bool> DeleteConversationAsync(Guid conversationId, CancellationToken cancellationToken = default) => Task.FromResult(_states.Remove(conversationId));
            public Task<PurgeExpiredConversationsResult> PurgeExpiredConversationsAsync(DateTime? asOfUtc = null, CancellationToken cancellationToken = default) => Task.FromResult(new PurgeExpiredConversationsResult(0, NowUtc));
        }
    }
}
