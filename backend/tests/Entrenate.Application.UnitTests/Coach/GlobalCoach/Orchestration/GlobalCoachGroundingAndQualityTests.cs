using Entrenate.Application.Coach.GlobalCoach.Context;
using Entrenate.Application.Coach.GlobalCoach.Model;
using Entrenate.Application.Coach.GlobalCoach.Orchestration;
using Entrenate.Application.Coach.GlobalCoach.Persistence;
using Entrenate.Application.Coach.Progress.Analysis;
using Entrenate.Application.Coach.Progress.DTOs;
using Entrenate.Application.Common.Exceptions;
using Entrenate.Application.Common.Interfaces;
using Entrenate.Domain.Entidades;
using Entrenate.Domain.Enums;
using MediatR;
using Microsoft.Extensions.Options;
using Xunit;

namespace Entrenate.Application.UnitTests.Coach.GlobalCoach.Orchestration
{
    public sealed class GlobalCoachGroundingAndQualityTests
    {
        private static readonly DateTime NowUtc = new(2026, 12, 3, 12, 0, 0, DateTimeKind.Utc);

        [Fact]
        public void ProgressGrounding_FullCoverageWithRir0_ReportsRir0AndSeparatesEffortFromPoorPerformance()
        {
            var exId = Guid.NewGuid();
            var expId = Guid.NewGuid();
            var progress = BuildProgress(exId, expId, comparableCount: 0, rirCoverage: 1m, minRir: 3, maxRir: 4);
            var exposures = BuildExposureContext(exId, expId, plannedSets: 2, minRir: 3, maxRir: 4, rirs: [0, 0]);

            var bundle = GlobalCoachProgressGrounding.Build("Press banca con barra", progress, exposures);

            Assert.Equal(GlobalCoachRirDataAvailability.CompleteWithValues, bundle.Rir.DataAvailability);
            Assert.Equal(GlobalCoachEffortVsTarget.HarderThanTarget, bundle.Rir.EffortVsTarget);
            Assert.True(bundle.Rir.HasNearFailureSet);
            Assert.Contains("RIR 0", bundle.DeterministicEffortAnswer);
            Assert.Contains("no implica por sí mismo bajo rendimiento", bundle.DeterministicEffortAnswer);
            Assert.Contains("no tengo suficientes entrenamientos comparables", bundle.DeterministicEffortAnswer);
        }

        [Fact]
        public void ProgressGrounding_FullCoverageWithRir4_ReportsEasierThanTargetAndNeverNearFailure()
        {
            var exId = Guid.NewGuid();
            var expId = Guid.NewGuid();
            var progress = BuildProgress(exId, expId, comparableCount: 1, rirCoverage: 1m, minRir: 1, maxRir: 2);
            var exposures = BuildExposureContext(exId, expId, plannedSets: 2, minRir: 1, maxRir: 2, rirs: [4, 4]);

            var bundle = GlobalCoachProgressGrounding.Build("Press banca con barra", progress, exposures);

            Assert.Equal(GlobalCoachRirDataAvailability.CompleteWithValues, bundle.Rir.DataAvailability);
            Assert.Equal(GlobalCoachEffortVsTarget.EasierThanTarget, bundle.Rir.EffortVsTarget);
            Assert.False(bundle.Rir.HasNearFailureSet);
            Assert.False(bundle.Expectations.CanClaimNearFailure);
            Assert.Contains("RIR 4", bundle.DeterministicEffortAnswer);
            Assert.Contains("más margen", bundle.DeterministicEffortAnswer);
            Assert.DoesNotContain("RIR 0", bundle.DeterministicEffortAnswer);
        }

        [Fact]
        public void ProgressGrounding_PartialCoverage_AvoidsFullEffortConclusion()
        {
            var exId = Guid.NewGuid();
            var expId = Guid.NewGuid();
            var progress = BuildProgress(exId, expId, comparableCount: 1, rirCoverage: 0.33m, minRir: 1, maxRir: 2, completedSets: 3);
            var exposures = BuildExposureContext(exId, expId, plannedSets: 3, minRir: 1, maxRir: 2, rirs: [2, null, null]);

            var bundle = GlobalCoachProgressGrounding.Build("Remo con barra", progress, exposures);

            Assert.Equal(GlobalCoachRirDataAvailability.Partial, bundle.Rir.DataAvailability);
            Assert.Contains("1 de 3 series", bundle.DeterministicEffortAnswer);
            Assert.Contains("no alcanza para sacar una conclusión completa", bundle.DeterministicEffortAnswer);
        }

        [Fact]
        public void ProgressGrounding_NoRirRecorded_StatesMissingDataWithoutInference()
        {
            var exId = Guid.NewGuid();
            var expId = Guid.NewGuid();
            var progress = BuildProgress(exId, expId, comparableCount: 1, rirCoverage: 0m, minRir: 1, maxRir: 2);
            var exposures = BuildExposureContext(exId, expId, plannedSets: 2, minRir: 1, maxRir: 2, rirs: [null, null]);

            var bundle = GlobalCoachProgressGrounding.Build("Sentadilla con barra", progress, exposures);

            Assert.Equal(GlobalCoachRirDataAvailability.None, bundle.Rir.DataAvailability);
            Assert.False(bundle.Expectations.HasIndividualRirValues);
            Assert.Contains("no registraste valores de RIR", bundle.DeterministicEffortAnswer);
            Assert.DoesNotContain("RIR 0", bundle.DeterministicEffortAnswer);
        }

        [Fact]
        public void ProgressGrounding_FullCoverageWithoutIndividualValues_NeverInfersIntensityOrTarget()
        {
            var exId = Guid.NewGuid();
            var expId = Guid.NewGuid();
            var progress = BuildProgress(exId, expId, comparableCount: 0, rirCoverage: 1m, minRir: 1, maxRir: 2);

            // exposures = null simulates only CoachProgressDto coverage available
            var bundle = GlobalCoachProgressGrounding.Build("Press banca con barra", progress, exposures: null);

            Assert.Equal(GlobalCoachRirDataAvailability.CompleteWithoutValues, bundle.Rir.DataAvailability);
            Assert.False(bundle.Expectations.HasIndividualRirValues);
            Assert.False(bundle.Expectations.CanClaimNearFailure);
            Assert.False(bundle.Expectations.CanClaimOnTargetEffort);
            Assert.Contains("el RIR fue registrado en todas las series evaluadas", bundle.DeterministicEffortAnswer);
            Assert.Contains("no tengo disponibles los valores individuales", bundle.DeterministicEffortAnswer);
            Assert.DoesNotContain("RIR 0", bundle.DeterministicEffortAnswer);
        }

        [Fact]
        public void ProgressGrounding_MissingTargetRir_ReportsValuesWithoutTargetComparison()
        {
            var exId = Guid.NewGuid();
            var expId = Guid.NewGuid();
            var progress = BuildProgress(exId, expId, comparableCount: 1, rirCoverage: 1m, minRir: -1, maxRir: -1);
            var exposures = BuildExposureContext(exId, expId, plannedSets: 2, minRir: -1, maxRir: -1, rirs: [2, 2]);

            var bundle = GlobalCoachProgressGrounding.Build("Press militar", progress, exposures);

            Assert.False(bundle.Expectations.HasTargetRir);
            Assert.Equal(GlobalCoachEffortVsTarget.UnknownNoTarget, bundle.Rir.EffortVsTarget);
            Assert.Contains("RIR 2", bundle.DeterministicEffortAnswer);
            Assert.Contains("no tengo un RIR objetivo configurado", bundle.DeterministicEffortAnswer);
        }

        [Fact]
        public void ProgressGrounding_OnTargetVsMixedEffort_ClassifiesAccurately()
        {
            var exId = Guid.NewGuid();
            var expId = Guid.NewGuid();

            var onTargetProgress = BuildProgress(exId, expId, comparableCount: 2, rirCoverage: 1m, minRir: 1, maxRir: 2);
            var onTargetExposures = BuildExposureContext(exId, expId, plannedSets: 2, minRir: 1, maxRir: 2, rirs: [1, 2]);
            var onTargetBundle = GlobalCoachProgressGrounding.Build("Press militar", onTargetProgress, onTargetExposures);

            Assert.Equal(GlobalCoachEffortVsTarget.OnTarget, onTargetBundle.Rir.EffortVsTarget);
            Assert.True(onTargetBundle.Expectations.CanClaimOnTargetEffort);
            Assert.Contains("dentro de tu objetivo", onTargetBundle.DeterministicEffortAnswer);

            var mixedExposures = BuildExposureContext(exId, expId, plannedSets: 2, minRir: 1, maxRir: 2, rirs: [0, 4]);
            var mixedBundle = GlobalCoachProgressGrounding.Build("Press militar", onTargetProgress, mixedExposures);

            Assert.Equal(GlobalCoachEffortVsTarget.Mixed, mixedBundle.Rir.EffortVsTarget);
            Assert.False(mixedBundle.Expectations.CanClaimOnTargetEffort);
            Assert.Contains("variación de esfuerzo entre series", mixedBundle.DeterministicEffortAnswer);
        }

        [Theory]
        [InlineData("La última exposición muestra una cobertura de esfuerzo del 100 %, lo que indica que entrenaste hasta el límite esperado (RIR cercano a 0).")]
        [InlineData("Tu esfuerzo estuvo dentro del objetivo y el esfuerzo viene estable entre sesiones.")]
        [InlineData("Claramente estás mejorando tu rendimiento semana a semana.")]
        [InlineData("Dejar RIR 2 te da un margen de seguridad para evitar lesiones.")]
        public async Task ResponseComposer_ContradictoryOrHallucinatedLlmReply_FallsBackToDeterministicAnswer(string hallucinatedReply)
        {
            var exId = Guid.NewGuid();
            var expId = Guid.NewGuid();
            var progress = BuildProgress(exId, expId, comparableCount: 0, rirCoverage: 1m, minRir: 1, maxRir: 2);
            var exposures = BuildExposureContext(exId, expId, plannedSets: 2, minRir: 1, maxRir: 2, rirs: [4, 4]);
            var bundle = GlobalCoachProgressGrounding.Build("Press banca con barra", progress, exposures);

            var composer = new GlobalCoachResponseComposer(
                new FixedReplyModelProvider(hallucinatedReply),
                Options.Create(new GlobalCoachPersistenceOptions()));

            var capabilityResult = new GlobalCoachCapabilityExecutionResult(
                DeterministicFallbackAnswer: bundle.DeterministicProgressFallback,
                SkipLlmComposer: false,
                GroundedFacts: bundle.GroundedFactsForModel,
                StructuredContent: null,
                Clarification: null,
                Handoff: null,
                UpdatedState: new GlobalCoachStructuredState(ActiveIntent: nameof(GlobalCoachIntent.ProgressQuery)),
                GroundingExpectations: bundle.Expectations);

            var finalAnswer = await composer.ComposeAsync(
                capabilityResult,
                "¿Cómo vengo en press banca?",
                new GlobalCoachContextWindowDto(Guid.NewGuid(), [], null));

            Assert.Equal(bundle.DeterministicProgressFallback, finalAnswer);
        }

        [Fact]
        public async Task TrainingProfile_AnswersProportionatelyToSpecificQuestionsWhilePreservingStructuredContent()
        {
            var snapshot = CreateSnapshot();
            var dispatcher = new GlobalCoachCapabilityDispatcher(
                new StubContextBuilder(snapshot),
                new GlobalCoachEntityResolver(new StubExerciseRepository([]), new StubContextBuilder(snapshot)),
                new StubSender());

            var goalRes = await dispatcher.ExecuteAsync(
                Guid.NewGuid(),
                Guid.NewGuid(),
                new GlobalCoachRoutingDecision(GlobalCoachIntent.TrainingProfileQuery, null, null, null, false, null, true),
                "¿Cuál es mi objetivo actual?",
                snapshot,
                new GlobalCoachModelContext(null, null, null, null, false),
                null);

            Assert.Equal("Tu objetivo actual es ganar masa muscular.", goalRes.DeterministicFallbackAnswer);
            Assert.NotNull(goalRes.StructuredContent);
            Assert.Equal("training_profile", goalRes.StructuredContent!.Kind);

            var daysRes = await dispatcher.ExecuteAsync(
                Guid.NewGuid(),
                Guid.NewGuid(),
                new GlobalCoachRoutingDecision(GlobalCoachIntent.TrainingProfileQuery, null, null, null, false, null, true),
                "¿Cuántos días entreno por semana?",
                snapshot,
                new GlobalCoachModelContext(null, null, null, null, false),
                null);

            Assert.Equal("Tenés configurados 4 días de entrenamiento por semana: lunes, martes, jueves y viernes.", daysRes.DeterministicFallbackAnswer);
            Assert.NotNull(daysRes.StructuredContent);
            Assert.NotEqual(goalRes.DeterministicFallbackAnswer, daysRes.DeterministicFallbackAnswer);
        }

        [Theory]
        [InlineData("¿Es necesario aumentar el peso en todos los entrenamientos?")]
        [InlineData("¿Tengo que subir el peso todas las semanas?")]
        [InlineData("¿Qué es la sobrecarga progresiva?")]
        [InlineData("¿Siempre tengo que entrenar al fallo?")]
        [InlineData("¿Cómo sé cuándo aumentar el peso?")]
        [InlineData("¿Qué diferencia hay entre fuerza e hipertrofia?")]
        [InlineData("¿Qué diferencia hay entre esfuerzo y rendimiento?")]
        public async Task IntentRouter_ConceptualTrainingQuestions_RouteToGeneralGuidanceEvenWithPriorProgressContext(string question)
        {
            var router = new GlobalCoachIntentRouter(new FixedReplyModelProvider("unused"));
            var snapshot = CreateSnapshot();
            var priorProgressState = new GlobalCoachStructuredState(
                ActiveIntent: nameof(GlobalCoachIntent.ProgressQuery),
                SelectedExerciseId: Guid.NewGuid());

            var decision = await router.RouteAsync(
                question,
                snapshot,
                new GlobalCoachModelContext(null, null, null, null, false),
                new GlobalCoachContextWindowDto(Guid.NewGuid(), [], priorProgressState));

            Assert.Equal(GlobalCoachIntent.GeneralGuidance, decision.Intent);
        }

        [Fact]
        public async Task IntentRouter_PersonalFollowUpInMyCase_UsesRememberedProgressContext()
        {
            var router = new GlobalCoachIntentRouter(new FixedReplyModelProvider("unused"));
            var snapshot = CreateSnapshot();
            var priorProgressState = new GlobalCoachStructuredState(
                ActiveIntent: nameof(GlobalCoachIntent.ProgressQuery),
                SelectedExerciseId: Guid.NewGuid());

            var decision = await router.RouteAsync(
                "¿Y en mi caso?",
                snapshot,
                new GlobalCoachModelContext(null, null, null, null, false),
                new GlobalCoachContextWindowDto(Guid.NewGuid(), [], priorProgressState));

            Assert.Equal(GlobalCoachIntent.ProgressQuery, decision.Intent);
        }

        [Fact]
        public async Task EntityResolver_AmbiguousMention_PrioritizesActiveRoutineAndContextExercisesFirst()
        {
            var bench = new Ejercicio { Id = Guid.NewGuid(), Nombre = "Press banca con barra", GrupoMuscularPrincipal = "Pecho", Activo = true };
            var ohp = new Ejercicio { Id = Guid.NewGuid(), Nombre = "Press militar", GrupoMuscularPrincipal = "Hombros", Activo = true };
            var incline = new Ejercicio { Id = Guid.NewGuid(), Nombre = "Press inclinado con mancuernas", GrupoMuscularPrincipal = "Pecho", Activo = true };
            var french = new Ejercicio { Id = Guid.NewGuid(), Nombre = "Press francés con barra EZ", GrupoMuscularPrincipal = "Tríceps", Activo = true };
            var dbBench = new Ejercicio { Id = Guid.NewGuid(), Nombre = "Press banca con mancuernas", GrupoMuscularPrincipal = "Pecho", Activo = true };

            var snapshot = CreateSnapshot();
            var routineDetail = new GlobalCoachRoutineDetailContext(
                snapshot.ActiveRoutine!.RoutineId,
                snapshot.ActiveRoutine.Name,
                true,
                [
                    new GlobalCoachRoutineDayDetailContext(
                        snapshot.ActiveRoutine.Days[0].RoutineDayId,
                        snapshot.ActiveRoutine.RoutineId,
                        1,
                        "Empuje A",
                        DiaSemana.Lunes,
                        [
                            new GlobalCoachRoutineExerciseRef(bench.Id, 1, bench.Nombre, 3, 6, 12, 1, 2, 120),
                            new GlobalCoachRoutineExerciseRef(ohp.Id, 2, ohp.Nombre, 3, 8, 12, 1, 2, 90),
                            new GlobalCoachRoutineExerciseRef(incline.Id, 3, incline.Nombre, 3, 8, 12, 1, 2, 90)
                        ],
                        false)
                ]);

            var resolver = new GlobalCoachEntityResolver(
                new StubExerciseRepository([french, dbBench, bench, incline, ohp]),
                new StubContextBuilder(snapshot, routineDetail));

            var result = await resolver.ResolveExerciseAsync("press", snapshot, structuredState: null);

            Assert.Equal(EntityResolutionStatus.Ambiguous, result.Status);
            Assert.Equal(4, result.AmbiguousOptions.Count);
            // Active routine exercises must come first!
            Assert.Contains(bench.Nombre, result.AmbiguousOptions.Take(3));
            Assert.Contains(incline.Nombre, result.AmbiguousOptions.Take(3));
            Assert.Contains(ohp.Nombre, result.AmbiguousOptions.Take(3));
        }

        [Fact]
        public async Task EntityResolver_StaleDeletedExerciseReference_FallsBackToNotFound()
        {
            var snapshot = CreateSnapshot();
            var resolver = new GlobalCoachEntityResolver(
                new StubExerciseRepository([]),
                new StubContextBuilder(snapshot));

            var result = await resolver.ResolveExerciseAsync(
                mention: null,
                snapshot,
                new GlobalCoachStructuredState(SelectedExerciseId: Guid.NewGuid()));

            Assert.Equal(EntityResolutionStatus.NotFound, result.Status);
        }

        [Fact]
        public async Task Orchestrator_SupersededTurn_ThrowsConflict()
        {
            var convService = new ControlledConversationService(BeginGlobalCoachTurnOutcome.SupersededTurn);
            var orchestrator = CreateOrchestrator(convService, new FixedReplyModelProvider("ok"));

            await Assert.ThrowsAsync<ConflictException>(() =>
                orchestrator.SendTurnAsync(Guid.NewGuid(), "turn-old", "Hola"));
        }

        [Fact]
        public async Task Orchestrator_LateResultAttemptMismatch_ThrowsConflictWithoutOverwriting()
        {
            var convService = new ControlledConversationService(
                BeginGlobalCoachTurnOutcome.Reserved,
                CompleteGlobalCoachTurnOutcome.StaleAttempt);
            var orchestrator = CreateOrchestrator(convService, new FixedReplyModelProvider("ok"));

            await Assert.ThrowsAsync<ConflictException>(() =>
                orchestrator.SendTurnAsync(Guid.NewGuid(), "turn-late", "¿Cuál es mi objetivo actual?"));
        }

        [Fact]
        public async Task Orchestrator_ClientCancellation_MarksTurnCancelledAndRethrows()
        {
            var convService = new ControlledConversationService(BeginGlobalCoachTurnOutcome.Reserved);
            var orchestrator = CreateOrchestrator(convService, new CancellingModelProvider());
            using var cts = new CancellationTokenSource();
            cts.Cancel();

            await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
                orchestrator.SendTurnAsync(Guid.NewGuid(), "turn-cancel", "¿Qué significa RIR?", cts.Token));

            Assert.Equal("ClientCancelled", convService.LastFailedCode);
        }

        [Fact]
        public async Task Orchestrator_ProviderTimeout_MarksTurnTimeoutAndThrowsAiProviderException()
        {
            var convService = new ControlledConversationService(BeginGlobalCoachTurnOutcome.Reserved);
            var orchestrator = CreateOrchestrator(convService, new SlowModelProvider(), budgetSeconds: 1);

            var ex = await Assert.ThrowsAsync<AiProviderException>(() =>
                orchestrator.SendTurnAsync(Guid.NewGuid(), "turn-timeout", "¿Qué significa RIR?"));

            Assert.Equal(AiProviderFailure.Timeout, ex.Failure);
            Assert.Equal("TurnBudgetExceeded", convService.LastFailedCode);
        }

        private static GlobalCoachOrchestrator CreateOrchestrator(
            IGlobalCoachConversationService convService,
            IGlobalCoachModelProvider modelProvider,
            int budgetSeconds = 10)
        {
            var snapshot = CreateSnapshot();
            var contextBuilder = new StubContextBuilder(snapshot);
            var resolver = new GlobalCoachEntityResolver(new StubExerciseRepository([]), contextBuilder);
            var router = new GlobalCoachIntentRouter(modelProvider);
            var dispatcher = new GlobalCoachCapabilityDispatcher(contextBuilder, resolver, new StubSender());
            var composer = new GlobalCoachResponseComposer(modelProvider, Options.Create(new GlobalCoachPersistenceOptions()));

            return new GlobalCoachOrchestrator(
                convService,
                contextBuilder,
                router,
                dispatcher,
                composer,
                Options.Create(new GlobalCoachModelOptions { TotalTurnBudgetSeconds = budgetSeconds }));
        }

        private static GlobalCoachSnapshot CreateSnapshot()
        {
            var routineId = Guid.NewGuid();
            var dayId = Guid.NewGuid();
            return new GlobalCoachSnapshot(
                NowUtc,
                new GlobalCoachProfileContext(
                    ObjetivoEntrenamiento.GanarMasaMuscular,
                    NivelExperiencia.Intermedio,
                    4,
                    [DiaSemana.Lunes, DiaSemana.Martes, DiaSemana.Jueves, DiaSemana.Viernes],
                    60,
                    EntornoEntrenamiento.GimnasioComercial,
                    4),
                new GlobalCoachActiveRoutineContext(
                    routineId,
                    "Hipertrofia Upper / Lower",
                    true,
                    1,
                    [new GlobalCoachRoutineDayRef(dayId, 1, "Empuje A", DiaSemana.Lunes, 3)],
                    false,
                    false),
                null,
                null,
                new GlobalCoachAvailabilityState(true, true, false, false));
        }

        private static CoachProgressDto BuildProgress(
            Guid exerciseId,
            Guid exposureId,
            int comparableCount,
            decimal? rirCoverage,
            int minRir,
            int maxRir,
            int completedSets = 2)
        {
            CoachProgressPrescriptionDto? prescription = minRir >= 0 && maxRir >= minRir
                ? new CoachProgressPrescriptionDto(completedSets, 6, 12, minRir, maxRir, 120)
                : null;

            return new CoachProgressDto(
                exerciseId,
                new CoachProgressAnalysisDto(
                    ValidExposureCount: Math.Max(1, comparableCount),
                    DistinctSessionCount: Math.Max(1, comparableCount),
                    ComparableExposureCount: comparableCount,
                    PrescriptionChanged: false,
                    LoadChanged: comparableCount == 0,
                    LatestExposure: new CoachProgressLatestExposureDto(
                        ExerciseSessionId: exposureId,
                        SessionId: Guid.NewGuid(),
                        StartedAt: NowUtc.AddDays(-1),
                        IsComplete: true,
                        CompletedPlannedSetCount: completedSets,
                        MissingPlannedSetCount: 0,
                        ExtraSetCount: 0,
                        LoadClassification: comparableCount == 0 ? "VariableLoad" : "StableLoad",
                        ReferenceLoad: comparableCount == 0 ? null : 80m,
                        RirCoverage: rirCoverage,
                        IsTopMastery: false,
                        IsOverloaded: false,
                        Prescription: prescription!)),
                new CoachProgressRecommendationDto("ReviewPerformance", comparableCount >= 2 ? "Sufficient" : "Low", []),
                new CoachProgressExplanationDto(
                    "Las cargas variaron dentro de las exposiciones recientes.",
                    "Revisá el rendimiento antes de modificar la carga o las repeticiones.",
                    "Sin una carga estable de referencia, las exposiciones no son comparables."));
        }

        private static GlobalCoachExerciseExposuresContext BuildExposureContext(
            Guid exerciseId,
            Guid exposureId,
            int plannedSets,
            int minRir,
            int maxRir,
            int?[] rirs)
        {
            var sets = rirs
                .Select((r, i) => new ProgressCompletedSet(i + 1, 80m, 10, r))
                .ToArray();

            var exposure = new ProgressExposure(
                exposureId,
                Guid.NewGuid(),
                exerciseId,
                NowUtc.AddDays(-1),
                new ProgressPrescriptionSnapshot(plannedSets, 6, 12, minRir, maxRir, 120),
                sets);

            return new GlobalCoachExerciseExposuresContext(exerciseId, "Ejercicio", [exposure]);
        }

        private sealed class FixedReplyModelProvider(string reply) : IGlobalCoachModelProvider
        {
            public Task<GlobalCoachClassificationResult> ClassifyAsync(GlobalCoachClassificationRequest request, CancellationToken cancellationToken = default)
                => Task.FromResult(new GlobalCoachClassificationResult(GlobalCoachIntent.GeneralGuidance, null, null, null, false, null, false));
            public Task<GlobalCoachReplyResult> GenerateReplyAsync(GlobalCoachReplyRequest request, CancellationToken cancellationToken = default)
                => Task.FromResult(new GlobalCoachReplyResult(reply));
        }

        private sealed class CancellingModelProvider : IGlobalCoachModelProvider
        {
            public Task<GlobalCoachClassificationResult> ClassifyAsync(GlobalCoachClassificationRequest request, CancellationToken cancellationToken = default)
            {
                cancellationToken.ThrowIfCancellationRequested();
                return Task.FromResult(new GlobalCoachClassificationResult(GlobalCoachIntent.GeneralGuidance, null, null, null, false, null, false));
            }

            public Task<GlobalCoachReplyResult> GenerateReplyAsync(GlobalCoachReplyRequest request, CancellationToken cancellationToken = default)
            {
                cancellationToken.ThrowIfCancellationRequested();
                return Task.FromResult(new GlobalCoachReplyResult("ok"));
            }
        }

        private sealed class SlowModelProvider : IGlobalCoachModelProvider
        {
            public Task<GlobalCoachClassificationResult> ClassifyAsync(GlobalCoachClassificationRequest request, CancellationToken cancellationToken = default)
                => Task.FromResult(new GlobalCoachClassificationResult(GlobalCoachIntent.GeneralGuidance, null, null, null, false, null, false));

            public async Task<GlobalCoachReplyResult> GenerateReplyAsync(GlobalCoachReplyRequest request, CancellationToken cancellationToken = default)
            {
                await Task.Delay(TimeSpan.FromSeconds(10), cancellationToken);
                return new GlobalCoachReplyResult("late");
            }
        }

        private sealed class StubExerciseRepository(IReadOnlyList<Ejercicio> items) : IExerciseRepository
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

        private sealed class StubContextBuilder(
            GlobalCoachSnapshot snapshot,
            GlobalCoachRoutineDetailContext? routineDetail = null) : IGlobalCoachContextBuilder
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

        private sealed class StubSender : ISender
        {
            public Task<TResponse> Send<TResponse>(IRequest<TResponse> request, CancellationToken cancellationToken = default)
                => throw new NotSupportedException();
            public Task Send<TRequest>(TRequest request, CancellationToken cancellationToken = default) where TRequest : IRequest
                => throw new NotSupportedException();
            public Task<object?> Send(object request, CancellationToken cancellationToken = default)
                => throw new NotSupportedException();
            public IAsyncEnumerable<TResponse> CreateStream<TResponse>(IStreamRequest<TResponse> request, CancellationToken cancellationToken = default)
                => throw new NotSupportedException();
            public IAsyncEnumerable<object?> CreateStream(object request, CancellationToken cancellationToken = default)
                => throw new NotSupportedException();
        }

        private sealed class ControlledConversationService(
            BeginGlobalCoachTurnOutcome beginOutcome,
            CompleteGlobalCoachTurnOutcome completeOutcome = CompleteGlobalCoachTurnOutcome.Completed) : IGlobalCoachConversationService
        {
            public string? LastFailedCode { get; private set; }

            public Task<GlobalCoachConversationSummaryDto> CreateConversationAsync(CancellationToken cancellationToken = default)
                => Task.FromResult(new GlobalCoachConversationSummaryDto(Guid.NewGuid(), NowUtc, NowUtc, 0, null));
            public Task<GlobalCoachConversationSummaryDto?> GetConversationAsync(Guid conversationId, CancellationToken cancellationToken = default)
                => Task.FromResult<GlobalCoachConversationSummaryDto?>(null);
            public Task<IReadOnlyList<GlobalCoachConversationSummaryDto>> ListConversationsAsync(int? maxCount = null, CancellationToken cancellationToken = default)
                => Task.FromResult<IReadOnlyList<GlobalCoachConversationSummaryDto>>([]);
            public Task<GlobalCoachConversationPageDto> ListConversationsPageAsync(int? limit = null, string? cursor = null, CancellationToken cancellationToken = default)
                => Task.FromResult(new GlobalCoachConversationPageDto([], false, null));
            public Task<GlobalCoachTurnPageDto?> GetTurnsPageAsync(Guid conversationId, int? pageSize = null, int? beforeSequence = null, CancellationToken cancellationToken = default)
                => Task.FromResult<GlobalCoachTurnPageDto?>(null);
            public Task<GlobalCoachContextWindowDto?> GetRecentContextWindowAsync(Guid conversationId, CancellationToken cancellationToken = default)
                => Task.FromResult<GlobalCoachContextWindowDto?>(new GlobalCoachContextWindowDto(conversationId, [], null));
            public Task<BeginGlobalCoachTurnResult> BeginTurnAsync(Guid conversationId, string clientTurnId, string userMessage, CancellationToken cancellationToken = default)
            {
                if (beginOutcome != BeginGlobalCoachTurnOutcome.Reserved)
                    return Task.FromResult(new BeginGlobalCoachTurnResult(beginOutcome, null, null));

                var attemptId = Guid.NewGuid();
                var turn = new GlobalCoachTurnDto(Guid.NewGuid(), conversationId, clientTurnId, 1, userMessage, null, EstadoTurnoConversacionalCoach.Procesando, attemptId, null, null, NowUtc, null);
                return Task.FromResult(new BeginGlobalCoachTurnResult(beginOutcome, turn, attemptId));
            }

            public Task<CompleteGlobalCoachTurnResult> CompleteTurnAsync(Guid conversationId, Guid turnId, Guid attemptId, string coachResponse, GlobalCoachStructuredState? updatedStructuredState = null, bool updateStructuredState = false, string? structuredPayloadJson = null, GlobalCoachPendingProposalCommit? pendingProposal = null, CancellationToken cancellationToken = default)
                => Task.FromResult(new CompleteGlobalCoachTurnResult(completeOutcome, null));
            public Task<FailGlobalCoachTurnResult> FailTurnAsync(Guid conversationId, Guid turnId, Guid attemptId, string safeErrorCode, string safeErrorMessage, CancellationToken cancellationToken = default)
            {
                LastFailedCode = safeErrorCode;
                return Task.FromResult(new FailGlobalCoachTurnResult(FailGlobalCoachTurnOutcome.Failed, null));
            }
            public Task<bool> DeleteConversationAsync(Guid conversationId, CancellationToken cancellationToken = default)
                => Task.FromResult(true);
            public Task<PurgeExpiredConversationsResult> PurgeExpiredConversationsAsync(DateTime? asOfUtc = null, CancellationToken cancellationToken = default)
                => Task.FromResult(new PurgeExpiredConversationsResult(0, NowUtc));
        }
    }
}
