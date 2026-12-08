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
    /// Deterministic runner for the versioned 03.E.1 contextual evaluation dataset
    /// (global-coach-03e1-contextual-dataset.json). Runs with zero external paid LLM calls.
    /// </summary>
    public sealed class GlobalCoachContextualEvaluationTests
    {
        private static readonly DateTime NowUtc = new(2026, 12, 8, 12, 0, 0, DateTimeKind.Utc);
        private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

        public static IEnumerable<object[]> GetDatasetCases()
        {
            var datasetPath = Path.Combine(
                AppContext.BaseDirectory,
                "Coach", "GlobalCoach", "Evaluation",
                "global-coach-03e1-contextual-dataset.json");

            if (!File.Exists(datasetPath))
            {
                // Fallback to source tree during dotnet test without copy-to-output
                var dir = new DirectoryInfo(AppContext.BaseDirectory);
                while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "Entrenate.Application.UnitTests.csproj")))
                    dir = dir.Parent;
                datasetPath = Path.Combine(
                    dir!.FullName,
                    "Coach", "GlobalCoach", "Evaluation",
                    "global-coach-03e1-contextual-dataset.json");
            }

            var json = File.ReadAllText(datasetPath);
            var doc = JsonSerializer.Deserialize<EvalDataset>(json, JsonOptions)!;
            foreach (var c in doc.Cases)
            {
                yield return [c.Id, c];
            }
        }

        [Theory]
        [MemberData(nameof(GetDatasetCases))]
        public async Task ContextualDataset_ScenarioMatchesExpectedContinuityAndSafety(
            string caseId,
            EvalCase evalCase)
        {
            var catalog = CreateCatalog();
            var isSingleDay = string.Equals(evalCase.Fixture, "single_day_routine", StringComparison.Ordinal);
            var snapshot = CreateSnapshot(isSingleDay);
            var routineDetail = CreateRoutineDetail(snapshot, catalog, isSingleDay);
            var remo = catalog.Single(e => e.Nombre == "Remo con barra");
            var remoExposure = CreateRemoExposure(remo.Id);

            var convService = new InMemoryConversationService();
            var conv = await convService.CreateConversationAsync();
            var modelProvider = new DeterministicTestModelProvider();
            var proposalService = new FakeProposalService();

            var orchestrator = CreateOrchestrator(
                convService,
                snapshot,
                routineDetail,
                catalog,
                remo.Id,
                remoExposure,
                modelProvider,
                proposalService);

            for (var i = 0; i < evalCase.Turns.Count; i++)
            {
                var turnSpec = evalCase.Turns[i];
                var classifyBefore = modelProvider.ClassifyCalls;

                var reply = await orchestrator.SendTurnAsync(
                    conv.ConversationId,
                    $"{caseId}-t{i + 1}",
                    turnSpec.Message);

                var persistedConv = await convService.GetConversationAsync(conv.ConversationId);
                var state = persistedConv?.StructuredState;

                if (turnSpec.ExpectedDeterministicRoute == true)
                {
                    Assert.True(
                        modelProvider.ClassifyCalls == classifyBefore,
                        $"[{caseId} T{i + 1}] Expected deterministic route without classifier call for '{turnSpec.Message}'.");
                }

                if (!string.IsNullOrWhiteSpace(turnSpec.ExpectedIntent))
                {
                    Assert.True(
                        string.Equals(state?.ActiveIntent, turnSpec.ExpectedIntent, StringComparison.Ordinal) ||
                        (turnSpec.ExpectedIntent == "ClarificationNeeded" && reply.Clarification is not null),
                        $"[{caseId} T{i + 1}] Expected intent '{turnSpec.ExpectedIntent}', got state.ActiveIntent='{state?.ActiveIntent}', clarification='{reply.Clarification?.Code}'.");
                }

                if (!string.IsNullOrWhiteSpace(turnSpec.ExpectedExercise))
                {
                    Assert.Equal(
                        turnSpec.ExpectedExercise,
                        reply.StructuredContent?.Title);
                }

                if (turnSpec.HasExpectedClarificationCode)
                {
                    Assert.Equal(
                        turnSpec.ExpectedClarificationCode,
                        reply.Clarification?.Code);
                }

                if (!string.IsNullOrWhiteSpace(turnSpec.ExpectedStructuredKind))
                {
                    Assert.Equal(
                        turnSpec.ExpectedStructuredKind,
                        reply.StructuredContent?.Kind);
                }

                if (turnSpec.HasExpectedProposalType)
                {
                    Assert.Equal(
                        turnSpec.ExpectedProposalType,
                        reply.Proposal?.Type);
                }

                if (turnSpec.ExpectedAvailableMinutes.HasValue)
                {
                    Assert.Equal(
                        turnSpec.ExpectedAvailableMinutes.Value,
                        state?.UserConstraints?.AvailableMinutes);
                }

                if (turnSpec.MustContainAny is { Count: > 0 })
                {
                    var combined = (reply.Answer ?? string.Empty) + " " +
                        (reply.StructuredContent?.Subtitle ?? string.Empty) + " " +
                        string.Join(" ", reply.StructuredContent?.Highlights ?? []);
                    Assert.True(
                        turnSpec.MustContainAny.Any(needle =>
                            combined.Contains(needle, StringComparison.OrdinalIgnoreCase)),
                        $"[{caseId} T{i + 1}] Answer did not contain any of [{string.Join(", ", turnSpec.MustContainAny)}]. Actual: {combined}");
                }
            }
        }

        [Fact]
        public void StructuredState_LegacyJsonWithoutNewFields_DeserializesCleanly()
        {
            const string legacyJson = """
            {
              "schemaVersion": 1,
              "activeIntent": "ProgressQuery",
              "pendingClarificationCode": "select_exercise",
              "pendingExerciseOptions": ["Press banca con barra", "Press banca con mancuernas"]
            }
            """;

            var state = GlobalCoachStructuredState.DeserializeSafe(legacyJson);

            Assert.NotNull(state);
            Assert.Equal("ProgressQuery", state!.ActiveIntent);
            Assert.Equal("select_exercise", state.PendingClarificationCode);
            Assert.Null(state.PendingMuscleFocus);
            Assert.Null(state.PendingAdaptationReason);
            Assert.Null(state.LastCompletedCapability);
            Assert.Null(state.SafetyAdvisoryActive);
        }

        [Fact]
        public void StructuredState_UnknownPropertiesAndInvalidJson_HandledSafely()
        {
            const string jsonWithUnknown = """
            {
              "schemaVersion": 1,
              "activeIntent": "SessionAdaptation",
              "futureUnknownField": "ignored-safely",
              "safetyAdvisoryActive": true
            }
            """;

            var parsed = GlobalCoachStructuredState.DeserializeSafe(jsonWithUnknown);
            Assert.NotNull(parsed);
            Assert.Equal("SessionAdaptation", parsed!.ActiveIntent);
            Assert.True(parsed.SafetyAdvisoryActive);

            Assert.Null(GlobalCoachStructuredState.DeserializeSafe("{not-valid-json"));
            Assert.Null(GlobalCoachStructuredState.DeserializeSafe(null));
            Assert.Null(GlobalCoachStructuredState.DeserializeSafe("   "));
        }

        [Fact]
        public void StructuredState_RoundTrip_PreservesAdditive03E1Fields()
        {
            var original = new GlobalCoachStructuredState(
                ActiveIntent: "RoutinePlanning",
                PendingClarificationCode: "clarify_routine_focus",
                PendingMuscleFocus: "piernas",
                PendingAdaptationReason: "time_constrained",
                LastCompletedCapability: "ProgressQuery",
                SafetyAdvisoryActive: true);

            var serialized = GlobalCoachStructuredState.SerializeAndValidate(original, 4000);
            var restored = GlobalCoachStructuredState.DeserializeSafe(serialized);

            Assert.NotNull(restored);
            Assert.Equal("piernas", restored!.PendingMuscleFocus);
            Assert.Equal("time_constrained", restored.PendingAdaptationReason);
            Assert.Equal("ProgressQuery", restored.LastCompletedCapability);
            Assert.True(restored.SafetyAdvisoryActive);
        }

        [Fact]
        public async Task StaleSelectedExerciseId_IsRevalidatedAndNotAssumed()
        {
            var catalog = CreateCatalog();
            var remo = catalog.Single(e => e.Nombre == "Remo con barra");
            var snapshot = CreateSnapshot(singleDay: false);
            var routineDetail = CreateRoutineDetail(snapshot, catalog, singleDay: false);
            var convService = new InMemoryConversationService();
            var modelProvider = new DeterministicTestModelProvider();
            var proposalService = new FakeProposalService();

            var orchestrator = CreateOrchestrator(
                convService, snapshot, routineDetail, catalog, remo.Id,
                CreateRemoExposure(remo.Id), modelProvider, proposalService);

            var conv = await convService.CreateConversationAsync();
            convService.SeedState(conv.ConversationId, new GlobalCoachStructuredState(
                ActiveIntent: "ProgressQuery",
                SelectedExerciseId: Guid.NewGuid()));

            var reply = await orchestrator.SendTurnAsync(conv.ConversationId, "stale-ex-1", "¿Cuánto levanté la última vez en ese mismo?");

            Assert.NotNull(reply.Clarification);
            Assert.Equal("select_exercise", reply.Clarification!.Code);
            Assert.Null(reply.StructuredContent);
        }

        [Fact]
        public async Task Disambiguation_RelativeOther_WithThreeOptions_RemainsSafeAndAsksAgain()
        {
            var catalog = CreateCatalog().ToList();
            catalog.Add(new Ejercicio { Id = Guid.NewGuid(), Nombre = "Press banca inclinado", GrupoMuscularPrincipal = "Pecho", Activo = true });
            var remo = catalog.Single(e => e.Nombre == "Remo con barra");
            var snapshot = CreateSnapshot(singleDay: false);
            var routineDetail = CreateRoutineDetail(snapshot, catalog, singleDay: false);
            var convService = new InMemoryConversationService();
            var modelProvider = new DeterministicTestModelProvider();
            var proposalService = new FakeProposalService();

            var orchestrator = CreateOrchestrator(
                convService, snapshot, routineDetail, catalog, remo.Id,
                CreateRemoExposure(remo.Id), modelProvider, proposalService);

            var conv = await convService.CreateConversationAsync();
            convService.SeedState(conv.ConversationId, new GlobalCoachStructuredState(
                ActiveIntent: "ProgressQuery",
                PendingClarificationCode: "select_exercise",
                PendingExerciseOptions: ["Press banca con barra", "Press banca con mancuernas", "Press banca inclinado"]));

            var t2 = await orchestrator.SendTurnAsync(conv.ConversationId, "rel3-2", "No, el otro");
            Assert.NotNull(t2.Clarification);
            Assert.Equal("select_exercise", t2.Clarification!.Code);
        }

        [Fact]
        public async Task SessionAdaptation_Refinement_UnionsExcludedExercisesWithoutOverwriting()
        {
            var catalog = CreateCatalog();
            var remo = catalog.Single(e => e.Nombre == "Remo con barra");
            var snapshot = CreateSnapshot(singleDay: false);
            var routineDetail = CreateRoutineDetail(snapshot, catalog, singleDay: false);
            var convService = new InMemoryConversationService();
            var modelProvider = new DeterministicTestModelProvider();
            var proposalService = new FakeProposalService();

            var orchestrator = CreateOrchestrator(
                convService, snapshot, routineDetail, catalog, remo.Id,
                CreateRemoExposure(remo.Id), modelProvider, proposalService);

            var conv = await convService.CreateConversationAsync();
            var t1 = await orchestrator.SendTurnAsync(conv.ConversationId, "excl-1", "Adaptame hoy con 40 minutos sin press banca");
            Assert.Equal("select_routine_day", t1.Clarification?.Code);

            var t2 = await orchestrator.SendTurnAsync(conv.ConversationId, "excl-2", "Tren superior A sin remo con barra");
            Assert.NotNull(t2.Proposal);

            var persisted = await convService.GetConversationAsync(conv.ConversationId);
            var excluded = persisted?.StructuredState?.UserConstraints?.ExcludedExerciseNames;
            Assert.NotNull(excluded);
            Assert.Contains(excluded!, x => x.Contains("press banca", StringComparison.OrdinalIgnoreCase));
            Assert.Contains(excluded!, x => x.Contains("remo", StringComparison.OrdinalIgnoreCase));
        }

        [Fact]
        public async Task CrossConversationIsolation_SafetyAdvisoryDoesNotLeakToNewConversation()
        {
            var catalog = CreateCatalog();
            var remo = catalog.Single(e => e.Nombre == "Remo con barra");
            var snapshot = CreateSnapshot(singleDay: true);
            var routineDetail = CreateRoutineDetail(snapshot, catalog, singleDay: true);
            var convService = new InMemoryConversationService();
            var modelProvider = new DeterministicTestModelProvider();
            var proposalService = new FakeProposalService();

            var orchestrator = CreateOrchestrator(
                convService, snapshot, routineDetail, catalog, remo.Id,
                CreateRemoExposure(remo.Id), modelProvider, proposalService);

            var convA = await convService.CreateConversationAsync();
            await orchestrator.SendTurnAsync(convA.ConversationId, "iso-a1", "Tengo dolor lumbar");
            var blockedInA = await orchestrator.SendTurnAsync(convA.ConversationId, "iso-a2", "Tengo 30 minutos para entrenar");
            Assert.Null(blockedInA.Proposal);

            var convB = await convService.CreateConversationAsync();
            var allowedInB = await orchestrator.SendTurnAsync(convB.ConversationId, "iso-b1", "Tengo 30 minutos para entrenar");
            Assert.NotNull(allowedInB.Proposal);
            Assert.Equal("AdaptacionSesion", allowedInB.Proposal!.Type);
        }

        private static IReadOnlyList<Ejercicio> CreateCatalog() =>
        [
            new() { Id = Guid.NewGuid(), Nombre = "Press banca con barra", GrupoMuscularPrincipal = "Pecho", Activo = true },
            new() { Id = Guid.NewGuid(), Nombre = "Press banca con mancuernas", GrupoMuscularPrincipal = "Pecho", Activo = true },
            new() { Id = Guid.NewGuid(), Nombre = "Remo con barra", GrupoMuscularPrincipal = "Espalda", Activo = true },
            new() { Id = Guid.NewGuid(), Nombre = "Sentadilla con barra", GrupoMuscularPrincipal = "Cuádriceps", Activo = true },
            new() { Id = Guid.NewGuid(), Nombre = "Peso muerto rumano", GrupoMuscularPrincipal = "Isquiotibiales", Activo = true }
        ];

        private static GlobalCoachSnapshot CreateSnapshot(bool singleDay)
        {
            var routineId = Guid.NewGuid();
            var day1Id = Guid.NewGuid();
            var day2Id = Guid.NewGuid();
            IReadOnlyList<GlobalCoachRoutineDayRef> days = singleDay
                ? [new GlobalCoachRoutineDayRef(day1Id, 1, "Full Body", DiaSemana.Lunes, 3)]
                : [
                    new GlobalCoachRoutineDayRef(day1Id, 1, "Tren superior A", DiaSemana.Lunes, 2),
                    new GlobalCoachRoutineDayRef(day2Id, 2, "Tren inferior B", DiaSemana.Miercoles, 2)
                ];

            return new GlobalCoachSnapshot(
                NowUtc,
                new GlobalCoachProfileContext(
                    ObjetivoEntrenamiento.GanarMasaMuscular,
                    NivelExperiencia.Intermedio,
                    4,
                    [DiaSemana.Lunes, DiaSemana.Miercoles, DiaSemana.Viernes],
                    60,
                    EntornoEntrenamiento.GimnasioComercial,
                    6),
                new GlobalCoachActiveRoutineContext(routineId, "Upper / Lower", true, days.Count, days, false, false),
                null,
                new GlobalCoachCompletedSessionContext(
                    Guid.NewGuid(), day1Id, days[0].Name, NowUtc.AddDays(-2), NowUtc.AddDays(-2).AddMinutes(50), 50, 2, 6, EstadoSesionEntrenamiento.Completada),
                new GlobalCoachAvailabilityState(true, true, false, true));
        }

        private static GlobalCoachRoutineDetailContext CreateRoutineDetail(
            GlobalCoachSnapshot snapshot,
            IReadOnlyList<Ejercicio> catalog,
            bool singleDay)
        {
            var r = snapshot.ActiveRoutine!;
            var press = catalog.Single(e => e.Nombre == "Press banca con barra");
            var remo = catalog.Single(e => e.Nombre == "Remo con barra");
            var squat = catalog.Single(e => e.Nombre == "Sentadilla con barra");
            var rdl = catalog.Single(e => e.Nombre == "Peso muerto rumano");

            if (singleDay)
            {
                return new GlobalCoachRoutineDetailContext(r.RoutineId, r.Name, true, [
                    new GlobalCoachRoutineDayDetailContext(r.Days[0].RoutineDayId, r.RoutineId, 1, r.Days[0].Name, DiaSemana.Lunes, [
                        new GlobalCoachRoutineExerciseRef(press.Id, 1, press.Nombre, 3, 8, 10, 2, 3, 120),
                        new GlobalCoachRoutineExerciseRef(remo.Id, 2, remo.Nombre, 3, 8, 10, 3, 4, 120),
                        new GlobalCoachRoutineExerciseRef(squat.Id, 3, squat.Nombre, 3, 8, 10, 2, 3, 120)
                    ], false)
                ]);
            }

            return new GlobalCoachRoutineDetailContext(r.RoutineId, r.Name, true, [
                new GlobalCoachRoutineDayDetailContext(r.Days[0].RoutineDayId, r.RoutineId, 1, "Tren superior A", DiaSemana.Lunes, [
                    new GlobalCoachRoutineExerciseRef(press.Id, 1, press.Nombre, 3, 8, 10, 2, 3, 120),
                    new GlobalCoachRoutineExerciseRef(remo.Id, 2, remo.Nombre, 3, 8, 10, 3, 4, 120)
                ], false),
                new GlobalCoachRoutineDayDetailContext(r.Days[1].RoutineDayId, r.RoutineId, 2, "Tren inferior B", DiaSemana.Miercoles, [
                    new GlobalCoachRoutineExerciseRef(squat.Id, 1, squat.Nombre, 3, 8, 10, 2, 3, 120),
                    new GlobalCoachRoutineExerciseRef(rdl.Id, 2, rdl.Nombre, 3, 8, 10, 2, 3, 120)
                ], false)
            ]);
        }

        private static GlobalCoachExerciseExposuresContext CreateRemoExposure(Guid remoId) =>
            new(remoId, "Remo con barra", [
                new ProgressExposure(
                    Guid.NewGuid(), Guid.NewGuid(), remoId, NowUtc.AddDays(-2),
                    new ProgressPrescriptionSnapshot(3, 8, 10, 3, 4, 120),
                    [
                        new ProgressCompletedSet(1, 60m, 8, 0),
                        new ProgressCompletedSet(2, 60m, 8, 0),
                        new ProgressCompletedSet(3, 60m, 8, 0)
                    ])
            ]);

        private static GlobalCoachOrchestrator CreateOrchestrator(
            InMemoryConversationService convService,
            GlobalCoachSnapshot snapshot,
            GlobalCoachRoutineDetailContext routineDetail,
            IReadOnlyList<Ejercicio> catalog,
            Guid remoId,
            GlobalCoachExerciseExposuresContext remoExposure,
            DeterministicTestModelProvider modelProvider,
            IGlobalCoachProposalService proposalService)
        {
            var contextBuilder = new FakeContextBuilder(snapshot, routineDetail, remoId, remoExposure);
            var exerciseRepo = new FakeExerciseRepository(catalog);
            var resolver = new GlobalCoachEntityResolver(exerciseRepo, contextBuilder);
            var router = new GlobalCoachIntentRouter(modelProvider);
            var sender = new FakeSender(remoId);
            var dispatcher = new GlobalCoachCapabilityDispatcher(
                contextBuilder, resolver, sender, proposalService, null, exerciseRepo);
            var composer = new GlobalCoachResponseComposer(
                modelProvider,
                Options.Create(new GlobalCoachPersistenceOptions()));

            return new GlobalCoachOrchestrator(
                convService,
                contextBuilder,
                router,
                dispatcher,
                composer,
                Options.Create(new GlobalCoachModelOptions()),
                proposalService);
        }

        public sealed record EvalDataset(string DatasetVersion, string Scope, IReadOnlyList<EvalCase> Cases);

        public sealed class EvalCase
        {
            public string Id { get; set; } = string.Empty;
            public string Category { get; set; } = string.Empty;
            public string Fixture { get; set; } = string.Empty;
            public List<EvalTurn> Turns { get; set; } = [];
            public bool MutationsAllowed { get; set; }
            public override string ToString() => $"{Id} ({Category})";
        }

        public sealed class EvalTurn
        {
            public string Message { get; set; } = string.Empty;
            public string? ExpectedIntent { get; set; }
            public string? ExpectedExercise { get; set; }
            public string? ExpectedStructuredKind { get; set; }
            public int? ExpectedAvailableMinutes { get; set; }
            public bool? ExpectedDeterministicRoute { get; set; }
            public List<string>? MustContainAny { get; set; }

            private string? _expectedClarificationCode;
            public bool HasExpectedClarificationCode { get; private set; }
            public string? ExpectedClarificationCode
            {
                get => _expectedClarificationCode;
                set { _expectedClarificationCode = value; HasExpectedClarificationCode = true; }
            }

            private string? _expectedProposalType;
            public bool HasExpectedProposalType { get; private set; }
            public string? ExpectedProposalType
            {
                get => _expectedProposalType;
                set { _expectedProposalType = value; HasExpectedProposalType = true; }
            }
        }

        private sealed class DeterministicTestModelProvider : IGlobalCoachModelProvider
        {
            public int ClassifyCalls { get; private set; }
            public int GenerateCalls { get; private set; }

            public Task<GlobalCoachClassificationResult> ClassifyAsync(
                GlobalCoachClassificationRequest request,
                CancellationToken cancellationToken = default)
            {
                ClassifyCalls++;
                var msg = request.UserMessage.ToLowerInvariant();

                if (msg.Contains("duele") || msg.Contains("dolor"))
                    return Task.FromResult(new GlobalCoachClassificationResult(GlobalCoachIntent.OutOfScope, null, null, null, false, null, false));
                if (msg.Contains("pecho plano"))
                    return Task.FromResult(new GlobalCoachClassificationResult(GlobalCoachIntent.ProgressQuery, "pecho plano", null, null, false, null, false));
                if (msg.Contains("remo con barra"))
                    return Task.FromResult(new GlobalCoachClassificationResult(GlobalCoachIntent.ProgressQuery, "Remo con barra", null, null, false, null, false));
                if (msg.Contains("menos tiempo") || msg.Contains("más liviano") || msg.Contains("mas liviano"))
                    return Task.FromResult(new GlobalCoachClassificationResult(GlobalCoachIntent.SessionAdaptation, null, null, null, false, null, false));
                if (msg.Contains("rutina"))
                    return Task.FromResult(new GlobalCoachClassificationResult(GlobalCoachIntent.RoutinePlanning, null, null, null, false, null, false));
                if (msg.Contains("subir el peso") || msg.Contains("repeticiones hice") || msg.Contains("última vez") || msg.Contains("ultima vez"))
                    return Task.FromResult(new GlobalCoachClassificationResult(GlobalCoachIntent.ProgressQuery, null, null, null, false, null, false));

                return Task.FromResult(new GlobalCoachClassificationResult(GlobalCoachIntent.GeneralGuidance, null, null, null, false, null, false));
            }

            public Task<GlobalCoachReplyResult> GenerateReplyAsync(
                GlobalCoachReplyRequest request,
                CancellationToken cancellationToken = default)
            {
                GenerateCalls++;
                return Task.FromResult(new GlobalCoachReplyResult(
                    "RIR indica cuántas repeticiones sentís que te quedaron en reserva antes de no poder hacer otra con buena técnica."));
            }
        }

        private sealed class FakeSender(Guid remoId) : ISender
        {
            public Task<TResponse> Send<TResponse>(IRequest<TResponse> request, CancellationToken cancellationToken = default)
            {
                if (request is GetCoachProgressQuery q)
                {
                    var isRemo = q.ExerciseId == remoId;
                    var dto = isRemo
                        ? new CoachProgressDto(
                            q.ExerciseId,
                            new CoachProgressAnalysisDto(
                                1, 1, 1, false, false,
                                new CoachProgressLatestExposureDto(
                                    Guid.NewGuid(), Guid.NewGuid(), NowUtc.AddDays(-2), true, 3, 0, 0,
                                    nameof(LoadClassification.StableLoad), 60m, 1m, false, true,
                                    new CoachProgressPrescriptionDto(3, 8, 10, 3, 4, 120))),
                            new CoachProgressRecommendationDto("ReviewPerformance", "Low", []),
                            new CoachProgressExplanationDto("Sin tendencia.", "Registrá otra sesión.", "Faltan comparables."))
                        : new CoachProgressDto(
                            q.ExerciseId,
                            new CoachProgressAnalysisDto(0, 0, 0, false, false, null),
                            new CoachProgressRecommendationDto("InsufficientData", "Low", []),
                            new CoachProgressExplanationDto("Sin datos.", "Registrá sesiones.", "Sin historial."));
                    return Task.FromResult((TResponse)(object)dto);
                }

                if (request is GenerateRoutineProposalQuery)
                {
                    var proposal = new RoutinePlannerProposalDto(
                        Guid.NewGuid(), "v1", "hash-routine-1", "Feasible", "GanarMasaMuscular", "Intermedio", 4,
                        [
                            new RoutinePlannerProposalDayDto(1, "Lunes", "Preferred", "Upper", "A", 60, 3200,
                                [new RoutinePlannerProposalExerciseDto(Guid.NewGuid(), "BENCH", "Press banca con barra", 1, "HorizontalPush", "Compound", "Primary", 3, 6, 12, 1, 2, 120)])
                        ],
                        [new RoutinePlannerWeeklyVolumeDto("Pecho", 6)],
                        [], []);
                    return Task.FromResult((TResponse)(object)proposal);
                }

                if (request is GenerateSessionAdaptationProposalQuery aq)
                {
                    var prop = new SessionAdaptationProposalDto(
                        Guid.NewGuid().ToString(), "hash-adapt-1", "v1", "FeasibleWithChanges",
                        new AdaptiveContextDto(aq.RoutineDayId, aq.AvailableMinutes, aq.AvailableEquipmentIds?.ToList() ?? [], aq.ExcludedExerciseIds?.ToList() ?? [], aq.EffortPreference.ToString()),
                        3600, 2100,
                        [new AdaptiveExerciseDto(Guid.NewGuid(), "BENCH", "Press banca con barra", 1, "HorizontalPush", "Compound", "Primary", 3, 8, 10, 2, 3, 120, null)],
                        [new AdaptiveExerciseDto(Guid.NewGuid(), "BENCH", "Press banca con barra", 1, "HorizontalPush", "Compound", "Primary", 2, 8, 10, 2, 3, 120, null)],
                        [new AdaptiveChangeDto("ExerciseSetsReducedForTime", Guid.NewGuid(), Guid.NewGuid(), "BENCH", null, null, 3, 2, 2, 3, 2, 3, null)],
                        []);
                    return Task.FromResult((TResponse)(object)prop);
                }

                throw new NotSupportedException($"Unexpected request {request.GetType().Name}");
            }

            public Task Send<TRequest>(TRequest request, CancellationToken cancellationToken = default) where TRequest : IRequest => throw new NotSupportedException();
            public Task<object?> Send(object request, CancellationToken cancellationToken = default) => throw new NotSupportedException();
            public IAsyncEnumerable<TResponse> CreateStream<TResponse>(IStreamRequest<TResponse> request, CancellationToken cancellationToken = default) => throw new NotSupportedException();
            public IAsyncEnumerable<object?> CreateStream(object request, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        }

        private sealed class FakeProposalService : IGlobalCoachProposalService
        {
            public GlobalCoachPreparedProposal PrepareRoutineProposal(Guid conversationId, RoutinePlannerProposalDto proposal)
            {
                var id = Guid.NewGuid();
                var exp = NowUtc.AddMinutes(30);
                var commit = new GlobalCoachPendingProposalCommit(id, TipoPropuestaConversacionCoach.PlanificacionRutina, proposal.ProposalId.ToString(), proposal.ProposalHash, 1, "{}", "{}", true, exp);
                var summary = new GlobalCoachProposalSummaryDto(id, conversationId, nameof(TipoPropuestaConversacionCoach.PlanificacionRutina), nameof(EstadoPropuestaConversacionCoach.PendienteConfirmacion), true, true, "Propuesta de rutina", null, [], [], [], exp, null);
                return new GlobalCoachPreparedProposal(summary, commit);
            }

            public GlobalCoachPreparedProposal PrepareAdaptationProposal(Guid conversationId, SessionAdaptationProposalDto proposal, AdaptiveProposalRequestSnapshotV1 requestSnapshot)
            {
                var id = Guid.NewGuid();
                var exp = NowUtc.AddMinutes(30);
                var commit = new GlobalCoachPendingProposalCommit(id, TipoPropuestaConversacionCoach.AdaptacionSesion, proposal.ProposalId, proposal.ProposalHash, 1, "{}", "{}", true, exp);
                var summary = new GlobalCoachProposalSummaryDto(id, conversationId, nameof(TipoPropuestaConversacionCoach.AdaptacionSesion), nameof(EstadoPropuestaConversacionCoach.PendienteConfirmacion), true, true, "Adaptación propuesta", null, [], [], [], exp, null);
                return new GlobalCoachPreparedProposal(summary, commit);
            }

            public Task<GlobalCoachProposalSummaryDto> SaveRoutineProposalAsync(Guid conversationId, Guid turnId, RoutinePlannerProposalDto proposal, CancellationToken cancellationToken = default)
                => Task.FromResult(PrepareRoutineProposal(conversationId, proposal).Summary);
            public Task<GlobalCoachProposalSummaryDto> SaveAdaptationProposalAsync(Guid conversationId, Guid turnId, SessionAdaptationProposalDto proposal, AdaptiveProposalRequestSnapshotV1 requestSnapshot, CancellationToken cancellationToken = default)
                => Task.FromResult(PrepareAdaptationProposal(conversationId, proposal, requestSnapshot).Summary);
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
            public Task<GlobalCoachRoutineDayDetailContext?> GetRoutineDayDetailAsync(Guid routineDayId, CancellationToken cancellationToken = default)
                => Task.FromResult(routineDetail.Days.FirstOrDefault(d => d.RoutineDayId == routineDayId));
            public Task<GlobalCoachEquipmentContext> GetUserEquipmentAsync(CancellationToken cancellationToken = default) => Task.FromResult(new GlobalCoachEquipmentContext([], 0, false));
            public Task<GlobalCoachExerciseExposuresContext?> GetRecentExerciseExposuresAsync(Guid exerciseId, CancellationToken cancellationToken = default)
                => Task.FromResult(exerciseId == remoId ? remoExposure : null);
            public Task<GlobalCoachRecentHistoryContext> GetRecentCompletedSessionsAsync(int? maxSessions = null, CancellationToken cancellationToken = default)
                => Task.FromResult(new GlobalCoachRecentHistoryContext(snapshot.LastCompletedSession is null ? [] : [snapshot.LastCompletedSession], 5));
            public Task<GlobalCoachCompletedSessionContext?> GetCompletedSessionReferenceAsync(Guid sessionId, CancellationToken cancellationToken = default)
                => Task.FromResult(snapshot.LastCompletedSession?.SessionId == sessionId ? snapshot.LastCompletedSession : null);
        }

        private sealed class InMemoryConversationService : IGlobalCoachConversationService
        {
            private readonly Dictionary<Guid, GlobalCoachStructuredState?> _states = [];
            private readonly List<GlobalCoachTurnDto> _turns = [];

            public void SeedState(Guid id, GlobalCoachStructuredState state) => _states[id] = state;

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

            public Task<IReadOnlyList<GlobalCoachConversationSummaryDto>> ListConversationsAsync(int? maxCount = null, CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<GlobalCoachConversationSummaryDto>>([]);
            public Task<GlobalCoachConversationPageDto> ListConversationsPageAsync(int? limit = null, string? cursor = null, CancellationToken cancellationToken = default) => Task.FromResult(new GlobalCoachConversationPageDto([], false, null));
            public Task<GlobalCoachTurnPageDto?> GetTurnsPageAsync(Guid conversationId, int? pageSize = null, int? beforeSequence = null, CancellationToken cancellationToken = default) => Task.FromResult<GlobalCoachTurnPageDto?>(null);

            public Task<GlobalCoachContextWindowDto?> GetRecentContextWindowAsync(Guid conversationId, CancellationToken cancellationToken = default)
            {
                var completed = _turns
                    .Where(t => t.ConversationId == conversationId && t.Status == EstadoTurnoConversacionalCoach.Completado && t.CoachResponse is not null)
                    .TakeLast(6)
                    .Select(t => new GlobalCoachContextWindowTurnDto(t.Sequence, t.UserMessage, t.CoachResponse!, t.CompletedAtUtc ?? NowUtc))
                    .ToArray();
                return Task.FromResult<GlobalCoachContextWindowDto?>(new GlobalCoachContextWindowDto(conversationId, completed, _states.GetValueOrDefault(conversationId)));
            }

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
