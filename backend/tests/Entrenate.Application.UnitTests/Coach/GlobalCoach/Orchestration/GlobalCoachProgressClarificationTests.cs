using Entrenate.Application.Coach.GlobalCoach.Context;
using Entrenate.Application.Coach.GlobalCoach.Model;
using Entrenate.Application.Coach.GlobalCoach.Orchestration;
using Entrenate.Application.Coach.GlobalCoach.Persistence;
using Entrenate.Application.Coach.Progress.DTOs;
using Entrenate.Application.Coach.Progress.Queries.GetCoachProgress;
using Entrenate.Application.Common.Interfaces;
using Entrenate.Domain.Entidades;
using Entrenate.Domain.Enums;
using MediatR;
using Microsoft.Extensions.Options;
using Xunit;

namespace Entrenate.Application.UnitTests.Coach.GlobalCoach.Orchestration
{
    public sealed class GlobalCoachProgressClarificationTests
    {
        private static readonly DateTime NowUtc = new(2026, 12, 7, 12, 0, 0, DateTimeKind.Utc);

        [Fact]
        public async Task ProgressFlow_ReproducesReportedSequence_PechoPlanoThenPechoPlanoConBarra_ResolvesWithoutLoop()
        {
            var catalog = CreateCatalog();
            var pressBarra = catalog.Single(e => e.Nombre == "Press banca con barra");
            var convService = new InMemoryConversationService();
            var conv = await convService.CreateConversationAsync();
            var modelProvider = new FakeModelProvider(
                classifyResult: new GlobalCoachClassificationResult(
                    GlobalCoachIntent.ProgressQuery, null, null, null, false, null, false),
                replyAnswer: "En Press banca con barra venís cumpliendo las repeticiones objetivo en 3 sesiones comparables.");

            var orchestrator = CreateOrchestrator(
                convService,
                CreateSnapshotWithRoutine(catalog),
                catalog,
                modelProvider,
                new FakeSender(validExposureCount: 3),
                CreateRoutineDetail(catalog));

            // Turn 1: "¿Cómo vengo progresando?" -> asks which exercise + suggests routine options
            var turn1 = await orchestrator.SendTurnAsync(conv.ConversationId, "t-1", "¿Cómo vengo progresando?");
            Assert.NotNull(turn1.Clarification);
            Assert.Equal("select_exercise", turn1.Clarification!.Code);
            Assert.Equal("¿Sobre qué ejercicio querés revisar tu progreso?", turn1.Clarification.Question);
            Assert.NotEmpty(turn1.Clarification.Options);

            // Turn 2: "Pecho Plano" -> colloquial alias resolves to Ambiguous (barra vs mancuernas), NOT generic loop
            var turn2 = await orchestrator.SendTurnAsync(conv.ConversationId, "t-2", "Pecho Plano");
            Assert.NotNull(turn2.Clarification);
            Assert.Equal("select_exercise", turn2.Clarification!.Code);
            Assert.Contains("Press banca con barra", turn2.Clarification.Options);
            Assert.Contains("Press banca con mancuernas", turn2.Clarification.Options);
            Assert.NotEqual("¿Sobre qué ejercicio querés revisar tu progreso?", turn2.Clarification.Question);

            // Turn 3: "Pecho plano con barra" -> resolves deterministically to "Press banca con barra"
            var turn3 = await orchestrator.SendTurnAsync(conv.ConversationId, "t-3", "Pecho plano con barra");
            Assert.Null(turn3.Clarification);
            Assert.NotNull(turn3.StructuredContent);
            Assert.Equal("exercise_progress", turn3.StructuredContent!.Kind);
            Assert.Equal(pressBarra.Nombre, turn3.StructuredContent.Title);
        }

        [Fact]
        public async Task ProgressFlow_PressBancaAmbiguousThenChipSelection_ResolvesCleanly()
        {
            var catalog = CreateCatalog();
            var convService = new InMemoryConversationService();
            var conv = await convService.CreateConversationAsync();
            var modelProvider = new FakeModelProvider(
                classifyResult: new GlobalCoachClassificationResult(
                    GlobalCoachIntent.ProgressQuery, null, null, null, false, null, false),
                replyAnswer: "En Press banca con mancuernas tenés una progresión consistente.");

            var orchestrator = CreateOrchestrator(
                convService,
                CreateSnapshotWithRoutine(catalog),
                catalog,
                modelProvider,
                new FakeSender(validExposureCount: 3),
                CreateRoutineDetail(catalog));

            var turn1 = await orchestrator.SendTurnAsync(conv.ConversationId, "t-1", "¿Cómo vengo progresando?");
            Assert.Equal("select_exercise", turn1.Clarification!.Code);

            var turn2 = await orchestrator.SendTurnAsync(conv.ConversationId, "t-2", "Press banca");
            Assert.NotNull(turn2.Clarification);
            Assert.Equal("select_exercise", turn2.Clarification!.Code);
            Assert.Contains("Press banca con barra", turn2.Clarification.Options);
            Assert.Contains("Press banca con mancuernas", turn2.Clarification.Options);

            var turn3 = await orchestrator.SendTurnAsync(conv.ConversationId, "t-3", "Press banca con mancuernas");
            Assert.Null(turn3.Clarification);
            Assert.Equal("exercise_progress", turn3.StructuredContent!.Kind);
            Assert.Equal("Press banca con mancuernas", turn3.StructuredContent.Title);
        }

        [Fact]
        public async Task ProgressFlow_ExactCatalogName_ResolvesDirectlyOnSecondTurn()
        {
            var catalog = CreateCatalog();
            var convService = new InMemoryConversationService();
            var conv = await convService.CreateConversationAsync();
            var modelProvider = new FakeModelProvider(
                classifyResult: new GlobalCoachClassificationResult(
                    GlobalCoachIntent.ProgressQuery, null, null, null, false, null, false),
                replyAnswer: "En Sentadilla con barra mantenés una buena progresión.");

            var orchestrator = CreateOrchestrator(
                convService,
                CreateSnapshotWithRoutine(catalog),
                catalog,
                modelProvider,
                new FakeSender(validExposureCount: 3),
                CreateRoutineDetail(catalog));

            var turn1 = await orchestrator.SendTurnAsync(conv.ConversationId, "t-1", "¿Cómo vengo progresando?");
            Assert.Equal("select_exercise", turn1.Clarification!.Code);

            var turn2 = await orchestrator.SendTurnAsync(conv.ConversationId, "t-2", "Sentadilla con barra");
            Assert.Null(turn2.Clarification);
            Assert.Equal("exercise_progress", turn2.StructuredContent!.Kind);
            Assert.Equal("Sentadilla con barra", turn2.StructuredContent.Title);
        }

        [Fact]
        public async Task ProgressFlow_UnknownExerciseMention_DoesNotLoopGenericQuestionAndOffersRoutineChips()
        {
            var catalog = CreateCatalog();
            var convService = new InMemoryConversationService();
            var conv = await convService.CreateConversationAsync();
            var modelProvider = new FakeModelProvider(
                classifyResult: new GlobalCoachClassificationResult(
                    GlobalCoachIntent.ProgressQuery, null, null, null, false, null, false));

            var orchestrator = CreateOrchestrator(
                convService,
                CreateSnapshotWithRoutine(catalog),
                catalog,
                modelProvider,
                new FakeSender(validExposureCount: 3),
                CreateRoutineDetail(catalog));

            var turn1 = await orchestrator.SendTurnAsync(conv.ConversationId, "t-1", "¿Cómo vengo progresando?");
            Assert.Equal("¿Sobre qué ejercicio querés revisar tu progreso?", turn1.Clarification!.Question);

            var turn2 = await orchestrator.SendTurnAsync(conv.ConversationId, "t-2", "Vuelo espacial cuántico");
            Assert.NotNull(turn2.Clarification);
            Assert.Equal("select_exercise", turn2.Clarification!.Code);
            Assert.Contains("No encontré «Vuelo espacial cuántico» en el catálogo de ejercicios", turn2.Clarification.Question);
            Assert.NotEqual("¿Sobre qué ejercicio querés revisar tu progreso?", turn2.Clarification.Question);
            Assert.Contains("Press banca con barra", turn2.Clarification.Options);
            Assert.Equal(0, modelProvider.GenerateCalls);
        }

        [Fact]
        public async Task ProgressFlow_ValidExerciseWithoutSufficientRecords_InformsInsufficientEvidenceDeterministically()
        {
            var catalog = CreateCatalog();
            var convService = new InMemoryConversationService();
            var conv = await convService.CreateConversationAsync();
            var modelProvider = new FakeModelProvider(
                classifyResult: new GlobalCoachClassificationResult(
                    GlobalCoachIntent.ProgressQuery, null, null, null, false, null, false));

            var orchestrator = CreateOrchestrator(
                convService,
                CreateSnapshotWithRoutine(catalog),
                catalog,
                modelProvider,
                new FakeSender(validExposureCount: 0),
                CreateRoutineDetail(catalog));

            var turn1 = await orchestrator.SendTurnAsync(conv.ConversationId, "t-1", "¿Cómo vengo progresando?");
            Assert.Equal("select_exercise", turn1.Clarification!.Code);

            var turn2 = await orchestrator.SendTurnAsync(conv.ConversationId, "t-2", "Pecho plano con barra");
            Assert.Null(turn2.Clarification);
            Assert.Equal("exercise_progress", turn2.StructuredContent!.Kind);
            Assert.Equal("Press banca con barra", turn2.StructuredContent.Title);
            Assert.Contains("Todavía no tengo entrenamientos registrados", turn2.Answer!, StringComparison.OrdinalIgnoreCase);
            Assert.Equal(0, modelProvider.GenerateCalls);
        }

        [Theory]
        [InlineData("mi perfil", GlobalCoachIntent.TrainingProfileQuery)]
        [InlineData("adaptame hoy a 30 minutos", GlobalCoachIntent.SessionAdaptation)]
        [InlineData("armame una rutina nueva", GlobalCoachIntent.RoutinePlanning)]
        public async Task IntentRouter_DuringPendingExerciseClarification_AllowsDeterministicTopicSwitch(
            string newMessage,
            GlobalCoachIntent expectedIntent)
        {
            var modelProvider = new FakeModelProvider();
            var router = new GlobalCoachIntentRouter(modelProvider);
            var pendingState = new GlobalCoachStructuredState(
                ActiveIntent: nameof(GlobalCoachIntent.ProgressQuery),
                PendingClarificationCode: "select_exercise");
            var snapshot = CreateSnapshotWithRoutine(CreateCatalog());
            var modelContext = new GlobalCoachModelContext(null, null, null, null, false);

            var contextWindow = new GlobalCoachContextWindowDto(Guid.NewGuid(), [], pendingState);

            var decision = await router.RouteAsync(newMessage, snapshot, modelContext, contextWindow);

            Assert.Equal(expectedIntent, decision.Intent);
            Assert.Equal(0, modelProvider.ClassifyCalls);
        }

        [Theory]
        [InlineData("mostrame mi rutina")]
        [InlineData("¿qué me toca hoy?")]
        public async Task IntentRouter_DuringPendingExerciseClarification_DoesNotTrapNonExerciseQuestions(
            string newMessage)
        {
            var modelProvider = new FakeModelProvider();
            var router = new GlobalCoachIntentRouter(modelProvider);
            var pendingState = new GlobalCoachStructuredState(
                ActiveIntent: nameof(GlobalCoachIntent.ProgressQuery),
                PendingClarificationCode: "select_exercise");
            var snapshot = CreateSnapshotWithRoutine(CreateCatalog());
            var modelContext = new GlobalCoachModelContext(null, null, null, null, false);
            var contextWindow = new GlobalCoachContextWindowDto(Guid.NewGuid(), [], pendingState);

            var decision = await router.RouteAsync(newMessage, snapshot, modelContext, contextWindow);

            Assert.NotEqual(GlobalCoachIntent.ProgressQuery, decision.Intent);
            Assert.Null(decision.ExerciseMention);
        }

        [Fact]
        public async Task ProgressFlow_ContextualVariantReply_ConBarra_ResolvesWithinPendingDisambiguationOptions()
        {
            var catalog = CreateCatalog();
            var convService = new InMemoryConversationService();
            var conv = await convService.CreateConversationAsync();
            var modelProvider = new FakeModelProvider(
                classifyResult: new GlobalCoachClassificationResult(
                    GlobalCoachIntent.ProgressQuery, null, null, null, false, null, false),
                replyAnswer: "En Press banca con barra venís cumpliendo el objetivo.");

            var orchestrator = CreateOrchestrator(
                convService,
                CreateSnapshotWithRoutine(catalog),
                catalog,
                modelProvider,
                new FakeSender(validExposureCount: 3),
                CreateRoutineDetail(catalog));

            // Turn 1 -> asks exercise
            var turn1 = await orchestrator.SendTurnAsync(conv.ConversationId, "t-1", "¿Cómo vengo progresando?");
            Assert.Equal("select_exercise", turn1.Clarification!.Code);

            // Turn 2 -> "Pecho plano" -> Ambiguous ["Press banca con barra", "Press banca con mancuernas"]
            var turn2 = await orchestrator.SendTurnAsync(conv.ConversationId, "t-2", "Pecho plano");
            Assert.Equal("select_exercise", turn2.Clarification!.Code);
            Assert.Contains("Press banca con barra", turn2.Clarification.Options);
            Assert.Contains("Press banca con mancuernas", turn2.Clarification.Options);

            // Simulate reload: verify state persisted PendingExerciseOptions and survives serialization
            var persisted = await convService.GetConversationAsync(conv.ConversationId);
            var serialized = GlobalCoachStructuredState.SerializeAndValidate(persisted!.StructuredState, 2048);
            var reloadedState = GlobalCoachStructuredState.DeserializeSafe(serialized);
            Assert.NotNull(reloadedState?.PendingExerciseOptions);
            Assert.Contains("Press banca con barra", reloadedState!.PendingExerciseOptions!);

            // Turn 3 -> short contextual reply "Con barra" resolves to Press banca con barra
            // even though catalog also has "Sentadilla con barra" and "Remo con barra"
            var turn3 = await orchestrator.SendTurnAsync(conv.ConversationId, "t-3", "Con barra");
            Assert.Null(turn3.Clarification);
            Assert.Equal("exercise_progress", turn3.StructuredContent!.Kind);
            Assert.Equal("Press banca con barra", turn3.StructuredContent.Title);
        }

        [Fact]
        public async Task EntityResolver_SimilarExerciseNames_NeverGuessesWhenAmbiguous()
        {
            var catalog = new[]
            {
                CreateExercise("Press banca con barra"),
                CreateExercise("Press banca con mancuernas"),
                CreateExercise("Press inclinado con barra"),
                CreateExercise("Press inclinado con mancuernas"),
                CreateExercise("Remo con barra"),
                CreateExercise("Remo con mancuerna"),
            };

            var snapshot = CreateSnapshotWithRoutine(catalog);
            var resolver = new GlobalCoachEntityResolver(
                new FakeExerciseRepository(catalog),
                new FakeContextBuilder(snapshot, null));

            var pressInclinado = await resolver.ResolveExerciseAsync("Pecho inclinado", snapshot, null);
            Assert.Equal(EntityResolutionStatus.Ambiguous, pressInclinado.Status);
            Assert.Contains("Press inclinado con barra", pressInclinado.AmbiguousOptions);
            Assert.Contains("Press inclinado con mancuernas", pressInclinado.AmbiguousOptions);

            var remo = await resolver.ResolveExerciseAsync("Remo", snapshot, null);
            Assert.Equal(EntityResolutionStatus.Ambiguous, remo.Status);
            Assert.Contains("Remo con barra", remo.AmbiguousOptions);
            Assert.Contains("Remo con mancuerna", remo.AmbiguousOptions);
        }

        [Fact]
        public async Task IntentRouter_FollowUp_YLaUltimaVez_DelegatesToClassifierInsteadOfTrappingClarification()
        {
            var modelProvider = new FakeModelProvider(
                classifyResult: new GlobalCoachClassificationResult(
                    GlobalCoachIntent.PostSessionReview, null, null, null, false, null, false));
            var router = new GlobalCoachIntentRouter(modelProvider);
            var pendingState = new GlobalCoachStructuredState(
                ActiveIntent: nameof(GlobalCoachIntent.ProgressQuery),
                PendingClarificationCode: "select_exercise");
            var snapshot = CreateSnapshotWithRoutine(CreateCatalog());
            var modelContext = new GlobalCoachModelContext(null, null, null, null, false);
            var contextWindow = new GlobalCoachContextWindowDto(Guid.NewGuid(), [], pendingState);

            var decision = await router.RouteAsync("¿Y la última vez?", snapshot, modelContext, contextWindow);

            Assert.Equal(1, modelProvider.ClassifyCalls);
            Assert.Null(decision.ExerciseMention);
        }

        [Theory]
        [InlineData("PressBanca con barra", "Press banca con barra")]
        [InlineData("PechoPlano con barra", "Press banca con barra")]
        [InlineData("Press banca con barra", "Press banca con barra")]
        [InlineData("Pecho plano con mancuernas", "Press banca con mancuernas")]
        public async Task EntityResolver_WhisperCompoundJoinsAndVariants_ResolvesToExactCatalogExercise(
            string sttMention,
            string expectedExerciseName)
        {
            var catalog = CreateCatalog();
            var snapshot = CreateSnapshotWithRoutine(catalog);
            var resolver = new GlobalCoachEntityResolver(
                new FakeExerciseRepository(catalog),
                new FakeContextBuilder(snapshot, null));

            var result = await resolver.ResolveExerciseAsync(sttMention, snapshot, null);

            Assert.Equal(EntityResolutionStatus.Resolved, result.Status);
            Assert.Equal(expectedExerciseName, result.ExerciseName);
        }

        [Theory]
        [InlineData("PressBanca")]
        [InlineData("PechoPlano")]
        public async Task EntityResolver_WhisperCompoundJoinsWithoutVariant_RemainsAmbiguousAndNeverGuesses(
            string ambiguousSttMention)
        {
            var catalog = CreateCatalog();
            var snapshot = CreateSnapshotWithRoutine(catalog);
            var resolver = new GlobalCoachEntityResolver(
                new FakeExerciseRepository(catalog),
                new FakeContextBuilder(snapshot, null));

            var result = await resolver.ResolveExerciseAsync(ambiguousSttMention, snapshot, null);

            Assert.Equal(EntityResolutionStatus.Ambiguous, result.Status);
            Assert.Contains("Press banca con barra", result.AmbiguousOptions);
            Assert.Contains("Press banca con mancuernas", result.AmbiguousOptions);
        }

        [Theory]
        [InlineData("Confirmala")]
        [InlineData("Activala")]
        [InlineData("Activá la rutina")]
        [InlineData("Empezá el entrenamiento")]
        [InlineData("Empezá la sesión")]
        [InlineData("Dale, guardala")]
        public void ProposalParameterExtractor_VoiceVerbalConfirmationPhrases_AllBlockedDeterministically(
            string spokenPhrase)
        {
            Assert.True(GlobalCoachProposalParameterExtractor.IsVerbalConfirmationPhrase(spokenPhrase));
        }

        [Theory]
        [InlineData("¿Cuál es mi perfil?")]
        [InlineData("¿Cómo vengo en press banca con barra?")]
        [InlineData("Armame una nueva rutina de 4 días")]
        [InlineData("Preparame otra rutina más liviana")]
        [InlineData("Adaptame el entrenamiento de hoy a 30 minutos")]
        [InlineData("¿Qué significa activar el core?")]
        public void ProposalParameterExtractor_InformativeAndLegitimateGenerationRequests_AreNotBlocked(
            string legitimateMessage)
        {
            Assert.False(GlobalCoachProposalParameterExtractor.IsVerbalConfirmationPhrase(legitimateMessage));
        }

        [Fact]
        public async Task IntentRouter_OtherPendingClarifications_RemainIntact()
        {
            var modelProvider = new FakeModelProvider();
            var router = new GlobalCoachIntentRouter(modelProvider);
            var pendingState = new GlobalCoachStructuredState(
                ActiveIntent: nameof(GlobalCoachIntent.SessionAdaptation),
                PendingClarificationCode: "select_routine_day");
            var snapshot = CreateSnapshotWithRoutine(CreateCatalog());
            var modelContext = new GlobalCoachModelContext(null, null, null, null, false);

            var contextWindow = new GlobalCoachContextWindowDto(Guid.NewGuid(), [], pendingState);

            var decision = await router.RouteAsync("Día 1", snapshot, modelContext, contextWindow);

            Assert.Equal(GlobalCoachIntent.SessionAdaptation, decision.Intent);
            Assert.Equal("Día 1", decision.RoutineDayMention);
            Assert.Equal(0, modelProvider.ClassifyCalls);
        }

        private static IReadOnlyList<Ejercicio> CreateCatalog() =>
        [
            CreateExercise("Press banca con barra"),
            CreateExercise("Press banca con mancuernas"),
            CreateExercise("Press inclinado con mancuernas"),
            CreateExercise("Sentadilla con barra"),
            CreateExercise("Remo con barra")
        ];

        private static Ejercicio CreateExercise(string name) =>
            new() { Id = Guid.NewGuid(), Nombre = name, GrupoMuscularPrincipal = "Pecho", Activo = true };

        private static GlobalCoachSnapshot CreateSnapshotWithRoutine(IReadOnlyList<Ejercicio> catalog)
        {
            var routineId = Guid.NewGuid();
            var dayId = Guid.NewGuid();
            return new GlobalCoachSnapshot(
                NowUtc,
                new GlobalCoachProfileContext(
                    ObjetivoEntrenamiento.GanarMasaMuscular,
                    NivelExperiencia.Intermedio,
                    4,
                    [DiaSemana.Lunes, DiaSemana.Miercoles, DiaSemana.Viernes],
                    60,
                    EntornoEntrenamiento.GimnasioComercial,
                    5),
                new GlobalCoachActiveRoutineContext(
                    routineId,
                    "Upper / Lower",
                    true,
                    1,
                    [new GlobalCoachRoutineDayRef(dayId, 1, "Upper A", DiaSemana.Lunes, 2)],
                    false,
                    false),
                null,
                null,
                new GlobalCoachAvailabilityState(true, true, false, false));
        }

        private static GlobalCoachRoutineDetailContext CreateRoutineDetail(IReadOnlyList<Ejercicio> catalog)
        {
            var routineId = Guid.NewGuid();
            var dayId = Guid.NewGuid();
            var pressBarra = catalog.Single(e => e.Nombre == "Press banca con barra");
            var sentadilla = catalog.Single(e => e.Nombre == "Sentadilla con barra");
            return new GlobalCoachRoutineDetailContext(
                routineId,
                "Upper / Lower",
                true,
                [
                    new GlobalCoachRoutineDayDetailContext(
                        dayId,
                        routineId,
                        1,
                        "Upper A",
                        DiaSemana.Lunes,
                        [
                            new GlobalCoachRoutineExerciseRef(pressBarra.Id, 1, pressBarra.Nombre, 4, 6, 8, 1, 2, 120),
                            new GlobalCoachRoutineExerciseRef(sentadilla.Id, 2, sentadilla.Nombre, 4, 6, 8, 1, 2, 150)
                        ],
                        false)
                ]);
        }

        private static GlobalCoachOrchestrator CreateOrchestrator(
            InMemoryConversationService convService,
            GlobalCoachSnapshot snapshot,
            IReadOnlyList<Ejercicio> exercises,
            FakeModelProvider modelProvider,
            ISender sender,
            GlobalCoachRoutineDetailContext? routineDetail)
        {
            var contextBuilder = new FakeContextBuilder(snapshot, routineDetail);
            var exerciseRepo = new FakeExerciseRepository(exercises);
            var entityResolver = new GlobalCoachEntityResolver(exerciseRepo, contextBuilder);
            var router = new GlobalCoachIntentRouter(modelProvider);
            var dispatcher = new GlobalCoachCapabilityDispatcher(contextBuilder, entityResolver, sender);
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

        private sealed class FakeModelProvider(
            GlobalCoachClassificationResult? classifyResult = null,
            string? replyAnswer = null) : IGlobalCoachModelProvider
        {
            public int ClassifyCalls { get; private set; }
            public int GenerateCalls { get; private set; }

            public Task<GlobalCoachClassificationResult> ClassifyAsync(
                GlobalCoachClassificationRequest request,
                CancellationToken cancellationToken = default)
            {
                ClassifyCalls++;
                return Task.FromResult(classifyResult ?? new GlobalCoachClassificationResult(
                    GlobalCoachIntent.GeneralGuidance, null, null, null, false, null, false));
            }

            public Task<GlobalCoachReplyResult> GenerateReplyAsync(
                GlobalCoachReplyRequest request,
                CancellationToken cancellationToken = default)
            {
                GenerateCalls++;
                return Task.FromResult(new GlobalCoachReplyResult(replyAnswer ?? "Respuesta grounded."));
            }
        }

        private sealed class FakeSender(int validExposureCount) : ISender
        {
            public Task<TResponse> Send<TResponse>(IRequest<TResponse> request, CancellationToken cancellationToken = default)
            {
                if (request is GetCoachProgressQuery q)
                {
                    var dto = validExposureCount > 0
                        ? new CoachProgressDto(
                            q.ExerciseId,
                            new CoachProgressAnalysisDto(
                                ValidExposureCount: validExposureCount,
                                DistinctSessionCount: validExposureCount,
                                ComparableExposureCount: validExposureCount,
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
                                Rationale: $"{validExposureCount} sesiones comparables registradas."))
                        : new CoachProgressDto(
                            q.ExerciseId,
                            new CoachProgressAnalysisDto(
                                ValidExposureCount: 0,
                                DistinctSessionCount: 0,
                                ComparableExposureCount: 0,
                                PrescriptionChanged: false,
                                LoadChanged: false,
                                LatestExposure: null),
                            new CoachProgressRecommendationDto(
                                Decision: "InsufficientData",
                                EvidenceLevel: "Insufficient",
                                ReasonCodes: ["NoValidExposures"]),
                            new CoachProgressExplanationDto(
                                Detection: "Todavía no hay registros suficientes para evaluar este ejercicio.",
                                Recommendation: "Registrá al menos dos sesiones completas para detectar una tendencia.",
                                Rationale: "0 sesiones comparables registradas."));

                    return Task.FromResult((TResponse)(object)dto);
                }

                throw new NotSupportedException($"Unexpected request {request.GetType().Name}.");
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

        private sealed class FakeContextBuilder(
            GlobalCoachSnapshot snapshot,
            GlobalCoachRoutineDetailContext? routineDetail) : IGlobalCoachContextBuilder
        {
            public Task<GlobalCoachSnapshot> BuildBaseSnapshotAsync(CancellationToken cancellationToken = default)
                => Task.FromResult(snapshot);
            public GlobalCoachModelContext BuildModelContext(GlobalCoachSnapshot s)
                => new(null, null, null, null, false);
            public Task<GlobalCoachRoutineDetailContext?> GetRoutineDetailAsync(Guid routineId, CancellationToken cancellationToken = default)
                => Task.FromResult(routineDetail);
            public Task<GlobalCoachRoutineDayDetailContext?> GetRoutineDayDetailAsync(Guid routineDayId, CancellationToken cancellationToken = default)
                => Task.FromResult<GlobalCoachRoutineDayDetailContext?>(null);
            public Task<GlobalCoachEquipmentContext> GetUserEquipmentAsync(CancellationToken cancellationToken = default)
                => Task.FromResult(new GlobalCoachEquipmentContext([], 0, false));
            public Task<GlobalCoachExerciseExposuresContext?> GetRecentExerciseExposuresAsync(Guid exerciseId, CancellationToken cancellationToken = default)
                => Task.FromResult<GlobalCoachExerciseExposuresContext?>(null);
            public Task<GlobalCoachRecentHistoryContext> GetRecentCompletedSessionsAsync(int? maxSessions = null, CancellationToken cancellationToken = default)
                => Task.FromResult(new GlobalCoachRecentHistoryContext([], 5));
            public Task<GlobalCoachCompletedSessionContext?> GetCompletedSessionReferenceAsync(Guid sessionId, CancellationToken cancellationToken = default)
                => Task.FromResult<GlobalCoachCompletedSessionContext?>(null);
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
                => Task.FromResult(new FailGlobalCoachTurnResult(FailGlobalCoachTurnOutcome.Failed, null));

            public Task<bool> DeleteConversationAsync(Guid conversationId, CancellationToken cancellationToken = default)
                => Task.FromResult(_states.Remove(conversationId));

            public Task<PurgeExpiredConversationsResult> PurgeExpiredConversationsAsync(DateTime? asOfUtc = null, CancellationToken cancellationToken = default)
                => Task.FromResult(new PurgeExpiredConversationsResult(0, NowUtc));
        }
    }
}
