using Entrenate.Application.Coach.GlobalCoach.Context;
using Entrenate.Application.Coach.GlobalCoach.Model;
using Entrenate.Application.Coach.GlobalCoach.Orchestration;
using Entrenate.Application.Coach.GlobalCoach.Persistence;
using Entrenate.Application.Coach.LiveCoach.PostSession;
using Entrenate.Application.Coach.Progress.DTOs;
using Entrenate.Application.Coach.Progress.Queries.GetCoachProgress;
using Entrenate.Application.Common.Exceptions;
using Entrenate.Application.Common.Interfaces;
using Entrenate.Domain.Entidades;
using Entrenate.Domain.Enums;
using MediatR;
using Microsoft.Extensions.Options;
using Xunit;

namespace Entrenate.Application.UnitTests.Coach.GlobalCoach.Orchestration
{
    public sealed class GlobalCoachOrchestratorTests
    {
        private static readonly DateTime NowUtc = new(2026, 12, 3, 12, 0, 0, DateTimeKind.Utc);

        [Fact]
        public async Task SendTurnAsync_AmbiguousExerciseMention_AsksClarificationAndContinuesOnFollowUp()
        {
            var pressBanca = CreateExercise("Press banca con barra");
            var pressMilitar = CreateExercise("Press militar");
            var convService = new InMemoryConversationService();
            var conv = await convService.CreateConversationAsync();
            var modelProvider = new FakeModelProvider(
                classifyResult: new GlobalCoachClassificationResult(
                    GlobalCoachIntent.ProgressQuery, "press", null, null, false, null, false),
                replyAnswer: "En Press banca con barra venís sólido en repeticiones.");

            var orchestrator = CreateOrchestrator(
                convService,
                CreateSnapshot(hasActiveSession: false),
                [pressBanca, pressMilitar],
                modelProvider,
                new FakeSender(pressBanca.Id));

            // Turn 1: Ambiguous "press" -> ClarificationNeeded with real options, 0 reply LLM calls
            var turn1 = await orchestrator.SendTurnAsync(conv.ConversationId, "t-1", "¿Cómo vengo en press?");
            Assert.NotNull(turn1.Clarification);
            Assert.Equal("select_exercise", turn1.Clarification!.Code);
            Assert.Contains("Press banca con barra", turn1.Clarification.Options);
            Assert.Contains("Press militar", turn1.Clarification.Options);
            Assert.Equal(0, modelProvider.GenerateCalls);

            // Turn 2: User clarifies "Press banca con barra" -> resolves deterministically without extra classifier call!
            var turn2 = await orchestrator.SendTurnAsync(conv.ConversationId, "t-2", "Press banca con barra");
            Assert.Null(turn2.Clarification);
            Assert.Equal("exercise_progress", turn2.StructuredContent!.Kind);
            Assert.Equal("Press banca con barra", turn2.StructuredContent.Title);
            Assert.Equal(1, modelProvider.ClassifyCalls); // still 1 (turn 2 used deterministic clarification route)
            Assert.Equal(1, modelProvider.GenerateCalls);

            // Turn 3: Follow-up "¿Y con el esfuerzo?" reuses remembered SelectedExerciseId
            var turn3 = await orchestrator.SendTurnAsync(conv.ConversationId, "t-3", "¿Y con el esfuerzo?");
            Assert.Equal("exercise_progress", turn3.StructuredContent!.Kind);
            Assert.Equal("Press banca con barra", turn3.StructuredContent.Title);
            Assert.Equal(1, modelProvider.ClassifyCalls); // deterministic follow-up
        }

        [Fact]
        public async Task SendTurnAsync_ActiveSessionPresent_DoesNotRedirectUnrelatedProfileQuery()
        {
            var convService = new InMemoryConversationService();
            var conv = await convService.CreateConversationAsync();
            var modelProvider = new FakeModelProvider();
            var orchestrator = CreateOrchestrator(
                convService,
                CreateSnapshot(hasActiveSession: true),
                [],
                modelProvider,
                new FakeSender());

            var profileReply = await orchestrator.SendTurnAsync(conv.ConversationId, "t-prof", "mi perfil");
            Assert.Equal("training_profile", profileReply.StructuredContent!.Kind);
            Assert.Null(profileReply.Handoff);
            Assert.Equal(0, modelProvider.ClassifyCalls);
            Assert.Equal(0, modelProvider.GenerateCalls);

            // Operational command during active session -> Handoff to /training
            var handoffReply = await orchestrator.SendTurnAsync(conv.ConversationId, "t-live", "registrá la serie de 100 kg");
            Assert.NotNull(handoffReply.Handoff);
            Assert.Equal("/training", handoffReply.Handoff!.Route);
            Assert.Equal(0, modelProvider.ClassifyCalls);
        }

        [Fact]
        public async Task SendTurnAsync_PostSessionReview_UsesDeterministicSemanticsWithoutLlmCalls()
        {
            var sessionId = Guid.NewGuid();
            var convService = new InMemoryConversationService();
            var conv = await convService.CreateConversationAsync();
            var modelProvider = new FakeModelProvider();

            var summary = new PostSessionCoachSummaryDto(
                sessionId, 1, 1, 0, 2, 0, 2, [], [],
                [new PostSessionExerciseSummaryDto(Guid.NewGuid(), "Press banca", true, false, 2, 0, 2, 2, 2, 0, 3, 2)],
                []);

            var orchestrator = CreateOrchestrator(
                convService,
                CreateSnapshot(hasActiveSession: false, lastCompletedSessionId: sessionId),
                [],
                modelProvider,
                new FakeSender(postSessionSummary: summary));

            var reply = await orchestrator.SendTurnAsync(conv.ConversationId, "t-post", "¿Dónde rendí peor en mi último entrenamiento?");

            Assert.Equal(0, modelProvider.ClassifyCalls);
            Assert.Equal(0, modelProvider.GenerateCalls);
            Assert.Contains("no equivale necesariamente a bajo rendimiento", reply.Answer!);
            Assert.Equal("post_session_summary", reply.StructuredContent!.Kind);
            Assert.Equal($"/history/{sessionId}", reply.Handoff!.Route);
        }

        [Fact]
        public async Task SendTurnAsync_ReplayedClientTurnId_ReturnsPersistedAnswerAndStructuredContentWithZeroModelCalls()
        {
            var convService = new InMemoryConversationService();
            var conv = await convService.CreateConversationAsync();
            var modelProvider = new FakeModelProvider();
            var orchestrator = CreateOrchestrator(
                convService,
                CreateSnapshot(hasActiveSession: false),
                [],
                modelProvider,
                new FakeSender());

            var first = await orchestrator.SendTurnAsync(conv.ConversationId, "idem-1", "armame una rutina nueva");
            Assert.False(first.WasReplayed);
            Assert.Equal("/coach/routines", first.Handoff!.Route);

            var replay = await orchestrator.SendTurnAsync(conv.ConversationId, "idem-1", "armame una rutina nueva");
            Assert.True(replay.WasReplayed);
            Assert.Equal(first.Answer, replay.Answer);
            Assert.Equal("/coach/routines", replay.Handoff!.Route);
            Assert.Equal(0, modelProvider.ClassifyCalls);
            Assert.Equal(0, modelProvider.GenerateCalls);
        }

        [Fact]
        public async Task SendTurnAsync_ProviderTimeout_MarksTurnFailedSafelyAndPropagatesProviderException()
        {
            var convService = new InMemoryConversationService();
            var conv = await convService.CreateConversationAsync();
            var modelProvider = new FakeModelProvider(throwOnClassify: new AiProviderException(AiProviderFailure.Timeout));
            var orchestrator = CreateOrchestrator(
                convService,
                CreateSnapshot(hasActiveSession: false),
                [],
                modelProvider,
                new FakeSender());

            await Assert.ThrowsAsync<AiProviderException>(
                () => orchestrator.SendTurnAsync(conv.ConversationId, "t-err", "qué opinás de mi volumen semanal?"));

            Assert.Equal(1, convService.FailedCalls);
            Assert.Equal("ProviderTimeout", convService.LastErrorCode);
        }

        [Fact]
        public async Task EntityResolver_RejectsInventedGuid()
        {
            var resolver = new GlobalCoachEntityResolver(
                new FakeExerciseRepository([CreateExercise("Sentadilla")]),
                new FakeContextBuilder(CreateSnapshot(false)));

            var result = await resolver.ResolveExerciseAsync(
                Guid.NewGuid().ToString(),
                CreateSnapshot(false),
                null);

            Assert.Equal(EntityResolutionStatus.NotFound, result.Status);
        }

        [Fact]
        public void PersonalitySanitizer_StripsLeakedInternalTokens()
        {
            var cleaned = GlobalCoachPersonality.SanitizeCoachAnswer(
                "En ProgressQuery detecté ExcessiveEffortEvents (latestRirCoverage, evidenceLevel, latestReferenceLoad) en 2 series según GlobalCoachOrchestrator.",
                500);

            Assert.DoesNotContain("ProgressQuery", cleaned);
            Assert.DoesNotContain("ExcessiveEffortEvents", cleaned);
            Assert.DoesNotContain("GlobalCoachOrchestrator", cleaned);
            Assert.DoesNotContain("latestRirCoverage", cleaned);
            Assert.DoesNotContain("evidenceLevel", cleaned);
            Assert.DoesNotContain("latestReferenceLoad", cleaned);
        }

        [Fact]
        public async Task SendTurnAsync_PostSessionReview_RirZeroQuestionInMixedSession_ClarifiesEffortVsPerformance()
        {
            var sessionId = Guid.NewGuid();
            var convService = new InMemoryConversationService();
            var conv = await convService.CreateConversationAsync();
            var summary = new PostSessionCoachSummaryDto(
                SessionId: sessionId,
                TotalExercises: 2,
                CompletedExercises: 2,
                OmittedExercises: 0,
                CompletedSets: 4,
                UnderperformanceEvents: 1,
                ExcessiveEffortEvents: 1,
                AdaptationsApplied: [],
                BestSets: [],
                Exercises:
                [
                    new PostSessionExerciseSummaryDto(Guid.NewGuid(), "Press banca con barra", true, false, 2, 0, 1, 2, 1, 0, 3, 2),
                    new PostSessionExerciseSummaryDto(Guid.NewGuid(), "Remo con barra", true, false, 2, 1, 0, 2, 1, 2, 0, 1)
                ],
                NotableObservations: []);

            var orchestrator = CreateOrchestrator(
                convService,
                CreateSnapshot(hasActiveSession: false, lastCompletedSessionId: sessionId),
                [],
                new FakeModelProvider(),
                new FakeSender(postSessionSummary: summary));

            // Turn 1 establishes PostSessionReview context
            await orchestrator.SendTurnAsync(conv.ConversationId, "rir0-1", "Resumime mi último entrenamiento");

            // Turn 2 asks specifically about RIR 0 in a mixed session
            var t2 = await orchestrator.SendTurnAsync(conv.ConversationId, "rir0-2", "¿Rendí mal por haber entrenado con RIR 0?");

            Assert.Contains("no implica necesariamente bajo rendimiento", t2.Answer, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("RIR 0", t2.Answer, StringComparison.OrdinalIgnoreCase);
        }

        [Fact]
        public async Task SendTurnAsync_PendingClarification_AllowsTopicSwitchWithoutTrappingUser()
        {
            var convService = new InMemoryConversationService();
            var conv = await convService.CreateConversationAsync();
            var modelProvider = new FakeModelProvider(
                classifyResult: new GlobalCoachClassificationResult(
                    GlobalCoachIntent.ProgressQuery, null, null, null, false, null, false));

            var orchestrator = CreateOrchestrator(
                convService,
                CreateSnapshot(hasActiveSession: false),
                [],
                modelProvider,
                new FakeSender());

            // Turn 1 sets PendingClarificationCode = "select_exercise"
            var t1 = await orchestrator.SendTurnAsync(conv.ConversationId, "ts-1", "¿Cómo vengo progresando?");
            Assert.Equal("select_exercise", t1.Clarification!.Code);

            // Turn 2 switches topic to active routine -> must NOT stay trapped in select_exercise!
            var t2 = await orchestrator.SendTurnAsync(conv.ConversationId, "ts-2", "¿Qué rutina tengo activa?");
            Assert.Null(t2.Clarification);
            Assert.Equal("routine_summary", t2.StructuredContent!.Kind);
        }

        private static GlobalCoachOrchestrator CreateOrchestrator(
            InMemoryConversationService convService,
            GlobalCoachSnapshot snapshot,
            IReadOnlyList<Ejercicio> exercises,
            IGlobalCoachModelProvider modelProvider,
            ISender sender)
        {
            var contextBuilder = new FakeContextBuilder(snapshot);
            var resolver = new GlobalCoachEntityResolver(new FakeExerciseRepository(exercises), contextBuilder);
            var router = new GlobalCoachIntentRouter(modelProvider);
            var dispatcher = new GlobalCoachCapabilityDispatcher(contextBuilder, resolver, sender);
            var composer = new GlobalCoachResponseComposer(
                modelProvider,
                Options.Create(new GlobalCoachPersistenceOptions()));

            return new GlobalCoachOrchestrator(
                convService,
                contextBuilder,
                router,
                dispatcher,
                composer,
                Options.Create(new GlobalCoachModelOptions()));
        }

        private static GlobalCoachSnapshot CreateSnapshot(
            bool hasActiveSession,
            Guid? lastCompletedSessionId = null)
        {
            var routineId = Guid.NewGuid();
            var dayId = Guid.NewGuid();
            return new GlobalCoachSnapshot(
                NowUtc,
                new GlobalCoachProfileContext(
                    ObjetivoEntrenamiento.GanarMasaMuscular,
                    NivelExperiencia.Intermedio,
                    4,
                    [DiaSemana.Lunes, DiaSemana.Jueves],
                    60,
                    EntornoEntrenamiento.GimnasioComercial,
                    6),
                new GlobalCoachActiveRoutineContext(
                    routineId,
                    "Upper / Lower",
                    true,
                    2,
                    [new GlobalCoachRoutineDayRef(dayId, 1, "Empuje", DiaSemana.Lunes, 5)],
                    false,
                    false),
                hasActiveSession
                    ? new GlobalCoachActiveSessionContext(
                        Guid.NewGuid(), routineId, dayId, "Empuje", NowUtc.AddMinutes(-15), EstadoSesionEntrenamiento.EnCurso, 5, 3)
                    : null,
                lastCompletedSessionId.HasValue
                    ? new GlobalCoachCompletedSessionContext(
                        lastCompletedSessionId.Value, dayId, "Empuje", NowUtc.AddDays(-1), NowUtc.AddDays(-1).AddMinutes(50), 50, 5, 16, EstadoSesionEntrenamiento.Completada)
                    : null,
                new GlobalCoachAvailabilityState(true, true, hasActiveSession, lastCompletedSessionId.HasValue));
        }

        private static Ejercicio CreateExercise(string name)
            => new() { Id = Guid.NewGuid(), Nombre = name, GrupoMuscularPrincipal = "Pecho", Activo = true };

        private sealed class FakeModelProvider(
            GlobalCoachClassificationResult? classifyResult = null,
            string replyAnswer = "Respuesta grounded de prueba.",
            Exception? throwOnClassify = null) : IGlobalCoachModelProvider
        {
            public int ClassifyCalls { get; private set; }
            public int GenerateCalls { get; private set; }

            public Task<GlobalCoachClassificationResult> ClassifyAsync(
                GlobalCoachClassificationRequest request,
                CancellationToken cancellationToken = default)
            {
                ClassifyCalls++;
                if (throwOnClassify is not null)
                    throw throwOnClassify;

                return Task.FromResult(classifyResult ?? new GlobalCoachClassificationResult(
                    GlobalCoachIntent.GeneralGuidance, null, null, null, false, null, false));
            }

            public Task<GlobalCoachReplyResult> GenerateReplyAsync(
                GlobalCoachReplyRequest request,
                CancellationToken cancellationToken = default)
            {
                GenerateCalls++;
                return Task.FromResult(new GlobalCoachReplyResult(replyAnswer));
            }
        }

        private sealed class FakeSender(
            Guid? progressExerciseId = null,
            PostSessionCoachSummaryDto? postSessionSummary = null) : ISender
        {
            public Task<TResponse> Send<TResponse>(IRequest<TResponse> request, CancellationToken cancellationToken = default)
            {
                if (request is GetCoachProgressQuery q)
                {
                    var dto = new CoachProgressDto(
                        q.ExerciseId,
                        new CoachProgressAnalysisDto(
                            ValidExposureCount: 3,
                            DistinctSessionCount: 3,
                            ComparableExposureCount: 3,
                            PrescriptionChanged: false,
                            LoadChanged: false,
                            LatestExposure: null),
                        new CoachProgressRecommendationDto(
                            Decision: "IncreaseLoad",
                            EvidenceLevel: "Sufficient",
                            ReasonCodes: []),
                        new CoachProgressExplanationDto(
                            Detection: "Cumpliste las repeticiones objetivo en tus últimas sesiones.",
                            Recommendation: "Podés probar una suba moderada de carga.",
                            Rationale: "3 sesiones comparables registradas."));
                    return Task.FromResult((TResponse)(object)dto);
                }

                if (request is GetPostSessionCoachSummaryQuery && postSessionSummary is not null)
                {
                    return Task.FromResult((TResponse)(object)postSessionSummary);
                }

                throw new NotSupportedException($"Unexpected request {request.GetType().Name} (expected {progressExerciseId}).");
            }

            public Task Send<TRequest>(TRequest request, CancellationToken cancellationToken = default) where TRequest : IRequest
                => throw new NotSupportedException();
            public Task<object?> Send(object request, CancellationToken cancellationToken = default)
                => throw new NotSupportedException();
            public IAsyncEnumerable<TResponse> CreateStream<TResponse>(IStreamRequest<TResponse> request, CancellationToken cancellationToken = default)
                => throw new NotSupportedException();
            public IAsyncEnumerable<object?> CreateStream(object request, CancellationToken cancellationToken = default)
                => throw new NotSupportedException();
        }

        private sealed class FakeExerciseRepository(IReadOnlyList<Ejercicio> items) : IExerciseRepository
        {
            public Task<IReadOnlyCollection<Ejercicio>> GetActiveAsync(CancellationToken cancellationToken = default)
                => Task.FromResult<IReadOnlyCollection<Ejercicio>>(items.ToArray());
            public Task<Ejercicio?> GetActiveByIdAsync(Guid id, CancellationToken cancellationToken = default)
                => Task.FromResult(items.FirstOrDefault(x => x.Id == id));
            public Task<Ejercicio?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
                => Task.FromResult(items.FirstOrDefault(x => x.Id == id));
            public Task<IReadOnlyCollection<Guid>> GetValidActiveIdsAsync(IEnumerable<Guid> ids, CancellationToken cancellationToken = default)
                => Task.FromResult<IReadOnlyCollection<Guid>>([]);
        }

        private sealed class FakeContextBuilder(GlobalCoachSnapshot snapshot) : IGlobalCoachContextBuilder
        {
            public Task<GlobalCoachSnapshot> BuildBaseSnapshotAsync(CancellationToken cancellationToken = default)
                => Task.FromResult(snapshot);
            public GlobalCoachModelContext BuildModelContext(GlobalCoachSnapshot s)
                => new(null, null, null, null, false);
            public Task<GlobalCoachRoutineDetailContext?> GetRoutineDetailAsync(Guid routineId, CancellationToken cancellationToken = default)
                => Task.FromResult<GlobalCoachRoutineDetailContext?>(null);
            public Task<GlobalCoachRoutineDayDetailContext?> GetRoutineDayDetailAsync(Guid routineDayId, CancellationToken cancellationToken = default)
                => Task.FromResult<GlobalCoachRoutineDayDetailContext?>(null);
            public Task<GlobalCoachEquipmentContext> GetUserEquipmentAsync(CancellationToken cancellationToken = default)
                => Task.FromResult(new GlobalCoachEquipmentContext([], 0, false));
            public Task<GlobalCoachExerciseExposuresContext?> GetRecentExerciseExposuresAsync(Guid exerciseId, CancellationToken cancellationToken = default)
                => Task.FromResult<GlobalCoachExerciseExposuresContext?>(null);
            public Task<GlobalCoachRecentHistoryContext> GetRecentCompletedSessionsAsync(int? maxSessions = null, CancellationToken cancellationToken = default)
                => Task.FromResult(new GlobalCoachRecentHistoryContext(
                    snapshot.LastCompletedSession is null ? [] : [snapshot.LastCompletedSession], 5));
            public Task<GlobalCoachCompletedSessionContext?> GetCompletedSessionReferenceAsync(Guid sessionId, CancellationToken cancellationToken = default)
                => Task.FromResult(snapshot.LastCompletedSession?.SessionId == sessionId ? snapshot.LastCompletedSession : null);
        }

        private sealed class InMemoryConversationService : IGlobalCoachConversationService
        {
            private readonly Dictionary<Guid, GlobalCoachStructuredState?> _states = [];
            private readonly List<GlobalCoachTurnDto> _turns = [];
            public int FailedCalls { get; private set; }
            public string? LastErrorCode { get; private set; }

            public Task<GlobalCoachConversationSummaryDto> CreateConversationAsync(CancellationToken cancellationToken = default)
            {
                var id = Guid.NewGuid();
                _states[id] = null;
                return Task.FromResult(new GlobalCoachConversationSummaryDto(id, NowUtc, NowUtc, 0, null));
            }

            public Task<GlobalCoachConversationSummaryDto?> GetConversationAsync(Guid conversationId, CancellationToken cancellationToken = default)
                => Task.FromResult(_states.ContainsKey(conversationId)
                    ? new GlobalCoachConversationSummaryDto(conversationId, NowUtc, NowUtc, _turns.Count, _states[conversationId])
                    : null);

            public Task<IReadOnlyList<GlobalCoachConversationSummaryDto>> ListConversationsAsync(int? maxCount = null, CancellationToken cancellationToken = default)
                => Task.FromResult<IReadOnlyList<GlobalCoachConversationSummaryDto>>([]);

            public Task<GlobalCoachConversationPageDto> ListConversationsPageAsync(int? limit = null, string? cursor = null, CancellationToken cancellationToken = default)
                => Task.FromResult(new GlobalCoachConversationPageDto([], false, null));

            public Task<GlobalCoachTurnPageDto?> GetTurnsPageAsync(Guid conversationId, int? pageSize = null, int? beforeSequence = null, CancellationToken cancellationToken = default)
                => Task.FromResult<GlobalCoachTurnPageDto?>(null);

            public Task<GlobalCoachContextWindowDto?> GetRecentContextWindowAsync(Guid conversationId, CancellationToken cancellationToken = default)
            {
                var completed = _turns
                    .Where(t => t.ConversationId == conversationId && t.Status == EstadoTurnoConversacionalCoach.Completado && t.CoachResponse is not null)
                    .TakeLast(6)
                    .Select(t => new GlobalCoachContextWindowTurnDto(t.Sequence, t.UserMessage, t.CoachResponse!, t.CompletedAtUtc ?? NowUtc))
                    .ToArray();
                return Task.FromResult<GlobalCoachContextWindowDto?>(
                    new GlobalCoachContextWindowDto(conversationId, completed, _states.GetValueOrDefault(conversationId)));
            }

            public Task<BeginGlobalCoachTurnResult> BeginTurnAsync(Guid conversationId, string clientTurnId, string userMessage, CancellationToken cancellationToken = default)
            {
                var existing = _turns.FirstOrDefault(t => t.ConversationId == conversationId && t.ClientTurnId == clientTurnId);
                if (existing is not null && existing.Status == EstadoTurnoConversacionalCoach.Completado)
                {
                    return Task.FromResult(new BeginGlobalCoachTurnResult(BeginGlobalCoachTurnOutcome.ReplayedCompleted, existing, null));
                }

                var attemptId = Guid.NewGuid();
                var turn = new GlobalCoachTurnDto(
                    Guid.NewGuid(), conversationId, clientTurnId, _turns.Count + 1, userMessage, null,
                    EstadoTurnoConversacionalCoach.Procesando, attemptId, null, null, NowUtc, null);
                _turns.Add(turn);
                return Task.FromResult(new BeginGlobalCoachTurnResult(BeginGlobalCoachTurnOutcome.Reserved, turn, attemptId));
            }

            public Task<CompleteGlobalCoachTurnResult> CompleteTurnAsync(
                Guid conversationId, Guid turnId, Guid attemptId, string coachResponse,
                GlobalCoachStructuredState? updatedStructuredState = null, bool updateStructuredState = false,
                string? structuredPayloadJson = null, GlobalCoachPendingProposalCommit? pendingProposal = null, CancellationToken cancellationToken = default)
            {
                var idx = _turns.FindIndex(t => t.TurnId == turnId);
                var updated = _turns[idx] with
                {
                    CoachResponse = coachResponse,
                    Status = EstadoTurnoConversacionalCoach.Completado,
                    CompletedAtUtc = NowUtc,
                    StructuredPayloadJson = structuredPayloadJson
                };
                _turns[idx] = updated;
                if (updateStructuredState) _states[conversationId] = updatedStructuredState;
                return Task.FromResult(new CompleteGlobalCoachTurnResult(CompleteGlobalCoachTurnOutcome.Completed, updated));
            }

            public Task<FailGlobalCoachTurnResult> FailTurnAsync(Guid conversationId, Guid turnId, Guid attemptId, string safeErrorCode, string safeErrorMessage, CancellationToken cancellationToken = default)
            {
                FailedCalls++;
                LastErrorCode = safeErrorCode;
                return Task.FromResult(new FailGlobalCoachTurnResult(FailGlobalCoachTurnOutcome.Failed, null));
            }

            public Task<bool> DeleteConversationAsync(Guid conversationId, CancellationToken cancellationToken = default)
                => Task.FromResult(_states.Remove(conversationId));

            public Task<PurgeExpiredConversationsResult> PurgeExpiredConversationsAsync(DateTime? asOfUtc = null, CancellationToken cancellationToken = default)
                => Task.FromResult(new PurgeExpiredConversationsResult(0, NowUtc));
        }
    }
}
