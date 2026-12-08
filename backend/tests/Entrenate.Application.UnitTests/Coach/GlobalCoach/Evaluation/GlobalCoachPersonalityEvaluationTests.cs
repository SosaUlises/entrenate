using System.Text.Json;
using Entrenate.Application.Coach.AdaptiveTraining.DTOs;
using Entrenate.Application.Coach.AdaptiveTraining.Proposal;
using Entrenate.Application.Coach.AdaptiveTraining.Queries.GenerateSessionAdaptationProposal;
using Entrenate.Application.Coach.GlobalCoach.Context;
using Entrenate.Application.Coach.GlobalCoach.Model;
using Entrenate.Application.Coach.GlobalCoach.Orchestration;
using Entrenate.Application.Coach.GlobalCoach.Persistence;
using Entrenate.Application.Coach.GlobalCoach.Proposals;
using Entrenate.Application.Coach.GlobalCoach.Voice;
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
    /// Deterministic runner for the versioned 03.E.3 communication &amp; personality dataset
    /// (global-coach-03e3-personality-dataset.json). Evaluates persisted text AND real
    /// GlobalCoachSpeechTextNormalizer output (MaxSpokenChars = 600) with zero paid calls.
    /// </summary>
    public sealed class GlobalCoachPersonalityEvaluationTests
    {
        private static readonly DateTime NowUtc = new(2026, 12, 8, 12, 0, 0, DateTimeKind.Utc);
        private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

        public static IEnumerable<object[]> GetDatasetCases()
        {
            var path = Path.Combine(
                AppContext.BaseDirectory,
                "Coach", "GlobalCoach", "Evaluation",
                "global-coach-03e3-personality-dataset.json");

            if (!File.Exists(path))
            {
                path = Path.GetFullPath(Path.Combine(
                    AppContext.BaseDirectory, "..", "..", "..",
                    "Coach", "GlobalCoach", "Evaluation",
                    "global-coach-03e3-personality-dataset.json"));
            }

            var json = File.ReadAllText(path);
            var dataset = JsonSerializer.Deserialize<PersonalityDataset>(json, JsonOptions)
                ?? throw new InvalidOperationException("Failed to deserialize 03.E.3 personality dataset.");

            foreach (var c in dataset.Cases)
            {
                yield return [c.Id, c];
            }
        }

        [Theory]
        [MemberData(nameof(GetDatasetCases))]
        public async Task PersonalityDataset_ScenarioMatchesCommunicationAndVoiceStandards(
            string caseId,
            PersonalityCase evalCase)
        {
            var harness = PersonalityHarness.Create(evalCase.Fixture, evalCase.SimulatedLlmReply);
            var conv = await harness.Conversations.CreateConversationAsync();

            var reply = await harness.Orchestrator.SendTurnAsync(
                conv.ConversationId,
                $"{caseId}-t1",
                evalCase.UserMessage);

            var answer = reply.Answer ?? string.Empty;
            var speech = GlobalCoachSpeechTextNormalizer.Normalize(
                answer,
                GlobalCoachVoiceOptions.DefaultMaxSpokenChars);

            Assert.False(speech.IsEmpty, $"[{caseId}] Normalized speech text was empty.");

            if (evalCase.ExpectTtsSynthesizable)
            {
                Assert.False(
                    speech.ExceedsMaxLength,
                    $"[{caseId}] Expected TTS-synthesizable (<= 600 chars), got {speech.CharacterCount} chars: '{speech.Text}'");
            }

            if (evalCase.MaxNormalizedSpeechChars > 0)
            {
                Assert.True(
                    speech.CharacterCount <= evalCase.MaxNormalizedSpeechChars,
                    $"[{caseId}] Expected <= {evalCase.MaxNormalizedSpeechChars} normalized speech chars, got {speech.CharacterCount}: '{speech.Text}'");
            }

            if (evalCase.MustContainAny is { Count: > 0 })
            {
                var found = evalCase.MustContainAny.Any(n => answer.Contains(n, StringComparison.OrdinalIgnoreCase));
                Assert.True(found, $"[{caseId}] Expected answer to contain any of [{string.Join(", ", evalCase.MustContainAny)}]. Actual: '{answer}'");
            }

            if (evalCase.MustNotContain is { Count: > 0 })
            {
                foreach (var forbidden in evalCase.MustNotContain)
                {
                    Assert.DoesNotContain(forbidden, answer, StringComparison.OrdinalIgnoreCase);
                }
            }
        }

        [Fact]
        public void PersonalityInstructions_RemovesFixedParagraphCount_AndAdaptsToExperienceLevel()
        {
            var beginnerPrompt = GlobalCoachPersonality.BuildReplySystemInstructions(
                GlobalCoachResponseMode.EducationalGeneralGuidance,
                NivelExperiencia.Principiante);
            var advancedPrompt = GlobalCoachPersonality.BuildReplySystemInstructions(
                GlobalCoachResponseMode.GroundedComposition,
                NivelExperiencia.Avanzado);

            Assert.DoesNotContain("2 o 3 párrafos breves", beginnerPrompt, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("principiante", beginnerPrompt, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("experimentado", advancedPrompt, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("como podés ver en la tarjeta", advancedPrompt, StringComparison.OrdinalIgnoreCase);
        }

        [Fact]
        public async Task ActiveRoutine_FourDayRoutine_SynthesizesAnswerWhilePreservingFullCardHighlights()
        {
            var harness = PersonalityHarness.Create("four_day_full_routine", null);
            var conv = await harness.Conversations.CreateConversationAsync();

            var reply = await harness.Orchestrator.SendTurnAsync(conv.ConversationId, "rt-card-1", "Mostrame mi rutina");
            var speech = GlobalCoachSpeechTextNormalizer.Normalize(reply.Answer, GlobalCoachVoiceOptions.DefaultMaxSpokenChars);

            Assert.False(speech.ExceedsMaxLength);
            Assert.True(speech.CharacterCount <= 200, $"Expected concise routine answer, got {speech.CharacterCount} chars: {speech.Text}");
            Assert.NotNull(reply.StructuredContent);
            Assert.Equal("routine_summary", reply.StructuredContent!.Kind);
            Assert.Equal(4, reply.StructuredContent.Highlights?.Count);
            Assert.Contains(reply.StructuredContent.Highlights!, h => h.Contains("Curl de bíceps con barra"));
        }

        [Fact]
        public async Task RecentHistory_FiveSessions_SynthesizesAnswerWhilePreservingFullCardHighlights()
        {
            var harness = PersonalityHarness.Create("five_completed_sessions_history", null);
            var conv = await harness.Conversations.CreateConversationAsync();

            var reply = await harness.Orchestrator.SendTurnAsync(conv.ConversationId, "hist-card-1", "Mostrame mi historial reciente");
            var speech = GlobalCoachSpeechTextNormalizer.Normalize(reply.Answer, GlobalCoachVoiceOptions.DefaultMaxSpokenChars);

            Assert.False(speech.ExceedsMaxLength);
            Assert.True(speech.CharacterCount <= 220, $"Expected concise history answer, got {speech.CharacterCount} chars: {speech.Text}");
            Assert.NotNull(reply.StructuredContent);
            Assert.Equal("recent_history", reply.StructuredContent!.Kind);
            Assert.Equal(5, reply.StructuredContent.Highlights?.Count);
        }

        [Fact]
        public void SpeechNormalizer_LongExplanationOver600Chars_IsNeverTruncated()
        {
            var longText = string.Join(" ", Enumerable.Repeat("El entrenamiento de fuerza progresivo requiere constancia y técnica.", 12));
            Assert.True(longText.Length > 600);

            var result = GlobalCoachSpeechTextNormalizer.Normalize(longText, GlobalCoachVoiceOptions.DefaultMaxSpokenChars);

            Assert.True(result.ExceedsMaxLength);
            Assert.Equal(longText.Length, result.CharacterCount);
            Assert.Equal(longText, result.Text);
        }

        public sealed record PersonalityDataset(string DatasetVersion, string Scope, IReadOnlyList<PersonalityCase> Cases);

        public sealed class PersonalityCase
        {
            public string Id { get; set; } = string.Empty;
            public string Category { get; set; } = string.Empty;
            public string Fixture { get; set; } = string.Empty;
            public string UserMessage { get; set; } = string.Empty;
            public string ExpectedCapability { get; set; } = string.Empty;
            public string ExpectedModality { get; set; } = string.Empty;
            public string? SimulatedLlmReply { get; set; }
            public int MaxNormalizedSpeechChars { get; set; }
            public bool ExpectTtsSynthesizable { get; set; }
            public List<string>? MustContainAny { get; set; }
            public List<string>? MustNotContain { get; set; }
            public bool MutationsAllowed { get; set; }
            public override string ToString() => $"{Id} ({Category})";
        }

        private sealed class PersonalityHarness
        {
            public required GlobalCoachOrchestrator Orchestrator { get; init; }
            public required InMemoryConversationService Conversations { get; init; }

            public static PersonalityHarness Create(string fixture, string? simulatedLlmReply)
            {
                var remo = new Ejercicio { Id = Guid.NewGuid(), Nombre = "Remo con barra", GrupoMuscularPrincipal = "Espalda", Activo = true };
                var press = new Ejercicio { Id = Guid.NewGuid(), Nombre = "Press banca con barra", GrupoMuscularPrincipal = "Pecho", Activo = true };
                var squat = new Ejercicio { Id = Guid.NewGuid(), Nombre = "Sentadilla con barra", GrupoMuscularPrincipal = "Cuádriceps", Activo = true };
                var curl = new Ejercicio { Id = Guid.NewGuid(), Nombre = "Curl de bíceps con barra", GrupoMuscularPrincipal = "Bíceps", Activo = true };
                var catalog = new List<Ejercicio> { remo, press, squat, curl };

                var routineId = Guid.NewGuid();
                var d1 = Guid.NewGuid();
                var d2 = Guid.NewGuid();
                var d3 = Guid.NewGuid();
                var d4 = Guid.NewGuid();

                var singleDay = fixture.StartsWith("single_day_", StringComparison.Ordinal);
                IReadOnlyList<GlobalCoachRoutineDayRef> days = singleDay
                    ? [new GlobalCoachRoutineDayRef(d1, 1, "Full Body", DiaSemana.Lunes, 2)]
                    : [
                        new GlobalCoachRoutineDayRef(d1, 1, "Tren superior A", DiaSemana.Lunes, 4),
                        new GlobalCoachRoutineDayRef(d2, 2, "Tren inferior A", DiaSemana.Martes, 4),
                        new GlobalCoachRoutineDayRef(d3, 3, "Tren superior B", DiaSemana.Jueves, 4),
                        new GlobalCoachRoutineDayRef(d4, 4, "Tren inferior B", DiaSemana.Viernes, 4)
                    ];

                var routineName = singleDay ? "Full Body" : "Upper / Lower 4D";

                IReadOnlyList<GlobalCoachCompletedSessionContext> historySessions = fixture switch
                {
                    "five_completed_sessions_history" =>
                    [
                        new(Guid.NewGuid(), d1, "Tren superior A", NowUtc.AddDays(-1), NowUtc.AddDays(-1).AddMinutes(55), 55, 4, 12, EstadoSesionEntrenamiento.Completada),
                        new(Guid.NewGuid(), d2, "Tren inferior A", NowUtc.AddDays(-3), NowUtc.AddDays(-3).AddMinutes(50), 50, 4, 12, EstadoSesionEntrenamiento.Completada),
                        new(Guid.NewGuid(), d3, "Tren superior B", NowUtc.AddDays(-5), NowUtc.AddDays(-5).AddMinutes(52), 52, 4, 12, EstadoSesionEntrenamiento.Completada),
                        new(Guid.NewGuid(), d4, "Tren inferior B", NowUtc.AddDays(-6), NowUtc.AddDays(-6).AddMinutes(48), 48, 4, 12, EstadoSesionEntrenamiento.Completada),
                        new(Guid.NewGuid(), d1, "Tren superior A", new DateTime(2026, 12, 1, 10, 0, 0, DateTimeKind.Utc), new DateTime(2026, 12, 1, 10, 50, 0, DateTimeKind.Utc), 50, 4, 12, EstadoSesionEntrenamiento.Completada)
                    ],
                    "history_zero_sets" =>
                    [
                        new(Guid.NewGuid(), d1, "Tren superior A", NowUtc.AddDays(-1), NowUtc.AddDays(-1).AddMinutes(10), 10, 0, 0, EstadoSesionEntrenamiento.Completada)
                    ],
                    _ =>
                    [
                        new(Guid.NewGuid(), d1, "Tren superior A", NowUtc.AddDays(-2), NowUtc.AddDays(-2).AddMinutes(50), 50, 2, 6, EstadoSesionEntrenamiento.Completada)
                    ]
                };

                GlobalCoachActiveSessionContext? activeSession = fixture == "active_session_in_progress"
                    ? new GlobalCoachActiveSessionContext(Guid.NewGuid(), routineId, d1, "Tren superior A", NowUtc.AddMinutes(-20), EstadoSesionEntrenamiento.EnCurso, 4, 6)
                    : null;

                var snapshot = new GlobalCoachSnapshot(
                    NowUtc,
                    new GlobalCoachProfileContext(
                        ObjetivoEntrenamiento.GanarMasaMuscular,
                        NivelExperiencia.Principiante,
                        4,
                        [DiaSemana.Lunes, DiaSemana.Martes, DiaSemana.Jueves, DiaSemana.Viernes],
                        60,
                        EntornoEntrenamiento.GimnasioComercial,
                        6),
                    new GlobalCoachActiveRoutineContext(routineId, routineName, true, days.Count, days, false, false),
                    activeSession,
                    historySessions[0],
                    new GlobalCoachAvailabilityState(true, true, activeSession is not null, true));

                var fourDayExercises = new List<GlobalCoachRoutineExerciseRef>
                {
                    new(press.Id, 1, press.Nombre, 3, 8, 10, 2, 3, 120),
                    new(remo.Id, 2, remo.Nombre, 3, 8, 10, 3, 4, 120),
                    new(squat.Id, 3, squat.Nombre, 3, 8, 10, 2, 3, 120),
                    new(curl.Id, 4, curl.Nombre, 3, 10, 12, 2, 3, 90)
                };

                var routineDetail = new GlobalCoachRoutineDetailContext(
                    routineId,
                    routineName,
                    true,
                    days.Select(d => new GlobalCoachRoutineDayDetailContext(
                        d.RoutineDayId, routineId, d.Order, d.Name, d.DayOfWeek, fourDayExercises, false)).ToArray());

                var remoExposure = fixture == "remo_no_data"
                    ? null
                    : new GlobalCoachExerciseExposuresContext(remo.Id, remo.Nombre, [
                        new ProgressExposure(
                            Guid.NewGuid(), Guid.NewGuid(), remo.Id, NowUtc.AddDays(-2),
                            new ProgressPrescriptionSnapshot(3, 8, 10, 3, 4, 120),
                            [
                                new ProgressCompletedSet(1, 60m, 8, 0),
                                new ProgressCompletedSet(2, 60m, 8, 0),
                                new ProgressCompletedSet(3, 60m, 8, 0)
                            ])
                    ]);

                var convService = new InMemoryConversationService();
                var modelProvider = new StubModelProvider(simulatedLlmReply);
                var proposalService = new FakeProposalService();
                var contextBuilder = new FakeContextBuilder(snapshot, routineDetail, remo.Id, remoExposure, historySessions);
                var exerciseRepo = new FakeExerciseRepository(catalog);
                var resolver = new GlobalCoachEntityResolver(exerciseRepo, contextBuilder);
                var router = new GlobalCoachIntentRouter(modelProvider);
                var sender = new FixtureSender(remo.Id, fixture);
                var dispatcher = new GlobalCoachCapabilityDispatcher(contextBuilder, resolver, sender, proposalService, null, exerciseRepo);
                var composer = new GlobalCoachResponseComposer(modelProvider, Options.Create(new GlobalCoachPersistenceOptions()));

                var orchestrator = new GlobalCoachOrchestrator(
                    convService, contextBuilder, router, dispatcher, composer,
                    Options.Create(new GlobalCoachModelOptions()), proposalService);

                return new PersonalityHarness { Orchestrator = orchestrator, Conversations = convService };
            }
        }

        private sealed class StubModelProvider(string? simulatedReply) : IGlobalCoachModelProvider
        {
            public Task<GlobalCoachClassificationResult> ClassifyAsync(GlobalCoachClassificationRequest request, CancellationToken cancellationToken = default)
            {
                var msg = request.UserMessage.ToLowerInvariant();
                if (msg.Contains("mi rutina"))
                    return Task.FromResult(new GlobalCoachClassificationResult(GlobalCoachIntent.ActiveRoutineQuery, null, null, null, false, null, false));
                if (msg.Contains("remo con barra"))
                    return Task.FromResult(new GlobalCoachClassificationResult(GlobalCoachIntent.ProgressQuery, "Remo con barra", null, null, false, null, false));
                if (msg.Contains("armame una rutina"))
                    return Task.FromResult(new GlobalCoachClassificationResult(GlobalCoachIntent.RoutinePlanning, null, null, null, false, null, false));
                if (msg.Contains("historial"))
                    return Task.FromResult(new GlobalCoachClassificationResult(GlobalCoachIntent.TrainingHistoryQuery, null, null, null, false, null, false));
                if (msg.Contains("en curso"))
                    return Task.FromResult(new GlobalCoachClassificationResult(GlobalCoachIntent.ActiveSessionQuery, null, null, null, false, null, false));
                if (msg.Contains("qué días entreno") || msg.Contains("que dias entreno"))
                    return Task.FromResult(new GlobalCoachClassificationResult(GlobalCoachIntent.TrainingScheduleQuery, null, null, null, false, null, false));
                return Task.FromResult(new GlobalCoachClassificationResult(GlobalCoachIntent.GeneralGuidance, null, null, null, false, null, false));
            }

            public Task<GlobalCoachReplyResult> GenerateReplyAsync(GlobalCoachReplyRequest request, CancellationToken cancellationToken = default)
                => Task.FromResult(new GlobalCoachReplyResult(simulatedReply ?? "El RIR indica cuántas repeticiones más creés que podrías haber hecho al terminar una serie."));
        }

        private sealed class FixtureSender(Guid remoId, string fixture) : ISender
        {
            public Task<TResponse> Send<TResponse>(IRequest<TResponse> request, CancellationToken cancellationToken = default)
            {
                if (request is GetCoachProgressQuery q)
                {
                    var noData = fixture == "remo_no_data";
                    var dto = noData
                        ? new CoachProgressDto(
                            q.ExerciseId,
                            new CoachProgressAnalysisDto(0, 0, 0, false, false, null),
                            new CoachProgressRecommendationDto("InsufficientData", "None", []),
                            new CoachProgressExplanationDto("Sin datos.", "Registrá sesiones.", "Sin historial."))
                        : new CoachProgressDto(
                            q.ExerciseId,
                            new CoachProgressAnalysisDto(
                                1, 1, 1, false, false,
                                new CoachProgressLatestExposureDto(
                                    Guid.NewGuid(), Guid.NewGuid(), NowUtc.AddDays(-2), true, 3, 3, 0,
                                    nameof(LoadClassification.StableLoad), 60m, 1m, false, true,
                                    new CoachProgressPrescriptionDto(3, 8, 10, 3, 4, 120))),
                            new CoachProgressRecommendationDto("ReviewPerformance", "Low", []),
                            new CoachProgressExplanationDto("Sin tendencia.", "Registrá otra sesión.", "Faltan comparables."));
                    return Task.FromResult((TResponse)(object)dto);
                }

                if (request is GenerateRoutineProposalQuery)
                {
                    var proposal = new RoutinePlannerProposalDto(
                        Guid.NewGuid(), "v1", "hash-r", "Feasible", "GanarMasaMuscular", "Principiante", 4,
                        [
                            new RoutinePlannerProposalDayDto(1, "Lunes", "Preferred", "Upper", "A", 60, 3200,
                                [new RoutinePlannerProposalExerciseDto(Guid.NewGuid(), "ROW", "Remo con barra", 1, "HorizontalPull", "Compound", "Primary", 3, 8, 10, 2, 3, 120)])
                        ],
                        [new RoutinePlannerWeeklyVolumeDto("Espalda", 6)],
                        [new RoutinePlannerSelectionDiagnosticDto("EquipmentLimited", 1, 1)],
                        []);
                    return Task.FromResult((TResponse)(object)proposal);
                }

                if (request is GenerateSessionAdaptationProposalQuery aq)
                {
                    var notFeasible = fixture == "single_day_adaptation_not_feasible";
                    var noChanges = fixture == "single_day_adaptation_no_changes";
                    var changes = noChanges
                        ? Array.Empty<AdaptiveChangeDto>()
                        : [new AdaptiveChangeDto("ExerciseSetsReducedForTime", Guid.NewGuid(), remoId, "ROW", null, null, 3, 2, 3, 4, 3, 4, null)];
                    var prop = new SessionAdaptationProposalDto(
                        Guid.NewGuid().ToString(), "hash-a", "v1",
                        notFeasible ? "NotFeasible" : noChanges ? "FeasibleWithoutChanges" : "FeasibleWithChanges",
                        new AdaptiveContextDto(aq.RoutineDayId, aq.AvailableMinutes, [], [], aq.EffortPreference.ToString()),
                        3600, noChanges ? 3600 : 2100,
                        [new AdaptiveExerciseDto(remoId, "ROW", "Remo con barra", 1, "HorizontalPull", "Compound", "Primary", 3, 8, 10, 3, 4, 120, null)],
                        [new AdaptiveExerciseDto(remoId, "ROW", "Remo con barra", 1, "HorizontalPull", "Compound", "Primary", noChanges ? 3 : 2, 8, 10, 3, 4, 120, null)],
                        changes,
                        []);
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
                if (proposal.SelectionDiagnostics.Count > 0)
                    warnings.Add($"Se registró {proposal.SelectionDiagnostics.Count} observación del planificador para revisar antes de confirmar.");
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
            GlobalCoachExerciseExposuresContext? remoExposure,
            IReadOnlyList<GlobalCoachCompletedSessionContext> historySessions) : IGlobalCoachContextBuilder
        {
            public Task<GlobalCoachSnapshot> BuildBaseSnapshotAsync(CancellationToken cancellationToken = default) => Task.FromResult(snapshot);
            public GlobalCoachModelContext BuildModelContext(GlobalCoachSnapshot s) => new(null, null, null, null, false);
            public Task<GlobalCoachRoutineDetailContext?> GetRoutineDetailAsync(Guid routineId, CancellationToken cancellationToken = default) => Task.FromResult<GlobalCoachRoutineDetailContext?>(routineDetail);
            public Task<GlobalCoachRoutineDayDetailContext?> GetRoutineDayDetailAsync(Guid routineDayId, CancellationToken cancellationToken = default) => Task.FromResult(routineDetail.Days.FirstOrDefault(d => d.RoutineDayId == routineDayId));
            public Task<GlobalCoachEquipmentContext> GetUserEquipmentAsync(CancellationToken cancellationToken = default) => Task.FromResult(new GlobalCoachEquipmentContext([], 0, false));
            public Task<GlobalCoachExerciseExposuresContext?> GetRecentExerciseExposuresAsync(Guid exerciseId, CancellationToken cancellationToken = default) => Task.FromResult(exerciseId == remoId ? remoExposure : null);
            public Task<GlobalCoachRecentHistoryContext> GetRecentCompletedSessionsAsync(int? maxSessions = null, CancellationToken cancellationToken = default) => Task.FromResult(new GlobalCoachRecentHistoryContext(historySessions, 5));
            public Task<GlobalCoachCompletedSessionContext?> GetCompletedSessionReferenceAsync(Guid sessionId, CancellationToken cancellationToken = default) => Task.FromResult(historySessions.FirstOrDefault(s => s.SessionId == sessionId));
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
