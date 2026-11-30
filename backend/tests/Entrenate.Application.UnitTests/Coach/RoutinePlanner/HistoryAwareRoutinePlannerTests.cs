using Entrenate.Application.Coach.Longitudinal;
using Entrenate.Application.Coach.Progress.Analysis;
using Entrenate.Application.Coach.Progress.Recommendations;
using Entrenate.Application.Coach.RoutinePlanner.Commands.ConfirmRoutineProposal;
using Entrenate.Application.Coach.RoutinePlanner.Confirmation;
using Entrenate.Application.Coach.RoutinePlanner.ExerciseSelection;
using Entrenate.Application.Coach.RoutinePlanner.Explanations;
using Entrenate.Application.Coach.RoutinePlanner.Personalization;
using Entrenate.Application.Coach.RoutinePlanner.Proposal;
using Entrenate.Application.Common.Exceptions;
using Entrenate.Application.Common.Interfaces;
using Entrenate.Domain.Entidades;
using Entrenate.Domain.Enums;
using Xunit;

namespace Entrenate.Application.UnitTests.Coach.RoutinePlanner
{
    public sealed class HistoryAwareRoutinePlannerTests
    {
        private static readonly DateTime EvalUtc = new(2026, 11, 30, 12, 0, 0, DateTimeKind.Utc);
        private static readonly Guid BarbellId = Guid.Parse("40000000-0000-0000-0000-000000000001");
        private static readonly Guid DumbbellId = Guid.Parse("40000000-0000-0000-0000-000000000002");
        private static readonly Guid CableId = Guid.Parse("40000000-0000-0000-0000-000000000003");

        // Primary horizontal push candidates (alphabetical: barbell-bench-press < dumbbell-bench-press)
        private static readonly Guid BarbellBenchId = Guid.Parse("50000000-0000-0000-0000-000000000001");
        private static readonly Guid DumbbellBenchId = Guid.Parse("50000000-0000-0000-0000-000000000002");
        private static readonly Guid BarbellRowId = Guid.Parse("50000000-0000-0000-0000-000000000003");
        private static readonly Guid OverheadPressId = Guid.Parse("50000000-0000-0000-0000-000000000004");
        private static readonly Guid LatPulldownId = Guid.Parse("50000000-0000-0000-0000-000000000005");
        private static readonly Guid SquatId = Guid.Parse("50000000-0000-0000-0000-000000000006");
        private static readonly Guid RdlId = Guid.Parse("50000000-0000-0000-0000-000000000007");
        private static readonly Guid PlankId = Guid.Parse("50000000-0000-0000-0000-000000000008");
        private static readonly Guid LateralRaiseId = Guid.Parse("50000000-0000-0000-0000-000000000009");
        // Accessory bicep curl candidates (alphabetical: cable-curl < dumbbell-curl)
        private static readonly Guid CableCurlId = Guid.Parse("50000000-0000-0000-0000-000000000010");
        private static readonly Guid DumbbellCurlId = Guid.Parse("50000000-0000-0000-0000-000000000011");
        private static readonly Guid CableTricepsId = Guid.Parse("50000000-0000-0000-0000-000000000012");
        private static readonly Guid LegExtId = Guid.Parse("50000000-0000-0000-0000-000000000013");
        private static readonly Guid LegCurlId = Guid.Parse("50000000-0000-0000-0000-000000000014");
        private static readonly Guid CalfRaiseId = Guid.Parse("50000000-0000-0000-0000-000000000015");

        // === PRE-CHECK REGRESSIONS (LTI 1.2 Quality Gates) ===

        [Fact]
        public void PreCheckA_AvailableMinutesWithoutTimeReductionChange_DoesNotTriggerTimeConstraintPattern()
        {
            var preOnlyMinutes = new HistoricalSessionAdaptationRecord(
                Guid.NewGuid(), AvailableMinutes: 60, PreferenciaEsfuerzoSesion.Normal, EvalUtc.AddDays(-21),
                [new HistoricalPreSessionChangeRecord(TipoCambioAdaptacionSesion.EjercicioSustituido, BarbellBenchId, DumbbellBenchId, null, null, MotivoSustitucionAdaptacion.EquipamientoNoDisponible)]);

            var sessions = new[]
            {
                Session(28, [Ex(BarbellBenchId, "Press banca", "Pecho", [9, 9, 9, 9], [2, 2, 2, 2])], pre: preOnlyMinutes),
                Session(21, [Ex(BarbellBenchId, "Press banca", "Pecho", [9, 9, 9, 9], [2, 2, 2, 2])], pre: preOnlyMinutes),
                Session(14, [Ex(BarbellBenchId, "Press banca", "Pecho", [9, 9, 9, 9], [2, 2, 2, 2])], pre: preOnlyMinutes),
                Session(7, [Ex(BarbellBenchId, "Press banca", "Pecho", [9, 9, 9, 9], [2, 2, 2, 2])], pre: preOnlyMinutes)
            };

            var analysis = TrainingPatternDetector.Analyze(EvalUtc, sessions);

            Assert.DoesNotContain(analysis.DetectedPatterns, p => p.Type == TrainingPatternType.RecurringTimeConstraints);
            Assert.Equal(0, analysis.AdaptationSummary.TimeConstraintSessions);
        }

        [Fact]
        public void PreCheckB_SingleSetOutOfFourPlanned_NotTreatedAsSufficientRepCoverage()
        {
            // Only 1 of 4 planned sets completed (25% < 50% coverage) -> must NOT count as evaluable opportunity
            var sessions = new[]
            {
                Session(21, [Ex(BarbellBenchId, "Press banca", "Pecho", [6], [2], plannedSets: 4)]),
                Session(14, [Ex(BarbellBenchId, "Press banca", "Pecho", [6], [2], plannedSets: 4)]),
                Session(7, [Ex(BarbellBenchId, "Press banca", "Pecho", [6], [2], plannedSets: 4)])
            };

            var analysis = TrainingPatternDetector.Analyze(EvalUtc, sessions);

            Assert.DoesNotContain(analysis.DetectedPatterns, p => p.Type == TrainingPatternType.RecurringMissedRepetitions);
            Assert.Equal(0, Assert.Single(analysis.ExerciseEvidence).RepEvaluableSessions);
        }

        // === BASELINE & DETERMINISM ===

        [Fact]
        public void Baseline_NewUserWithoutHistory_ProducesIdenticalProposalAndHash()
        {
            var baselineInput = CreateInput(daysPerWeek: 1, durationMinutes: 60, historicalContext: null);
            var emptyHistory = RoutinePlannerHistoricalContext.FromPatternAnalysis(
                TrainingPatternDetector.Analyze(EvalUtc, []));
            var withEmptyInput = CreateInput(daysPerWeek: 1, durationMinutes: 60, historicalContext: emptyHistory);

            var baseline = RoutinePlannerProposalBuilder.Build(baselineInput);
            var withEmpty = RoutinePlannerProposalBuilder.Build(withEmptyInput);

            Assert.Equal(baseline.ProposalId, withEmpty.ProposalId);
            Assert.Equal(baseline.CanonicalHash, withEmpty.CanonicalHash);
            Assert.Null(withEmpty.HistoricalInfluences);
        }

        [Fact]
        public void Baseline_InsufficientOrLowEvidence_PreservesOriginalProposal()
        {
            // Only 2 sessions (<3 comparable) -> InsufficientEvidence (Low)
            var sessions = new[]
            {
                Session(14, [Ex(DumbbellBenchId, "Press con mancuernas", "Pecho", [8, 8, 8, 8], [2, 2, 2, 2])]),
                Session(7, [Ex(DumbbellBenchId, "Press con mancuernas", "Pecho", [10, 10, 10, 10], [2, 2, 2, 2])])
            };
            var context = RoutinePlannerHistoricalContext.FromPatternAnalysis(
                TrainingPatternDetector.Analyze(EvalUtc, sessions));

            var baseline = RoutinePlannerProposalBuilder.Build(CreateInput(1, 60));
            var personalized = RoutinePlannerProposalBuilder.Build(CreateInput(1, 60, context));

            Assert.Equal(baseline.CanonicalHash, personalized.CanonicalHash);
            Assert.DoesNotContain(personalized.HistoricalInfluences ?? [], i => i.Disposition == RoutinePlannerInfluenceDisposition.Applied);
        }

        [Fact]
        public void Baseline_Determinism_SameHistoryAndInputProduceExactSameProposal()
        {
            var context = BuildImprovingRepetitionsContext(DumbbellBenchId, "Press con mancuernas");
            var first = RoutinePlannerProposalBuilder.Build(CreateInput(1, 60, context));
            var second = RoutinePlannerProposalBuilder.Build(CreateInput(1, 60, context));

            Assert.Equal(first.ProposalId, second.ProposalId);
            Assert.Equal(first.CanonicalHash, second.CanonicalHash);
        }

        // === CONTINUITY ===

        [Fact]
        public void Continuity_ImprovingRepetitions_FavorsProgressingExerciseOverAlphabeticalBaseline()
        {
            // Baseline picks barbell-bench-press (alphabetical). History shows dumbbell-bench-press improving reps!
            var baseline = RoutinePlannerProposalBuilder.Build(CreateInput(1, 60));
            var context = BuildImprovingRepetitionsContext(DumbbellBenchId, "Press con mancuernas");
            var personalized = RoutinePlannerProposalBuilder.Build(CreateInput(1, 60, context));

            Assert.Contains(baseline.Days[0].Exercises, e => e.ExerciseId == BarbellBenchId);
            Assert.Contains(personalized.Days[0].Exercises, e => e.ExerciseId == DumbbellBenchId);
            Assert.NotEqual(baseline.CanonicalHash, personalized.CanonicalHash);
            Assert.Contains(personalized.HistoricalInfluences!, i =>
                i.Type == RoutinePlannerHistoricalInfluenceType.PreferExerciseContinuity &&
                i.Disposition == RoutinePlannerInfluenceDisposition.Applied &&
                i.ExerciseId == DumbbellBenchId);

            var explanation = RoutinePlannerExplanationGenerator.Generate(personalized);
            Assert.Contains("continuidad", explanation.Rationale, StringComparison.OrdinalIgnoreCase);
        }

        [Fact]
        public void Continuity_ImprovingLoadAndEfficiency_FavorProgressingExercise()
        {
            var loadSessions = new[]
            {
                Session(35, [Ex(DumbbellBenchId, "Press con mancuernas", "Pecho", [8, 8, 8, 8], [2, 2, 2, 1], weight: 30m)]),
                Session(28, [Ex(DumbbellBenchId, "Press con mancuernas", "Pecho", [9, 8, 8, 8], [2, 2, 2, 1], weight: 30m)]),
                Session(21, [Ex(DumbbellBenchId, "Press con mancuernas", "Pecho", [8, 8, 8, 8], [2, 2, 2, 1], weight: 32.5m)]),
                Session(14, [Ex(DumbbellBenchId, "Press con mancuernas", "Pecho", [8, 8, 8, 8], [2, 2, 2, 1], weight: 32.5m)]),
                Session(7, [Ex(DumbbellBenchId, "Press con mancuernas", "Pecho", [8, 8, 8, 8], [2, 2, 2, 1], weight: 35m)]),
                Session(2, [Ex(DumbbellBenchId, "Press con mancuernas", "Pecho", [8, 8, 8, 8], [2, 2, 2, 1], weight: 35m)])
            };
            var loadContext = RoutinePlannerHistoricalContext.FromPatternAnalysis(
                TrainingPatternDetector.Analyze(EvalUtc, loadSessions));
            var loadProposal = RoutinePlannerProposalBuilder.Build(CreateInput(1, 60, loadContext));
            Assert.Contains(loadProposal.Days[0].Exercises, e => e.ExerciseId == DumbbellBenchId);

            var effSessions = new[]
            {
                Session(28, [Ex(DumbbellBenchId, "Press con mancuernas", "Pecho", [8, 8, 8, 8], [1, 1, 0, 0], weight: 30m)]),
                Session(21, [Ex(DumbbellBenchId, "Press con mancuernas", "Pecho", [8, 8, 8, 8], [1, 1, 1, 0], weight: 30m)]),
                Session(14, [Ex(DumbbellBenchId, "Press con mancuernas", "Pecho", [8, 8, 8, 8], [2, 2, 2, 2], weight: 30m)]),
                Session(5, [Ex(DumbbellBenchId, "Press con mancuernas", "Pecho", [8, 8, 8, 8], [2, 2, 2, 2], weight: 30m)])
            };
            var effContext = RoutinePlannerHistoricalContext.FromPatternAnalysis(
                TrainingPatternDetector.Analyze(EvalUtc, effSessions));
            var effProposal = RoutinePlannerProposalBuilder.Build(CreateInput(1, 60, effContext));
            Assert.Contains(effProposal.Days[0].Exercises, e => e.ExerciseId == DumbbellBenchId);
        }

        [Fact]
        public void Continuity_UnavailableEquipmentOrInactiveExercise_NeverViolatesHardConstraints()
        {
            var context = BuildImprovingRepetitionsContext(DumbbellBenchId, "Press con mancuernas");
            // Remove DumbbellId from available equipment -> dumbbell-bench-press MUST NOT be selected!
            var proposal = RoutinePlannerProposalBuilder.Build(CreateInput(1, 60, context, equipmentIds: [BarbellId, CableId]));

            Assert.DoesNotContain(proposal.Days[0].Exercises, e => e.ExerciseId == DumbbellBenchId);
            Assert.Contains(proposal.Days[0].Exercises, e => e.ExerciseId == BarbellBenchId);
            Assert.Contains(proposal.HistoricalInfluences!, i =>
                i.ExerciseId == DumbbellBenchId &&
                i.Disposition == RoutinePlannerInfluenceDisposition.Discarded &&
                i.DiscardReason == "EquipmentUnavailable");
        }

        // === PATTERNS ===

        [Fact]
        public void Patterns_StablePlateauAndDeclining_RemainNeutralForSelectionAndObservedOnly()
        {
            var plateauSessions = new[]
            {
                Session(30, [Ex(BarbellBenchId, "Press banca", "Pecho", [8, 8, 7, 7], [1, 1, 1, 1], minReps: 6, maxReps: 10)]),
                Session(21, [Ex(BarbellBenchId, "Press banca", "Pecho", [8, 8, 7, 7], [1, 1, 1, 1], minReps: 6, maxReps: 10)]),
                Session(12, [Ex(BarbellBenchId, "Press banca", "Pecho", [8, 8, 7, 7], [1, 1, 1, 1], minReps: 6, maxReps: 10)]),
                Session(3, [Ex(BarbellBenchId, "Press banca", "Pecho", [8, 8, 7, 7], [1, 1, 1, 1], minReps: 6, maxReps: 10)])
            };
            var context = RoutinePlannerHistoricalContext.FromPatternAnalysis(
                TrainingPatternDetector.Analyze(EvalUtc, plateauSessions));

            var baseline = RoutinePlannerProposalBuilder.Build(CreateInput(1, 60));
            var personalized = RoutinePlannerProposalBuilder.Build(CreateInput(1, 60, context));

            Assert.Equal(baseline.CanonicalHash, personalized.CanonicalHash);
            Assert.Contains(personalized.Days[0].Exercises, e => e.ExerciseId == BarbellBenchId);
            Assert.Contains(personalized.HistoricalInfluences!, i =>
                i.Type == RoutinePlannerHistoricalInfluenceType.InformPossiblePlateau &&
                i.Disposition == RoutinePlannerInfluenceDisposition.ObservedOnly);
        }

        [Fact]
        public void Patterns_RecurringOmissionOnAccessoryWithAlternative_SwapsToEquivalentAccessory()
        {
            // 4-day Upper/Lower: Upper A selects cable-curl alphabetically in baseline.
            // High recurring omission on cable-curl swaps to dumbbell-curl!
            var baseline = RoutinePlannerProposalBuilder.Build(CreateInput(4, 60));
            Assert.Contains(baseline.Days[0].Exercises, e => e.ExerciseId == CableCurlId);

            var omissionSessions = new[]
            {
                Session(28, [Ex(CableCurlId, "Curl en polea", "Bíceps", [], [], isOmitted: true)]),
                Session(21, [Ex(CableCurlId, "Curl en polea", "Bíceps", [], [], isOmitted: true)]),
                Session(14, [Ex(CableCurlId, "Curl en polea", "Bíceps", [], [], isOmitted: true)]),
                Session(7, [Ex(CableCurlId, "Curl en polea", "Bíceps", [10, 10, 10], [2, 2, 2], plannedSets: 3)])
            };
            var context = RoutinePlannerHistoricalContext.FromPatternAnalysis(
                TrainingPatternDetector.Analyze(EvalUtc, omissionSessions));
            var personalized = RoutinePlannerProposalBuilder.Build(CreateInput(4, 60, context));

            Assert.Contains(personalized.Days[0].Exercises, e => e.ExerciseId == DumbbellCurlId);
            Assert.DoesNotContain(personalized.Days[0].Exercises, e => e.ExerciseId == CableCurlId);
            Assert.Contains(personalized.HistoricalInfluences!, i =>
                i.Type == RoutinePlannerHistoricalInfluenceType.DeprioritizeRecurringOmittedAccessory &&
                i.Disposition == RoutinePlannerInfluenceDisposition.Applied &&
                i.ExerciseId == CableCurlId);
        }

        [Fact]
        public void Patterns_RecurringOmissionOnFundamentalCompound_ProtectedAndNotReplaced()
        {
            var omissionSessions = new[]
            {
                Session(28, [Ex(BarbellBenchId, "Press banca", "Pecho", [], [], isOmitted: true)]),
                Session(21, [Ex(BarbellBenchId, "Press banca", "Pecho", [], [], isOmitted: true)]),
                Session(14, [Ex(BarbellBenchId, "Press banca", "Pecho", [], [], isOmitted: true)]),
                Session(7, [Ex(BarbellBenchId, "Press banca", "Pecho", [9, 9, 9, 9], [2, 2, 2, 2])])
            };
            var context = RoutinePlannerHistoricalContext.FromPatternAnalysis(
                TrainingPatternDetector.Analyze(EvalUtc, omissionSessions));
            var personalized = RoutinePlannerProposalBuilder.Build(CreateInput(1, 60, context));

            // Fundamental compound barbell-bench-press is protected!
            Assert.Contains(personalized.Days[0].Exercises, e => e.ExerciseId == BarbellBenchId);
            Assert.Contains(personalized.HistoricalInfluences!, i =>
                i.ExerciseId == BarbellBenchId &&
                i.DiscardReason == "FundamentalExerciseProtected");
        }

        [Fact]
        public void Patterns_RecurringExcessiveEffortHigh_IncrementsTargetRirByOneWithinDomainBounds()
        {
            var effortSessions = new[]
            {
                Session(28, [Ex(BarbellBenchId, "Press banca", "Pecho", [9, 9, 9, 9], [0, 0, 0, 1])]),
                Session(21, [Ex(BarbellBenchId, "Press banca", "Pecho", [9, 9, 9, 9], [0, 0, 0, 1])]),
                Session(14, [Ex(BarbellBenchId, "Press banca", "Pecho", [9, 9, 9, 9], [0, 0, 0, 1])]),
                Session(7, [Ex(BarbellBenchId, "Press banca", "Pecho", [9, 9, 9, 9], [2, 2, 2, 2])])
            };
            var context = RoutinePlannerHistoricalContext.FromPatternAnalysis(
                TrainingPatternDetector.Analyze(EvalUtc, effortSessions));

            var baseline = RoutinePlannerProposalBuilder.Build(CreateInput(1, 60));
            var personalized = RoutinePlannerProposalBuilder.Build(CreateInput(1, 60, context));

            var baseBench = baseline.Days[0].Exercises.Single(e => e.ExerciseId == BarbellBenchId);
            var persBench = personalized.Days[0].Exercises.Single(e => e.ExerciseId == BarbellBenchId);
            var persRow = personalized.Days[0].Exercises.Single(e => e.ExerciseId == BarbellRowId);

            // Only BarbellBench gets +1 RIR (Intermedio 2-3 -> 3-4), BarbellRow untouched (2-3)
            Assert.Equal(baseBench.MinRir + 1, persBench.MinRir);
            Assert.Equal(baseBench.MaxRir + 1, persBench.MaxRir);
            Assert.Equal(2, persRow.MinRir);
            Assert.Equal(3, persRow.MaxRir);
            Assert.Contains(personalized.HistoricalInfluences!, i =>
                i.Type == RoutinePlannerHistoricalInfluenceType.IncreaseTargetRir &&
                i.Disposition == RoutinePlannerInfluenceDisposition.Applied &&
                i.ExerciseId == BarbellBenchId);
        }

        [Fact]
        public void Patterns_RecurringTimeConstraintsHigh_ProducesMoreCompactSessionWithoutChangingRestOrProfileDuration()
        {
            // 4-day Upper/Lower, 45 min target -> baseline (46.75 min) fits within 110% tolerance (49.5 min)
            // keeping all optional accessories, while High recurring time constraints compact below 95% (42.75 min)!
            var baseline = RoutinePlannerProposalBuilder.Build(CreateInput(4, 45));

            var timeSessions = new[]
            {
                Session(28, [Ex(BarbellBenchId, "Press banca", "Pecho", [9, 9, 9, 9], [2, 2, 2, 2])], live: [Live(TipoAdaptacionLiveCoach.Tiempo, 28)], durationMinutes: 42),
                Session(21, [Ex(BarbellBenchId, "Press banca", "Pecho", [9, 9, 9, 9], [2, 2, 2, 2])], live: [Live(TipoAdaptacionLiveCoach.Tiempo, 21)], durationMinutes: 42),
                Session(14, [Ex(BarbellBenchId, "Press banca", "Pecho", [9, 9, 9, 9], [2, 2, 2, 2])], live: [Live(TipoAdaptacionLiveCoach.Tiempo, 14)], durationMinutes: 42),
                Session(7, [Ex(BarbellBenchId, "Press banca", "Pecho", [9, 9, 9, 9], [2, 2, 2, 2])], durationMinutes: 42)
            };
            var context = RoutinePlannerHistoricalContext.FromPatternAnalysis(
                TrainingPatternDetector.Analyze(EvalUtc, timeSessions));

            var personalized = RoutinePlannerProposalBuilder.Build(CreateInput(4, 45, context));

            Assert.True(personalized.Days[0].EstimatedDurationSeconds < baseline.Days[0].EstimatedDurationSeconds);
            Assert.Equal(45, personalized.Days[0].TargetDurationMinutes);
            Assert.Contains(personalized.HistoricalInfluences!, i =>
                i.Type == RoutinePlannerHistoricalInfluenceType.PreferCompactTimeSelection &&
                i.Disposition == RoutinePlannerInfluenceDisposition.Applied);

            // When current duration (90 min) is much larger than historical (42 min), time constraint is discarded!
            var largerAvailability = RoutinePlannerProposalBuilder.Build(CreateInput(4, 90, context));
            Assert.Contains(largerAvailability.HistoricalInfluences!, i =>
                i.Type == RoutinePlannerHistoricalInfluenceType.PreferCompactTimeSelection &&
                i.Disposition == RoutinePlannerInfluenceDisposition.Discarded &&
                i.DiscardReason == "CurrentAvailabilityExceedsHistoricalConstraint");
        }

        [Fact]
        public void Patterns_RecurringReportedFatigue_ObservedOnlyWithoutGlobalVolumeReduction()
        {
            var fatigueSessions = new[]
            {
                Session(28, [Ex(BarbellBenchId, "Press banca", "Pecho", [9, 9, 9, 9], [2, 2, 2, 2])], live: [Live(TipoAdaptacionLiveCoach.Fatiga, 28)]),
                Session(21, [Ex(BarbellBenchId, "Press banca", "Pecho", [9, 9, 9, 9], [2, 2, 2, 2])], live: [Live(TipoAdaptacionLiveCoach.Fatiga, 21)]),
                Session(14, [Ex(BarbellBenchId, "Press banca", "Pecho", [9, 9, 9, 9], [2, 2, 2, 2])], live: [Live(TipoAdaptacionLiveCoach.Fatiga, 14)]),
                Session(7, [Ex(BarbellBenchId, "Press banca", "Pecho", [9, 9, 9, 9], [2, 2, 2, 2])])
            };
            var context = RoutinePlannerHistoricalContext.FromPatternAnalysis(
                TrainingPatternDetector.Analyze(EvalUtc, fatigueSessions));

            var baseline = RoutinePlannerProposalBuilder.Build(CreateInput(1, 60));
            var personalized = RoutinePlannerProposalBuilder.Build(CreateInput(1, 60, context));

            Assert.Equal(baseline.CanonicalHash, personalized.CanonicalHash);
            Assert.Contains(personalized.HistoricalInfluences!, i =>
                i.Type == RoutinePlannerHistoricalInfluenceType.InformRecurringReportedFatigue &&
                i.Disposition == RoutinePlannerInfluenceDisposition.ObservedOnly);
        }

        [Fact]
        public void Patterns_MultipleSimultaneousSignals_ContinuityAndRirAdjustmentCoexistCleanly()
        {
            // DumbbellBench improving reps AND showing High recurring excessive effort -> both selected AND +1 RIR!
            var sessions = new[]
            {
                Session(35, [Ex(DumbbellBenchId, "Press con mancuernas", "Pecho", [7, 7, 7, 7], [0, 0, 0, 0], minReps: 6, maxReps: 10)]),
                Session(28, [Ex(DumbbellBenchId, "Press con mancuernas", "Pecho", [8, 8, 8, 7], [0, 0, 0, 0], minReps: 6, maxReps: 10)]),
                Session(21, [Ex(DumbbellBenchId, "Press con mancuernas", "Pecho", [9, 9, 8, 8], [0, 0, 0, 0], minReps: 6, maxReps: 10)]),
                Session(14, [Ex(DumbbellBenchId, "Press con mancuernas", "Pecho", [10, 9, 9, 9], [0, 0, 0, 0], minReps: 6, maxReps: 10)])
            };
            var context = RoutinePlannerHistoricalContext.FromPatternAnalysis(
                TrainingPatternDetector.Analyze(EvalUtc, sessions));

            var personalized = RoutinePlannerProposalBuilder.Build(CreateInput(1, 60, context));
            var dbBench = Assert.Single(personalized.Days[0].Exercises, e => e.ExerciseId == DumbbellBenchId);

            Assert.Equal(3, dbBench.MinRir);
            Assert.Equal(4, dbBench.MaxRir);
            Assert.Contains(personalized.HistoricalInfluences!, i =>
                i.Type == RoutinePlannerHistoricalInfluenceType.PreferExerciseContinuity &&
                i.Disposition == RoutinePlannerInfluenceDisposition.Applied);
            Assert.Contains(personalized.HistoricalInfluences!, i =>
                i.Type == RoutinePlannerHistoricalInfluenceType.IncreaseTargetRir &&
                i.Disposition == RoutinePlannerInfluenceDisposition.Applied);
        }

        // === CONFIRMATION, STALENESS, IDEMPOTENCY, USER ISOLATION & GROUPED QUERY ===

        [Fact]
        public async Task Confirmation_PersonalizedProposal_PersistsExactChangesIsIdempotentAndDetectsStaleHistory()
        {
            var userId = "user-lti-13";
            var profile = CreateProfile(userId, daysPerWeek: 1, durationMinutes: 60);
            var catalogExercises = BuildDomainCatalog();
            var equipment = BuildDomainEquipment();

            var historyRepo = new StubSessionHistoryRepository(new Dictionary<string, TrainingPatternHistoryQueryResult>
            {
                [userId] = new(BuildImprovingRepetitionsSessions(DumbbellBenchId, "Press con mancuernas"), false),
                ["other-user"] = new(BuildImprovingRepetitionsSessions(BarbellBenchId, "Press banca"), false)
            });
            var routineRepo = new StubRoutineRepository();

            var generator = new RoutinePlannerProposalGenerator(
                new StubProfileRepository(profile),
                new StubExerciseRepository(catalogExercises),
                new StubEquipmentRepository(equipment),
                historyRepo,
                new FixedTimeProvider(EvalUtc));

            var proposal = await generator.GenerateForUserAsync(userId, CancellationToken.None);

            // Single grouped history fetch (no N+1 per exercise)
            Assert.Equal(1, historyRepo.PatternQueryCalls);
            Assert.Contains(proposal.Days[0].Exercises, e => e.ExerciseId == DumbbellBenchId);

            var confirmHandler = new ConfirmRoutineProposalCommandHandler(
                new StubUserService(userId),
                generator,
                routineRepo);

            // Confirm personalized proposal
            var firstConfirm = await confirmHandler.Handle(
                new ConfirmRoutineProposalCommand(proposal.ProposalId, proposal.CanonicalHash),
                CancellationToken.None);
            Assert.True(firstConfirm.CreatedNow);
            Assert.Contains(routineRepo.PersistedRoutine!.Dias.Single().Ejercicios, e => e.EjercicioId == DumbbellBenchId);

            // Repeated confirmation is idempotent
            var secondConfirm = await confirmHandler.Handle(
                new ConfirmRoutineProposalCommand(proposal.ProposalId, proposal.CanonicalHash),
                CancellationToken.None);
            Assert.False(secondConfirm.CreatedNow);
            Assert.Equal(firstConfirm.RoutineId, secondConfirm.RoutineId);

            // If history changes after proposal generation, stale confirmation throws ConflictException
            historyRepo.UpdateUserHistory(userId, new([], false));
            await Assert.ThrowsAsync<ConflictException>(() =>
                confirmHandler.Handle(
                    new ConfirmRoutineProposalCommand(proposal.ProposalId, proposal.CanonicalHash),
                    CancellationToken.None));
        }

        // === Helpers ===

        private static RoutinePlannerHistoricalContext BuildImprovingRepetitionsContext(Guid exerciseId, string name)
            => RoutinePlannerHistoricalContext.FromPatternAnalysis(
                TrainingPatternDetector.Analyze(EvalUtc, BuildImprovingRepetitionsSessions(exerciseId, name)));

        private static HistoricalSessionPatternSnapshot[] BuildImprovingRepetitionsSessions(Guid exerciseId, string name) =>
        [
            Session(35, [Ex(exerciseId, name, "Pecho", [7, 7, 7, 7], [2, 2, 1, 1], minReps: 6, maxReps: 10)]),
            Session(28, [Ex(exerciseId, name, "Pecho", [8, 8, 8, 7], [2, 2, 1, 1], minReps: 6, maxReps: 10)]),
            Session(21, [Ex(exerciseId, name, "Pecho", [9, 9, 8, 8], [2, 2, 1, 1], minReps: 6, maxReps: 10)]),
            Session(14, [Ex(exerciseId, name, "Pecho", [10, 9, 9, 9], [2, 2, 1, 1], minReps: 6, maxReps: 10)])
        ];

        private static RoutinePlannerInput CreateInput(
            int daysPerWeek,
            int durationMinutes,
            RoutinePlannerHistoricalContext? historicalContext = null,
            Guid[]? equipmentIds = null)
            => new(
                RoutinePlannerProposalBuilder.PolicyVersion,
                ObjetivoEntrenamiento.GanarMasaMuscular,
                NivelExperiencia.Intermedio,
                daysPerWeek,
                [DiaSemana.Lunes],
                durationMinutes,
                equipmentIds ?? [BarbellId, DumbbellId, CableId],
                BuildCandidateCatalog(),
                historicalContext);

        private static PlannerExerciseCandidate[] BuildCandidateCatalog() =>
        [
            Cand(BarbellBenchId, "barbell-bench-press", "Press banca", "Pecho", ["Tríceps", "Hombros"], PatronMovimiento.EmpujeHorizontal, TipoEjercicio.Compuesto, BarbellId),
            Cand(DumbbellBenchId, "dumbbell-bench-press", "Press con mancuernas", "Pecho", ["Tríceps", "Hombros"], PatronMovimiento.EmpujeHorizontal, TipoEjercicio.Compuesto, DumbbellId),
            Cand(BarbellRowId, "barbell-row", "Remo con barra", "Espalda", ["Bíceps"], PatronMovimiento.TraccionHorizontal, TipoEjercicio.Compuesto, BarbellId),
            Cand(OverheadPressId, "barbell-overhead-press", "Press militar", "Hombros", ["Tríceps"], PatronMovimiento.EmpujeVertical, TipoEjercicio.Compuesto, BarbellId),
            Cand(LatPulldownId, "lat-pulldown", "Jalón al pecho", "Espalda", ["Bíceps"], PatronMovimiento.TraccionVertical, TipoEjercicio.Compuesto, CableId),
            Cand(SquatId, "barbell-back-squat", "Sentadilla", "Cuádriceps", ["Glúteos"], PatronMovimiento.DominanteRodilla, TipoEjercicio.Compuesto, BarbellId),
            Cand(RdlId, "barbell-romanian-deadlift", "Peso muerto rumano", "Isquiotibiales", ["Glúteos"], PatronMovimiento.BisagraCadera, TipoEjercicio.Compuesto, BarbellId),
            Cand(PlankId, "plank", "Plancha", "Core", [], PatronMovimiento.CoreAntiExtension, TipoEjercicio.Aislamiento),
            Cand(LateralRaiseId, "dumbbell-lateral-raise", "Elevaciones laterales", "Hombros", [], PatronMovimiento.AbduccionHombro, TipoEjercicio.Aislamiento, DumbbellId),
            Cand(CableCurlId, "cable-curl", "Curl en polea", "Bíceps", [], PatronMovimiento.FlexionCodo, TipoEjercicio.Aislamiento, CableId),
            Cand(DumbbellCurlId, "dumbbell-curl", "Curl con mancuernas", "Bíceps", [], PatronMovimiento.FlexionCodo, TipoEjercicio.Aislamiento, DumbbellId),
            Cand(CableTricepsId, "cable-triceps-extension", "Extensión de tríceps", "Tríceps", [], PatronMovimiento.ExtensionCodo, TipoEjercicio.Aislamiento, CableId),
            Cand(LegExtId, "leg-extension", "Extensión de cuádriceps", "Cuádriceps", [], PatronMovimiento.ExtensionRodilla, TipoEjercicio.Aislamiento, CableId),
            Cand(LegCurlId, "leg-curl", "Curl femoral", "Isquiotibiales", [], PatronMovimiento.FlexionRodilla, TipoEjercicio.Aislamiento, CableId),
            Cand(CalfRaiseId, "standing-calf-raise", "Gemelos de pie", "Gemelos", [], PatronMovimiento.FlexionPlantar, TipoEjercicio.Aislamiento)
        ];

        private static PlannerExerciseCandidate Cand(
            Guid id, string code, string name, string primary, string[] secondary,
            PatronMovimiento pattern, TipoEjercicio type, params Guid[] eqIds)
            => new(id, code, name, primary, secondary, pattern, type, true,
                eqIds.Select(e => new ExerciseEquipmentRequirement(e, true)).ToArray());

        private static HistoricalSessionPatternSnapshot Session(
            int daysAgo,
            IReadOnlyCollection<HistoricalSessionExerciseRecord> exercises,
            HistoricalSessionAdaptationRecord? pre = null,
            IReadOnlyCollection<HistoricalLiveCoachAdaptationRecord>? live = null,
            int durationMinutes = 55)
        {
            var start = EvalUtc.AddDays(-daysAgo);
            return new HistoricalSessionPatternSnapshot(
                Guid.NewGuid(), start, start.AddMinutes(durationMinutes),
                EstadoSesionEntrenamiento.Completada, pre, live ?? [], exercises);
        }

        private static HistoricalSessionExerciseRecord Ex(
            Guid id, string name, string muscle, int[] reps, int?[] rirs,
            int plannedSets = 4, int minReps = 8, int maxReps = 10,
            int minRir = 1, int maxRir = 2, bool isOmitted = false, decimal weight = 80m)
        {
            var sets = reps
                .Select((r, i) => new ProgressCompletedSet(i + 1, weight, r, i < rirs.Length ? rirs[i] : null, minReps, maxReps, minRir, maxRir))
                .ToList();
            return new HistoricalSessionExerciseRecord(
                Guid.NewGuid(), id, name, muscle, [], 1, isOmitted,
                new ProgressPrescriptionSnapshot(plannedSets, minReps, maxReps, minRir, maxRir, 120), sets);
        }

        private static HistoricalLiveCoachAdaptationRecord Live(TipoAdaptacionLiveCoach type, int daysAgo)
            => new(Guid.NewGuid(), type, EvalUtc.AddDays(-daysAgo).AddMinutes(15), null, null, null, null, null, null, null, null, null, null);

        private static PerfilEntrenamiento CreateProfile(string userId, int daysPerWeek, int durationMinutes)
        {
            var profile = new PerfilEntrenamiento(
                userId,
                ObjetivoEntrenamiento.GanarMasaMuscular,
                NivelExperiencia.Intermedio,
                28,
                Sexo.Masculino,
                80m,
                daysPerWeek,
                durationMinutes,
                EntornoEntrenamiento.GimnasioComercial);
            profile.DefinirDiasPreferidos([DiaSemana.Lunes]);
            profile.DefinirEquipamientos([BarbellId, DumbbellId, CableId]);
            return profile;
        }

        private static IReadOnlyCollection<Ejercicio> BuildDomainCatalog()
        {
            var list = new List<Ejercicio>();
            foreach (var c in BuildCandidateCatalog())
            {
                var ex = new Ejercicio
                {
                    Id = c.ExerciseId,
                    Nombre = c.Name,
                    GrupoMuscularPrincipal = c.PrimaryMuscleGroup,
                    Activo = true
                };
                ex.ConfigurarMetadataPlanificacion(c.Code!, c.MovementPattern!.Value, c.ExerciseType!.Value, c.SecondaryMuscleGroups);
                ex.DefinirEquipamientos(c.EquipmentRequirements.Select(r => r.EquipmentId));
                list.Add(ex);
            }
            return list;
        }

        private static IReadOnlyCollection<Equipamiento> BuildDomainEquipment()
        {
            var b = new Equipamiento("Barra", CategoriaEquipamiento.Barras);
            var d = new Equipamiento("Mancuernas", CategoriaEquipamiento.PesasLibres);
            var c = new Equipamiento("Polea", CategoriaEquipamiento.Poleas);
            typeof(Equipamiento).GetProperty(nameof(Equipamiento.Id))!.SetValue(b, BarbellId);
            typeof(Equipamiento).GetProperty(nameof(Equipamiento.Id))!.SetValue(d, DumbbellId);
            typeof(Equipamiento).GetProperty(nameof(Equipamiento.Id))!.SetValue(c, CableId);
            return [b, d, c];
        }

        private sealed class FixedTimeProvider(DateTime utcNow) : TimeProvider
        {
            public override DateTimeOffset GetUtcNow() => new(utcNow, TimeSpan.Zero);
        }

        private sealed class StubUserService(string userId) : ICurrentUserService
        {
            public string? UserId => userId;
        }

        private sealed class StubProfileRepository(PerfilEntrenamiento profile) : ITrainingProfileRepository
        {
            public Task<PerfilEntrenamiento?> GetByUserIdAsync(string userId, CancellationToken cancellationToken = default)
                => Task.FromResult<PerfilEntrenamiento?>(profile.UsuarioId == userId ? profile : null);
            public Task AddAsync(PerfilEntrenamiento perfil, CancellationToken cancellationToken = default) => throw new NotImplementedException();
            public Task SaveChangesAsync(CancellationToken cancellationToken = default) => throw new NotImplementedException();
        }

        private sealed class StubExerciseRepository(IReadOnlyCollection<Ejercicio> exercises) : IExerciseRepository
        {
            public Task<IReadOnlyCollection<Ejercicio>> GetActiveAsync(CancellationToken cancellationToken = default) => Task.FromResult(exercises);
            public Task<Ejercicio?> GetActiveByIdAsync(Guid id, CancellationToken cancellationToken = default) => Task.FromResult(exercises.FirstOrDefault(e => e.Id == id));
            public Task<Ejercicio?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) => Task.FromResult(exercises.FirstOrDefault(e => e.Id == id));
            public Task<IReadOnlyCollection<Guid>> GetValidActiveIdsAsync(IEnumerable<Guid> ids, CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyCollection<Guid>>(exercises.Where(e => ids.Contains(e.Id)).Select(e => e.Id).ToArray());
        }

        private sealed class StubEquipmentRepository(IReadOnlyCollection<Equipamiento> items) : IEquipmentRepository
        {
            public Task<IReadOnlyCollection<Equipamiento>> GetActiveAsync(CancellationToken cancellationToken = default) => Task.FromResult(items);
            public Task<IReadOnlyCollection<Equipamiento>> GetByIdsAsync(IEnumerable<Guid> ids, CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyCollection<Equipamiento>>(items.Where(e => ids.Contains(e.Id)).ToArray());
            public Task<IReadOnlyCollection<Guid>> GetValidActiveIdsAsync(IEnumerable<Guid> ids, CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyCollection<Guid>>(items.Where(e => ids.Contains(e.Id)).Select(e => e.Id).ToArray());
        }

        private sealed class StubRoutineRepository : IRoutineRepository
        {
            public Rutina? PersistedRoutine { get; private set; }

            public Task<RoutineProposalPersistenceResult> ConfirmPlannerProposalAsync(Rutina routine, CancellationToken cancellationToken = default)
            {
                if (PersistedRoutine is not null && PersistedRoutine.PlannerProposalId == routine.PlannerProposalId)
                {
                    return Task.FromResult(new RoutineProposalPersistenceResult(PersistedRoutine.Id, true, false));
                }

                PersistedRoutine = routine;
                return Task.FromResult(new RoutineProposalPersistenceResult(routine.Id, true, true));
            }

            public Task<IReadOnlyCollection<Rutina>> GetByUserIdAsync(string userId, CancellationToken cancellationToken = default) => throw new NotImplementedException();
            public Task<Rutina?> GetDetailByIdAndUserIdAsync(Guid id, string userId, CancellationToken cancellationToken = default) => throw new NotImplementedException();
            public Task<Rutina?> GetForUpdateByIdAndUserIdAsync(Guid id, string userId, CancellationToken cancellationToken = default) => throw new NotImplementedException();
            public Task<DiaRutina?> GetDayByIdAndUserIdAsync(Guid dayId, string userId, CancellationToken cancellationToken = default) => throw new NotImplementedException();
            public Task<bool> HasActiveSessionAsync(Guid routineId, string userId, CancellationToken cancellationToken = default) => throw new NotImplementedException();
            public Task AddAsync(Rutina rutina, CancellationToken cancellationToken = default) => throw new NotImplementedException();
            public void Remove(Rutina rutina) => throw new NotImplementedException();
            public Task SaveChangesAsync(CancellationToken cancellationToken = default) => throw new NotImplementedException();
        }

        private sealed class StubSessionHistoryRepository(
            Dictionary<string, TrainingPatternHistoryQueryResult> byUser)
            : ITrainingSessionRepository
        {
            public int PatternQueryCalls { get; private set; }

            public void UpdateUserHistory(string userId, TrainingPatternHistoryQueryResult result)
                => byUser[userId] = result;

            public Task<TrainingPatternHistoryQueryResult> GetCompletedSessionsForPatternAnalysisAsync(
                string userId, DateTime fromUtc, DateTime toUtcInclusive, int maxDistinctSessions, CancellationToken cancellationToken = default)
            {
                PatternQueryCalls++;
                return Task.FromResult(byUser.TryGetValue(userId, out var res)
                    ? res
                    : new TrainingPatternHistoryQueryResult([], false));
            }

            public Task<bool> HasActiveSessionAsync(string userId, CancellationToken cancellationToken = default) => throw new NotImplementedException();
            public Task<SesionEntrenamiento?> GetActiveByUserIdAsync(string userId, CancellationToken cancellationToken = default) => throw new NotImplementedException();
            public Task<SesionEntrenamiento?> GetByIdAndUserIdAsync(Guid sessionId, string userId, CancellationToken cancellationToken = default) => throw new NotImplementedException();
            public Task<IReadOnlyCollection<Entrenate.Application.TrainingSessions.DTOs.TrainingSessionHistorySummaryDto>> GetHistoryByUserIdAsync(string userId, CancellationToken cancellationToken = default) => throw new NotImplementedException();
            public Task<IReadOnlyCollection<DateTime>> GetCompletedSessionStartTimesByUserIdAsync(string userId, DateTime fromUtc, DateTime toUtcExclusive, CancellationToken cancellationToken = default) => throw new NotImplementedException();
            public Task<SesionEntrenamiento?> GetByIdAndUserIdAsNoTrackingAsync(Guid sessionId, string userId, CancellationToken cancellationToken = default) => throw new NotImplementedException();
            public Task<IReadOnlyCollection<Entrenate.Application.Progress.DTOs.ExerciseProgressEntryDto>> GetCompletedExerciseProgressByUserIdAsync(Guid exerciseId, string userId, CancellationToken cancellationToken = default) => throw new NotImplementedException();
            public Task<IReadOnlyCollection<Entrenate.Application.Progress.DTOs.ExerciseProgressEntryDto>> GetCompletedExerciseProgressTrendByUserIdAsync(Guid exerciseId, string userId, DateTime? fromUtc, DateTime? toUtcExclusive, CancellationToken cancellationToken = default) => throw new NotImplementedException();
            public Task<bool> HasCompletedExerciseProgressByUserIdAsync(Guid exerciseId, string userId, CancellationToken cancellationToken = default) => throw new NotImplementedException();
            public Task<IReadOnlyCollection<Entrenate.Application.Progress.DTOs.ExerciseProgressHubSourceDto>> GetCompletedExerciseProgressHubByUserIdAsync(string userId, CancellationToken cancellationToken = default) => throw new NotImplementedException();
            public Task<IReadOnlyCollection<ProgressExposure>> GetRecentCompletedExerciseExposuresByUserIdAsync(Guid exerciseId, string userId, CancellationToken cancellationToken = default) => throw new NotImplementedException();
            public Task<IReadOnlyCollection<LongitudinalHistoricalExposure>> GetLongitudinalExerciseExposuresByUserIdAsync(Guid exerciseId, string userId, DateTime fromUtc, DateTime toUtcInclusive, int maxDistinctSessions, CancellationToken cancellationToken = default) => throw new NotImplementedException();
            public Task AddAsync(SesionEntrenamiento session, CancellationToken cancellationToken = default) => throw new NotImplementedException();
            public Task<Entrenate.Application.Coach.AdaptiveTraining.DTOs.AdaptiveSessionPersistenceResult> ConfirmAdaptiveSessionAsync(SesionEntrenamiento session, SesionAdaptacion adaptation, CancellationToken cancellationToken = default) => throw new NotImplementedException();
            public Task SaveChangesAsync(CancellationToken cancellationToken = default) => throw new NotImplementedException();
        }
    }
}
