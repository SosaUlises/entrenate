using Entrenate.Application.Coach.Longitudinal;
using Entrenate.Application.Coach.Longitudinal.Queries.AnalyzeTrainingPatterns;
using Entrenate.Application.Coach.Progress.Analysis;
using Entrenate.Application.Coach.Progress.Recommendations;
using Entrenate.Application.Common.Interfaces;
using Entrenate.Domain.Entidades;
using Entrenate.Domain.Enums;
using Xunit;

namespace Entrenate.Application.UnitTests.Coach.Longitudinal
{
    public sealed class TrainingPatternDetectorTests
    {
        private static readonly Guid BenchId = Guid.Parse("30000000-0000-0000-0000-000000000001");
        private static readonly Guid TricepsId = Guid.Parse("30000000-0000-0000-0000-000000000002");
        private static readonly Guid PushUpId = Guid.Parse("30000000-0000-0000-0000-000000000003");
        private static readonly DateTime EvalUtc = new(2026, 11, 30, 12, 0, 0, DateTimeKind.Utc);

        // === RECURRENCE (1-7) ===

        [Fact]
        public void Case01_SingleOccurrence_DoesNotCreateRecurringPattern()
        {
            var sessions = new[]
            {
                Session(21, [Bench(reps: [6, 6, 8, 8], rirs: [2, 2, 2, 2])]),
                Session(14, [Bench(reps: [9, 9, 9, 9], rirs: [2, 2, 2, 2])]),
                Session(7, [Bench(reps: [9, 9, 9, 9], rirs: [2, 2, 2, 2])])
            };

            var result = TrainingPatternDetector.Analyze(EvalUtc, sessions);

            Assert.DoesNotContain(result.DetectedPatterns, p => p.Type == TrainingPatternType.RecurringMissedRepetitions);
        }

        [Fact]
        public void Case02_TwoOccurrencesWithInsufficientDenominator_DoesNotCreatePattern()
        {
            var sessions = new[]
            {
                Session(14, [Bench(reps: [6, 6, 6, 6], rirs: [2, 2, 2, 2])]),
                Session(7, [Bench(reps: [6, 6, 6, 6], rirs: [2, 2, 2, 2])])
            };

            var result = TrainingPatternDetector.Analyze(EvalUtc, sessions);

            Assert.Empty(result.DetectedPatterns);
        }

        [Fact]
        public void Case03_ProportionBelowThreshold_DoesNotCreatePattern()
        {
            var sessions = new[]
            {
                Session(28, [Bench(reps: [6, 6, 6, 6], rirs: [2, 2, 2, 2])]),
                Session(21, [Bench(reps: [6, 6, 6, 6], rirs: [2, 2, 2, 2])]),
                Session(14, [Bench(reps: [9, 9, 9, 9], rirs: [2, 2, 2, 2])]),
                Session(7, [Bench(reps: [9, 9, 9, 9], rirs: [2, 2, 2, 2])]),
                Session(2, [Bench(reps: [9, 9, 9, 9], rirs: [2, 2, 2, 2])])
            };

            var result = TrainingPatternDetector.Analyze(EvalUtc, sessions);

            Assert.DoesNotContain(result.DetectedPatterns, p => p.Type == TrainingPatternType.RecurringMissedRepetitions);
        }

        [Fact]
        public void Case04_ProportionExactlyAtThreshold_DetectsPattern()
        {
            var sessions = new[]
            {
                Session(21, [Bench(reps: [6, 6, 6, 6], rirs: [2, 2, 2, 2])]),
                Session(14, [Bench(reps: [6, 6, 6, 6], rirs: [2, 2, 2, 2])]),
                Session(7, [Bench(reps: [9, 9, 9, 9], rirs: [2, 2, 2, 2])]),
                Session(2, [Bench(reps: [9, 9, 9, 9], rirs: [2, 2, 2, 2])])
            };

            var result = TrainingPatternDetector.Analyze(EvalUtc, sessions);

            var pattern = Assert.Single(result.DetectedPatterns, p => p.Type == TrainingPatternType.RecurringMissedRepetitions);
            Assert.Equal(2, pattern.OccurrenceCount);
            Assert.Equal(4, pattern.EvaluableOpportunities);
            Assert.Equal(0.5m, pattern.OccurrenceRatio);
            Assert.Equal(EvidenceLevel.Medium, pattern.EvidenceLevel);
        }

        [Fact]
        public void Case05_SustainedRecurringPattern_ReceivesHighEvidenceLevel()
        {
            var sessions = new[]
            {
                Session(28, [Bench(reps: [6, 6, 6, 6], rirs: [2, 2, 2, 2])]),
                Session(21, [Bench(reps: [6, 6, 6, 6], rirs: [2, 2, 2, 2])]),
                Session(14, [Bench(reps: [9, 9, 9, 9], rirs: [2, 2, 2, 2])]),
                Session(7, [Bench(reps: [6, 6, 6, 6], rirs: [2, 2, 2, 2])]),
                Session(2, [Bench(reps: [9, 9, 9, 9], rirs: [2, 2, 2, 2])])
            };

            var result = TrainingPatternDetector.Analyze(EvalUtc, sessions);

            var pattern = Assert.Single(result.DetectedPatterns, p => p.Type == TrainingPatternType.RecurringMissedRepetitions);
            Assert.Equal(3, pattern.OccurrenceCount);
            Assert.Equal(5, pattern.EvaluableOpportunities);
            Assert.Equal(0.6m, pattern.OccurrenceRatio);
            Assert.Equal(EvidenceLevel.High, pattern.EvidenceLevel);
        }

        [Fact]
        public void Case06_MultipleOccurrencesWithinOneSession_CountedAsSingleSessionOpportunity()
        {
            var sessions = new[]
            {
                Session(14, [Bench(reps: [6, 6, 6, 6], rirs: [2, 2, 2, 2], order: 1), Bench(reps: [6, 6, 6, 6], rirs: [2, 2, 2, 2], order: 2)]),
                Session(7, [Bench(reps: [9, 9, 9, 9], rirs: [2, 2, 2, 2])]),
                Session(2, [Bench(reps: [9, 9, 9, 9], rirs: [2, 2, 2, 2])])
            };

            var result = TrainingPatternDetector.Analyze(EvalUtc, sessions);

            Assert.DoesNotContain(result.DetectedPatterns, p => p.Type == TrainingPatternType.RecurringMissedRepetitions);
            Assert.Contains(TrainingPatternReasonCode.MultipleExerciseAppearancesInSameSessionCollapsed, result.ReasonCodes);
        }

        [Fact]
        public void Case07_MultipleSimultaneousPatterns_CoexistWithoutOverwritingEachOther()
        {
            var sessions = new[]
            {
                Session(21, [Bench(reps: [6, 6, 6, 6], rirs: [0, 0, 0, 0]), Triceps(isOmitted: true)], live: [Live(TipoAdaptacionLiveCoach.Tiempo, 21)]),
                Session(14, [Bench(reps: [6, 6, 6, 6], rirs: [0, 0, 0, 0]), Triceps(isOmitted: true)], live: [Live(TipoAdaptacionLiveCoach.Tiempo, 14)]),
                Session(7, [Bench(reps: [6, 6, 6, 6], rirs: [0, 0, 0, 0]), Triceps(isOmitted: false)])
            };

            var result = TrainingPatternDetector.Analyze(EvalUtc, sessions);

            Assert.Contains(result.DetectedPatterns, p => p.Type == TrainingPatternType.RecurringMissedRepetitions);
            Assert.Contains(result.DetectedPatterns, p => p.Type == TrainingPatternType.RecurringExcessiveEffort);
            Assert.Contains(result.DetectedPatterns, p => p.Type == TrainingPatternType.RecurringExerciseOmission);
            Assert.Contains(result.DetectedPatterns, p => p.Type == TrainingPatternType.RecurringTimeConstraints);
            Assert.Contains(result.DetectedPatterns, p => p.Type == TrainingPatternType.RecurringTrainingAdaptations);
        }

        // === PERFORMANCE (8-14) ===

        [Fact]
        public void Case08_RecurringMissedRepetitions_BenchPressPromptExample3Of5()
        {
            var sessions = new[]
            {
                Session(30, [Bench(reps: [7, 7, 8, 8], rirs: [2, 2, 2, 2])]), // 2/4 missed -> affected
                Session(23, [Bench(reps: [7, 7, 7, 8], rirs: [2, 2, 2, 2])]), // affected
                Session(16, [Bench(reps: [9, 9, 8, 8], rirs: [2, 2, 2, 2])]), // met
                Session(9, [Bench(reps: [6, 7, 8, 8], rirs: [2, 2, 2, 2])]),  // affected
                Session(2, [Bench(reps: [9, 9, 9, 8], rirs: [2, 2, 2, 2])])   // met
            };

            var result = TrainingPatternDetector.Analyze(EvalUtc, sessions);
            var pattern = Assert.Single(result.DetectedPatterns, p => p.Type == TrainingPatternType.RecurringMissedRepetitions);

            Assert.Equal(3, pattern.OccurrenceCount);
            Assert.Equal(5, pattern.EvaluableOpportunities);
            Assert.Equal(BenchId, pattern.ExerciseId);
        }

        [Fact]
        public void Case09_HistoricalPrescriptionAdaptation_EvaluatesPreAdaptationSetsAgainstOriginalSnapshot()
        {
            // Session where sets 1-2 were 7 reps against 8-10 (missed), then adapted to 6-8 for sets 3-4 (met) -> 2/4 missed = affected
            HistoricalSessionExerciseRecord AdaptedBench() => new(
                Guid.NewGuid(), BenchId, "Press banca", "Pecho", ["Tríceps", "Hombros"], 1, false,
                new ProgressPrescriptionSnapshot(4, 6, 8, 1, 2, 120),
                [
                    new ProgressCompletedSet(1, 100m, 7, 1, 8, 10, 1, 2),
                    new ProgressCompletedSet(2, 100m, 7, 1, 8, 10, 1, 2),
                    new ProgressCompletedSet(3, 100m, 7, 1, 6, 8, 1, 2),
                    new ProgressCompletedSet(4, 100m, 8, 1, 6, 8, 1, 2)
                ]);

            var sessions = new[]
            {
                Session(21, [AdaptedBench()]),
                Session(14, [AdaptedBench()]),
                Session(7, [Bench(reps: [9, 9, 9, 9], rirs: [2, 2, 2, 2])])
            };

            var result = TrainingPatternDetector.Analyze(EvalUtc, sessions);

            var pattern = Assert.Single(result.DetectedPatterns, p => p.Type == TrainingPatternType.RecurringMissedRepetitions);
            Assert.Equal(2, pattern.OccurrenceCount);
            Assert.Equal(3, pattern.EvaluableOpportunities);
        }

        [Fact]
        public void Case10_RecurringExcessiveEffort_DetectedSeparatelyFromRepsAndReportedFatigue()
        {
            var sessions = new[]
            {
                Session(21, [Bench(reps: [9, 9, 9, 9], rirs: [0, 0, 1, 1])]), // 2/4 harder than RIR 1-2
                Session(14, [Bench(reps: [9, 9, 9, 9], rirs: [0, 0, 0, 1])]),
                Session(7, [Bench(reps: [9, 9, 9, 9], rirs: [2, 2, 2, 2])])
            };

            var result = TrainingPatternDetector.Analyze(EvalUtc, sessions);

            Assert.Contains(result.DetectedPatterns, p => p.Type == TrainingPatternType.RecurringExcessiveEffort);
            Assert.DoesNotContain(result.DetectedPatterns, p => p.Type == TrainingPatternType.RecurringMissedRepetitions);
            Assert.DoesNotContain(result.DetectedPatterns, p => p.Type == TrainingPatternType.RecurringReportedFatigue);
        }

        [Fact]
        public void Case11_UnknownRir_NeverTreatedAsZeroOrExcessiveEffort()
        {
            var sessions = new[]
            {
                Session(21, [Bench(reps: [9, 9, 9, 9], rirs: [null, null, null, null])]),
                Session(14, [Bench(reps: [9, 9, 9, 9], rirs: [null, null, null, null])]),
                Session(7, [Bench(reps: [9, 9, 9, 9], rirs: [null, null, null, null])])
            };

            var result = TrainingPatternDetector.Analyze(EvalUtc, sessions);

            Assert.DoesNotContain(result.DetectedPatterns, p => p.Type == TrainingPatternType.RecurringExcessiveEffort);
            Assert.Equal(0, Assert.Single(result.ExerciseEvidence).RirEvaluableSessions);
        }

        [Fact]
        public void Case12_InsufficientRirCoverageBelow50Percent_ExcludesSessionFromEffortPattern()
        {
            var sessions = new[]
            {
                Session(21, [Bench(reps: [9, 9, 9, 9], rirs: [0, null, null, null])]), // 25% coverage
                Session(14, [Bench(reps: [9, 9, 9, 9], rirs: [0, null, null, null])]),
                Session(7, [Bench(reps: [9, 9, 9, 9], rirs: [0, null, null, null])])
            };

            var result = TrainingPatternDetector.Analyze(EvalUtc, sessions);

            Assert.DoesNotContain(result.DetectedPatterns, p => p.Type == TrainingPatternType.RecurringExcessiveEffort);
            Assert.Equal(0, Assert.Single(result.ExerciseEvidence).RirEvaluableSessions);
        }

        [Fact]
        public void Case13_LegacyFallbackEvidence_FlaggedAndCappedAtLowEvidence()
        {
            var sessions = new[]
            {
                Session(28, [Bench(reps: [6, 6, 6, 6], rirs: [2, 2, 2, 2], includeSetSnapshots: false)]),
                Session(21, [Bench(reps: [6, 6, 6, 6], rirs: [2, 2, 2, 2], includeSetSnapshots: false)]),
                Session(14, [Bench(reps: [6, 6, 6, 6], rirs: [2, 2, 2, 2], includeSetSnapshots: false)]),
                Session(7, [Bench(reps: [9, 9, 9, 9], rirs: [2, 2, 2, 2], includeSetSnapshots: false)])
            };

            var result = TrainingPatternDetector.Analyze(EvalUtc, sessions);
            var pattern = Assert.Single(result.DetectedPatterns, p => p.Type == TrainingPatternType.RecurringMissedRepetitions);

            Assert.Equal(EvidenceLevel.Low, pattern.EvidenceLevel);
            Assert.Contains(TrainingPatternReasonCode.LegacyFallbackEvidencePresent, pattern.ReasonCodes);
        }

        [Fact]
        public void Case14_ZeroLoadBodyweightExercise_EvaluatesRepPatternsNormally()
        {
            var sessions = new[]
            {
                Session(21, [Bodyweight(reps: [6, 6, 6], rirs: [2, 2, 2])]),
                Session(14, [Bodyweight(reps: [6, 6, 6], rirs: [2, 2, 2])]),
                Session(7, [Bodyweight(reps: [10, 10, 10], rirs: [2, 2, 2])])
            };

            var result = TrainingPatternDetector.Analyze(EvalUtc, sessions);

            var pattern = Assert.Single(result.DetectedPatterns, p => p.Type == TrainingPatternType.RecurringMissedRepetitions);
            Assert.Equal(PushUpId, pattern.ExerciseId);
        }

        // === OMISSIONS (15-20) ===

        [Fact]
        public void Case15_ExplicitRecurringOmission_TricepsPromptExample3Of5()
        {
            var sessions = new[]
            {
                Session(28, [Triceps(isOmitted: true)]),
                Session(21, [Triceps(isOmitted: true)]),
                Session(14, [Triceps(isOmitted: false)]),
                Session(7, [Triceps(isOmitted: true)]),
                Session(2, [Triceps(isOmitted: false)])
            };

            var result = TrainingPatternDetector.Analyze(EvalUtc, sessions);
            var pattern = Assert.Single(result.DetectedPatterns, p => p.Type == TrainingPatternType.RecurringExerciseOmission);

            Assert.Equal(3, pattern.OccurrenceCount);
            Assert.Equal(5, pattern.EvaluableOpportunities);
            Assert.Equal(0.6m, pattern.OccurrenceRatio);
            Assert.Equal(EvidenceLevel.High, pattern.EvidenceLevel);
        }

        [Fact]
        public void Case16_ExerciseNotIncludedInSession_NotCountedAsOmission()
        {
            var sessions = new[]
            {
                Session(28, [Bench(reps: [9, 9, 9, 9], rirs: [2, 2, 2, 2])]), // Triceps absent
                Session(21, [Bench(reps: [9, 9, 9, 9], rirs: [2, 2, 2, 2])]), // Triceps absent
                Session(14, [Bench(reps: [9, 9, 9, 9], rirs: [2, 2, 2, 2]), Triceps(isOmitted: true)]),
                Session(7, [Bench(reps: [9, 9, 9, 9], rirs: [2, 2, 2, 2]), Triceps(isOmitted: true)])
            };

            var result = TrainingPatternDetector.Analyze(EvalUtc, sessions);

            // Triceps only appeared in 2 sessions (<3 opportunities)
            Assert.DoesNotContain(result.DetectedPatterns, p => p.Type == TrainingPatternType.RecurringExerciseOmission);
            Assert.Equal(2, result.ExerciseEvidence.Single(e => e.ExerciseId == TricepsId).SessionsPresent);
        }

        [Fact]
        public void Case17_PartiallyCompletedExercise_DistinguishedFromOmission()
        {
            var sessions = new[]
            {
                Session(21, [Triceps(isOmitted: false, reps: [10])]),
                Session(14, [Triceps(isOmitted: false, reps: [10])]),
                Session(7, [Triceps(isOmitted: false, reps: [10])])
            };

            var result = TrainingPatternDetector.Analyze(EvalUtc, sessions);

            Assert.DoesNotContain(result.DetectedPatterns, p => p.Type == TrainingPatternType.RecurringExerciseOmission);
            Assert.Equal(0, result.WorkloadSummary.OmittedExerciseCount);
            Assert.Equal(3, result.WorkloadSummary.PartiallyCompletedExerciseCount);
        }

        [Fact]
        public void Case18_ReactivatedExerciseWithOmitidoFalse_NotCountedAsOmitted()
        {
            var sessions = new[]
            {
                Session(21, [Triceps(isOmitted: false, reps: [10, 10, 10])]),
                Session(14, [Triceps(isOmitted: true, reps: [])]),
                Session(7, [Triceps(isOmitted: false, reps: [10, 10, 10])])
            };

            var result = TrainingPatternDetector.Analyze(EvalUtc, sessions);

            Assert.DoesNotContain(result.DetectedPatterns, p => p.Type == TrainingPatternType.RecurringExerciseOmission);
            Assert.Equal(1, Assert.Single(result.ExerciseEvidence).ExplicitOmissions);
        }

        [Fact]
        public void Case19_OmissionPattern_AlwaysReportsUnknownReasonWithoutInventingCause()
        {
            var sessions = new[]
            {
                Session(21, [Triceps(isOmitted: true)]),
                Session(14, [Triceps(isOmitted: true)]),
                Session(7, [Triceps(isOmitted: false)])
            };

            var result = TrainingPatternDetector.Analyze(EvalUtc, sessions);
            var pattern = Assert.Single(result.DetectedPatterns, p => p.Type == TrainingPatternType.RecurringExerciseOmission);

            Assert.Contains(TrainingPatternReasonCode.OmissionReasonUnknown, pattern.ReasonCodes);
            Assert.Contains(pattern.Limitations, l => l.Contains("no se persiste", StringComparison.OrdinalIgnoreCase));
        }

        [Fact]
        public void Case20_MultipleOmittedAppearancesInSameSession_CollapsedToOneOpportunity()
        {
            var sessions = new[]
            {
                Session(21, [Triceps(isOmitted: true, order: 1), Triceps(isOmitted: true, order: 2)]),
                Session(14, [Triceps(isOmitted: false)]),
                Session(7, [Triceps(isOmitted: false)])
            };

            var result = TrainingPatternDetector.Analyze(EvalUtc, sessions);

            Assert.DoesNotContain(result.DetectedPatterns, p => p.Type == TrainingPatternType.RecurringExerciseOmission);
            Assert.Equal(1, Assert.Single(result.ExerciseEvidence).ExplicitOmissions);
            Assert.Equal(3, Assert.Single(result.ExerciseEvidence).SessionsPresent);
        }

        // === ADAPTATIONS (21-28) ===

        [Fact]
        public void Case21_RecurringTimeConstraints_DetectedFromExplicitPreAndLiveTimeAudits()
        {
            var preTime = new HistoricalSessionAdaptationRecord(
                Guid.NewGuid(), AvailableMinutes: 35, PreferenciaEsfuerzoSesion.Normal, EvalUtc.AddDays(-21),
                [new HistoricalPreSessionChangeRecord(TipoCambioAdaptacionSesion.SeriesReducidasPorTiempo, BenchId, BenchId, 4, 3, null)]);

            var sessions = new[]
            {
                Session(21, [Bench(reps: [9, 9, 9], rirs: [2, 2, 2], plannedSets: 3)], pre: preTime),
                Session(14, [Bench(reps: [9, 9, 9, 9], rirs: [2, 2, 2, 2])], live: [Live(TipoAdaptacionLiveCoach.Tiempo, 14)]),
                Session(7, [Bench(reps: [9, 9, 9, 9], rirs: [2, 2, 2, 2])])
            };

            var result = TrainingPatternDetector.Analyze(EvalUtc, sessions);
            var pattern = Assert.Single(result.DetectedPatterns, p => p.Type == TrainingPatternType.RecurringTimeConstraints);

            Assert.Equal(2, pattern.OccurrenceCount);
            Assert.Equal(3, pattern.EvaluableOpportunities);
            Assert.Contains(TrainingPatternReasonCode.TimeConstraintExplicitlyAudited, pattern.ReasonCodes);
        }

        [Fact]
        public void Case22_RecurringReportedFatigue_DetectedOnlyFromExplicitFatigueAudit()
        {
            var sessions = new[]
            {
                Session(21, [Bench(reps: [9, 9, 9, 9], rirs: [2, 2, 2, 2])], live: [Live(TipoAdaptacionLiveCoach.Fatiga, 21)]),
                Session(14, [Bench(reps: [9, 9, 9, 9], rirs: [2, 2, 2, 2])], live: [Live(TipoAdaptacionLiveCoach.Fatiga, 14)]),
                Session(7, [Bench(reps: [9, 9, 9, 9], rirs: [2, 2, 2, 2])])
            };

            var result = TrainingPatternDetector.Analyze(EvalUtc, sessions);
            var pattern = Assert.Single(result.DetectedPatterns, p => p.Type == TrainingPatternType.RecurringReportedFatigue);

            Assert.Equal(2, pattern.OccurrenceCount);
            Assert.Contains(TrainingPatternReasonCode.ReportedFatigueExplicitlyAudited, pattern.ReasonCodes);
        }

        [Fact]
        public void Case23_PerformanceOnlyAdaptation_NotAttributedToReportedFatigueOrTime()
        {
            var sessions = new[]
            {
                Session(21, [Bench(reps: [9, 9, 9, 9], rirs: [2, 2, 2, 2])], live: [Live(TipoAdaptacionLiveCoach.Rendimiento, 21)]),
                Session(14, [Bench(reps: [9, 9, 9, 9], rirs: [2, 2, 2, 2])], live: [Live(TipoAdaptacionLiveCoach.Rendimiento, 14)]),
                Session(7, [Bench(reps: [9, 9, 9, 9], rirs: [2, 2, 2, 2])])
            };

            var result = TrainingPatternDetector.Analyze(EvalUtc, sessions);

            Assert.DoesNotContain(result.DetectedPatterns, p => p.Type == TrainingPatternType.RecurringReportedFatigue);
            Assert.DoesNotContain(result.DetectedPatterns, p => p.Type == TrainingPatternType.RecurringTimeConstraints);
            Assert.Contains(result.DetectedPatterns, p => p.Type == TrainingPatternType.RecurringTrainingAdaptations);
            Assert.Equal(2, result.AdaptationSummary.PerformanceAdaptationSessions);
        }

        [Fact]
        public void Case24_CombinedAdaptationWithoutComponentBreakdown_NotAttributedToTimeOrFatigue()
        {
            var sessions = new[]
            {
                Session(21, [Bench(reps: [9, 9, 9, 9], rirs: [2, 2, 2, 2])], live: [Live(TipoAdaptacionLiveCoach.Combinada, 21)]),
                Session(14, [Bench(reps: [9, 9, 9, 9], rirs: [2, 2, 2, 2])], live: [Live(TipoAdaptacionLiveCoach.Combinada, 14)]),
                Session(7, [Bench(reps: [9, 9, 9, 9], rirs: [2, 2, 2, 2])])
            };

            var result = TrainingPatternDetector.Analyze(EvalUtc, sessions);

            Assert.DoesNotContain(result.DetectedPatterns, p => p.Type == TrainingPatternType.RecurringTimeConstraints);
            Assert.DoesNotContain(result.DetectedPatterns, p => p.Type == TrainingPatternType.RecurringReportedFatigue);
            Assert.Contains(TrainingPatternReasonCode.CombinedAdaptationWithoutComponentBreakdown, result.ReasonCodes);
            Assert.Equal(2, result.AdaptationSummary.CombinedAdaptationSessions);
        }

        [Fact]
        public void Case25_UnappliedProposedAdaptation_NotPresentInPersistedHistoryAndNotCounted()
        {
            // Short elapsed session (20 min) with no persisted adaptation -> must NOT infer time constraint
            var sessions = new[]
            {
                Session(21, [Bench(reps: [9, 9, 9, 9], rirs: [2, 2, 2, 2])], durationMinutes: 20),
                Session(14, [Bench(reps: [9, 9, 9, 9], rirs: [2, 2, 2, 2])], durationMinutes: 20),
                Session(7, [Bench(reps: [9, 9, 9, 9], rirs: [2, 2, 2, 2])], durationMinutes: 20)
            };

            var result = TrainingPatternDetector.Analyze(EvalUtc, sessions);

            Assert.Empty(result.DetectedPatterns);
            Assert.Equal(0, result.AdaptationSummary.TotalAdaptationEvents);
            Assert.Equal(20.0, result.WorkloadSummary.MedianObservedSessionDurationMinutes);
        }

        [Fact]
        public void Case26_MultipleAdaptationsInSameSession_CountedAsOneAffectedSession()
        {
            var sessions = new[]
            {
                Session(21, [Bench(reps: [9, 9, 9, 9], rirs: [2, 2, 2, 2])], live: [Live(TipoAdaptacionLiveCoach.Tiempo, 21), Live(TipoAdaptacionLiveCoach.Tiempo, 21)]),
                Session(14, [Bench(reps: [9, 9, 9, 9], rirs: [2, 2, 2, 2])]),
                Session(7, [Bench(reps: [9, 9, 9, 9], rirs: [2, 2, 2, 2])])
            };

            var result = TrainingPatternDetector.Analyze(EvalUtc, sessions);

            Assert.DoesNotContain(result.DetectedPatterns, p => p.Type == TrainingPatternType.RecurringTimeConstraints);
            Assert.Equal(2, result.AdaptationSummary.TotalAdaptationEvents);
            Assert.Equal(1, result.AdaptationSummary.TimeConstraintSessions);
            Assert.Contains(TrainingPatternReasonCode.MultipleEventsInSameSessionDeduplicated, result.ReasonCodes);
        }

        [Fact]
        public void Case27_SessionLevelAdaptation_NotAttributedToIndividualExercises()
        {
            var sessions = new[]
            {
                Session(21, [Bench(reps: [9, 9, 9, 9], rirs: [2, 2, 2, 2])], live: [Live(TipoAdaptacionLiveCoach.Tiempo, 21)]),
                Session(14, [Bench(reps: [9, 9, 9, 9], rirs: [2, 2, 2, 2])], live: [Live(TipoAdaptacionLiveCoach.Tiempo, 14)]),
                Session(7, [Bench(reps: [9, 9, 9, 9], rirs: [2, 2, 2, 2])])
            };

            var result = TrainingPatternDetector.Analyze(EvalUtc, sessions);
            var pattern = Assert.Single(result.DetectedPatterns, p => p.Type == TrainingPatternType.RecurringTimeConstraints);

            Assert.Equal(TrainingPatternScope.Session, pattern.Scope);
            Assert.Null(pattern.ExerciseId);
        }

        [Fact]
        public void Case28_DuplicateAdaptationIdsInSameSession_DeduplicatedWithoutDoubleCounting()
        {
            var dupId = Guid.NewGuid();
            var live1 = Live(TipoAdaptacionLiveCoach.Fatiga, 21, id: dupId);
            var live2 = Live(TipoAdaptacionLiveCoach.Fatiga, 21, id: dupId);

            var sessions = new[]
            {
                Session(21, [Bench(reps: [9, 9, 9, 9], rirs: [2, 2, 2, 2])], live: [live1, live2])
            };

            var result = TrainingPatternDetector.Analyze(EvalUtc, sessions);

            Assert.Equal(1, result.AdaptationSummary.TotalAdaptationEvents);
        }

        // === VOLUME & WORKLOAD (29-37) ===

        [Fact]
        public void Case29_PlannedSetsCompleted_CalculatesExactCompliance()
        {
            var sessions = new[]
            {
                Session(7, [Bench(reps: [9, 9, 9], rirs: [2, 2, 2], plannedSets: 4), Triceps(isOmitted: false, reps: [10, 10], plannedSets: 4)])
            };

            var result = TrainingPatternDetector.Analyze(EvalUtc, sessions);

            Assert.Equal(8, result.WorkloadSummary.ObservablePlannedSets);
            Assert.Equal(5, result.WorkloadSummary.CompletedPlannedSets);
            Assert.Equal(3, result.WorkloadSummary.UncompletedPlannedSets);
            Assert.Equal(0.625m, result.WorkloadSummary.PlannedSetComplianceRatio);
        }

        [Fact]
        public void Case30_ExtraSets_SeparatedFromPlannedComplianceRatio()
        {
            // Prompt example: 12 observable planned, 9 planned completed, 2 extra -> compliance 9/12=75%, total completed 11
            var bench = new HistoricalSessionExerciseRecord(
                Guid.NewGuid(), BenchId, "Press banca", "Pecho", ["Tríceps"], 1, false,
                new ProgressPrescriptionSnapshot(6, 8, 10, 1, 2, 120),
                [
                    new ProgressCompletedSet(1, 100m, 9, 2, 8, 10, 1, 2),
                    new ProgressCompletedSet(2, 100m, 9, 2, 8, 10, 1, 2),
                    new ProgressCompletedSet(3, 100m, 9, 2, 8, 10, 1, 2),
                    new ProgressCompletedSet(4, 100m, 9, 2, 8, 10, 1, 2),
                    new ProgressCompletedSet(5, 100m, 9, 2, 8, 10, 1, 2),
                    new ProgressCompletedSet(7, 100m, 9, 2), // extra
                    new ProgressCompletedSet(8, 100m, 9, 2)  // extra
                ]);
            var triceps = Triceps(isOmitted: false, reps: [10, 10, 10, 10], plannedSets: 6);

            var result = TrainingPatternDetector.Analyze(EvalUtc, [Session(7, [bench, triceps])]);

            Assert.Equal(12, result.WorkloadSummary.ObservablePlannedSets);
            Assert.Equal(9, result.WorkloadSummary.CompletedPlannedSets);
            Assert.Equal(2, result.WorkloadSummary.ExtraSetsCompleted);
            Assert.Equal(11, result.WorkloadSummary.TotalCompletedSets);
            Assert.Equal(0.75m, result.WorkloadSummary.PlannedSetComplianceRatio);
        }

        [Fact]
        public void Case31_IncompleteOrInvalidSets_NotCountedAsCompleted()
        {
            var bench = new HistoricalSessionExerciseRecord(
                Guid.NewGuid(), BenchId, "Press banca", "Pecho", [], 1, false,
                new ProgressPrescriptionSnapshot(3, 8, 10, 1, 2, 120),
                [
                    new ProgressCompletedSet(1, 100m, 9, 2, 8, 10, 1, 2),
                    new ProgressCompletedSet(2, 100m, 0, 2, 8, 10, 1, 2), // invalid reps = 0
                    new ProgressCompletedSet(3, -5m, 9, 2, 8, 10, 1, 2)   // invalid negative weight
                ]);

            var result = TrainingPatternDetector.Analyze(EvalUtc, [Session(7, [bench])]);

            Assert.Equal(1, result.WorkloadSummary.CompletedPlannedSets);
            Assert.Equal(2, result.WorkloadSummary.UncompletedPlannedSets);
        }

        [Fact]
        public void Case32_WorkCompletedBeforeOmission_PreservedInWorkload()
        {
            var result = TrainingPatternDetector.Analyze(
                EvalUtc,
                [Session(7, [Triceps(isOmitted: true, reps: [10, 10], plannedSets: 3)])]);

            Assert.Equal(1, result.WorkloadSummary.OmittedExerciseCount);
            Assert.Equal(2, result.WorkloadSummary.CompletedPlannedSets);
            Assert.Equal(2, result.WorkloadSummary.CompletedPlannedSetsBeforeOmission);
        }

        [Fact]
        public void Case33_PreSessionAdaptedTargets_ExplicitlyFlaggedWithoutReconstructingOriginalPlan()
        {
            var pre = new HistoricalSessionAdaptationRecord(
                Guid.NewGuid(), 30, PreferenciaEsfuerzoSesion.Normal, EvalUtc.AddDays(-7),
                [new HistoricalPreSessionChangeRecord(TipoCambioAdaptacionSesion.SeriesReducidasPorTiempo, BenchId, BenchId, 4, 2, null)]);

            var result = TrainingPatternDetector.Analyze(
                EvalUtc,
                [Session(7, [Bench(reps: [9, 9], rirs: [2, 2], plannedSets: 2)], pre: pre)]);

            Assert.True(result.WorkloadSummary.IncludesPreSessionAdaptedTargets);
            Assert.Equal(2, result.WorkloadSummary.ObservablePlannedSets);
            Assert.Contains(TrainingPatternReasonCode.ObservablePlannedSetsReflectAdaptedSession, result.ReasonCodes);
        }

        [Fact]
        public void Case34_VolumeByPrimaryMuscle_AggregatesPlannedAndExtraSeparately()
        {
            var bench = new HistoricalSessionExerciseRecord(
                Guid.NewGuid(), BenchId, "Press banca", "Pecho", ["Tríceps", "Hombros"], 1, false,
                new ProgressPrescriptionSnapshot(3, 8, 10, 1, 2, 120),
                [
                    new ProgressCompletedSet(1, 100m, 9, 2, 8, 10, 1, 2),
                    new ProgressCompletedSet(2, 100m, 9, 2, 8, 10, 1, 2),
                    new ProgressCompletedSet(3, 100m, 9, 2, 8, 10, 1, 2),
                    new ProgressCompletedSet(4, 100m, 9, 2) // extra
                ]);

            var result = TrainingPatternDetector.Analyze(EvalUtc, [Session(7, [bench])]);
            var chest = Assert.Single(result.WorkloadSummary.VolumeByPrimaryMuscle);

            Assert.Equal("Pecho", chest.PrimaryMuscleGroup);
            Assert.Equal(3, chest.CompletedPlannedSets);
            Assert.Equal(1, chest.ExtraSetsCompleted);
            Assert.Equal(4, chest.TotalCompletedSets);
            Assert.Contains(TrainingPatternReasonCode.MuscleClassificationFromCurrentCatalog, result.ReasonCodes);
        }

        [Fact]
        public void Case35_SecondaryMuscles_NotDoubleCountedIntoVolumeTotals()
        {
            var result = TrainingPatternDetector.Analyze(
                EvalUtc,
                [Session(7, [Bench(reps: [9, 9, 9, 9], rirs: [2, 2, 2, 2])])]);

            // Bench has primary=Pecho, secondary=[Tríceps, Hombros]. Only Pecho gets volume!
            Assert.Single(result.WorkloadSummary.VolumeByPrimaryMuscle);
            var chest = result.WorkloadSummary.VolumeByPrimaryMuscle.Single();
            Assert.Equal("Pecho", chest.PrimaryMuscleGroup);
            Assert.Equal(4, chest.TotalCompletedSets);
            Assert.Contains("Tríceps", chest.ContextualSecondaryMusclesObserved);
            Assert.DoesNotContain(result.WorkloadSummary.VolumeByPrimaryMuscle, m => m.PrimaryMuscleGroup == "Tríceps");
        }

        [Fact]
        public void Case36_TruncatedHistory_FlaggedExplicitlyAndPreventsHighEvidence()
        {
            var sessions = Enumerable.Range(1, 5)
                .Select(i => Session(i * 5, [Bench(reps: [6, 6, 6, 6], rirs: [2, 2, 2, 2])]))
                .ToArray();

            var result = TrainingPatternDetector.Analyze(EvalUtc, sessions, hasMoreSessionsInWindow: true);

            Assert.True(result.IsHistoryTruncated);
            Assert.Contains(TrainingPatternReasonCode.HistoryTruncatedBySessionLimit, result.ReasonCodes);
            var pattern = Assert.Single(result.DetectedPatterns, p => p.Type == TrainingPatternType.RecurringMissedRepetitions);
            Assert.NotEqual(EvidenceLevel.High, pattern.EvidenceLevel);
        }

        [Fact]
        public void Case37_SessionCapExceededInInput_TruncatesAtPolicyMaxAndFlagsTruncation()
        {
            var policy = new TrainingPatternPolicy(MaxDistinctSessions: 4);
            var sessions = Enumerable.Range(1, 6)
                .Select(i => Session(i * 4, [Bench(reps: [9, 9, 9, 9], rirs: [2, 2, 2, 2])]))
                .ToArray();

            var result = TrainingPatternDetector.Analyze(EvalUtc, sessions, policy: policy);

            Assert.Equal(4, result.SessionsConsidered);
            Assert.True(result.IsHistoryTruncated);
        }

        // === INTEGRATION (38-45) ===

        [Fact]
        public void Case38_ReusesLti11LongitudinalTrendPerExercise()
        {
            var sessions = new[]
            {
                Session(35, [Bench(reps: [8, 7, 7, 7], rirs: [2, 2, 1, 1], minReps: 6, maxReps: 10)]),
                Session(28, [Bench(reps: [8, 8, 8, 8], rirs: [2, 2, 1, 1], minReps: 6, maxReps: 10)]),
                Session(21, [Bench(reps: [9, 8, 8, 8], rirs: [2, 2, 1, 1], minReps: 6, maxReps: 10)]),
                Session(14, [Bench(reps: [9, 9, 9, 9], rirs: [2, 2, 1, 1], minReps: 6, maxReps: 10)]),
                Session(7, [Bench(reps: [10, 10, 9, 9], rirs: [2, 2, 1, 1], minReps: 6, maxReps: 10)]),
                Session(2, [Bench(reps: [10, 10, 10, 10], rirs: [2, 2, 1, 1], minReps: 6, maxReps: 10)])
            };

            var result = TrainingPatternDetector.Analyze(EvalUtc, sessions);
            var benchEvidence = Assert.Single(result.ExerciseEvidence);

            Assert.NotNull(benchEvidence.LongitudinalTrend);
            Assert.Equal(LongitudinalPerformanceClassification.ImprovingRepetitions, benchEvidence.LongitudinalTrend!.PrimaryClassification);
        }

        [Fact]
        public void Case39_ImprovingRepetitionsAndRecurringExcessiveEffort_BothPreservedSimultaneously()
        {
            var sessions = new[]
            {
                Session(28, [Bench(reps: [7, 7, 7, 7], rirs: [0, 0, 0, 0], minReps: 6, maxReps: 10)]),
                Session(21, [Bench(reps: [8, 8, 8, 7], rirs: [0, 0, 0, 0], minReps: 6, maxReps: 10)]),
                Session(14, [Bench(reps: [9, 9, 8, 8], rirs: [0, 0, 0, 0], minReps: 6, maxReps: 10)]),
                Session(7, [Bench(reps: [10, 9, 9, 9], rirs: [0, 0, 0, 0], minReps: 6, maxReps: 10)])
            };

            var result = TrainingPatternDetector.Analyze(EvalUtc, sessions);
            var benchEvidence = Assert.Single(result.ExerciseEvidence);

            Assert.Equal(LongitudinalPerformanceClassification.ImprovingRepetitions, benchEvidence.LongitudinalTrend!.PrimaryClassification);
            Assert.Contains(result.DetectedPatterns, p => p.Type == TrainingPatternType.RecurringExcessiveEffort && p.ExerciseId == BenchId);
        }

        [Fact]
        public void Case40_NoCompletedSessionsInWindow_ReturnsEmptyAnalysisWithReasonCode()
        {
            var result = TrainingPatternDetector.Analyze(EvalUtc, []);

            Assert.Equal(0, result.SessionsConsidered);
            Assert.Empty(result.DetectedPatterns);
            Assert.Contains(TrainingPatternReasonCode.NoCompletedSessionsInWindow, result.ReasonCodes);
        }

        [Fact]
        public void Case41_SessionsOutsideWindow_ExcludedFromPatternAnalysis()
        {
            var sessions = new[]
            {
                Session(70, [Bench(reps: [6, 6, 6, 6], rirs: [2, 2, 2, 2])]),
                Session(65, [Bench(reps: [6, 6, 6, 6], rirs: [2, 2, 2, 2])]),
                Session(60, [Bench(reps: [6, 6, 6, 6], rirs: [2, 2, 2, 2])])
            };

            var result = TrainingPatternDetector.Analyze(EvalUtc, sessions);

            Assert.Equal(0, result.SessionsConsidered);
            Assert.Empty(result.DetectedPatterns);
        }

        [Fact]
        public void Case42_ActiveAndCancelledSessions_ExcludedFromPrimaryAnalysis()
        {
            var sessions = new[]
            {
                Session(14, [Bench(reps: [6, 6, 6, 6], rirs: [0, 0, 0, 0])], state: EstadoSesionEntrenamiento.EnCurso),
                Session(7, [Bench(reps: [6, 6, 6, 6], rirs: [0, 0, 0, 0])], state: EstadoSesionEntrenamiento.Cancelada),
                Session(2, [Bench(reps: [6, 6, 6, 6], rirs: [0, 0, 0, 0])], state: EstadoSesionEntrenamiento.Completada)
            };

            var result = TrainingPatternDetector.Analyze(EvalUtc, sessions);

            Assert.Equal(1, result.SessionsConsidered);
            Assert.Empty(result.DetectedPatterns);
        }

        [Fact]
        public async Task Case43_AnalyzeTrainingPatternsQueryHandler_EnforcesUserIsolation()
        {
            var userA = "user-a";
            var userB = "user-b";

            var repo = new StubPatternRepository(new Dictionary<string, TrainingPatternHistoryQueryResult>
            {
                [userA] = new([
                    Session(21, [Triceps(isOmitted: true)]),
                    Session(14, [Triceps(isOmitted: true)]),
                    Session(7, [Triceps(isOmitted: true)])
                ], false),
                [userB] = new([
                    Session(21, [Bench(reps: [9, 9, 9, 9], rirs: [2, 2, 2, 2])])
                ], false)
            });

            var handler = new AnalyzeTrainingPatternsQueryHandler(new StubUserService(userA), repo);
            var result = await handler.Handle(new AnalyzeTrainingPatternsQuery(EvalUtc), CancellationToken.None);

            Assert.Equal(3, result.SessionsConsidered);
            Assert.Contains(result.DetectedPatterns, p => p.Type == TrainingPatternType.RecurringExerciseOmission && p.ExerciseId == TricepsId);
            Assert.DoesNotContain(result.ExerciseEvidence, e => e.ExerciseId == BenchId);
        }

        [Fact]
        public void Case44_Determinism_IdenticalInputsProduceIdenticalOutput()
        {
            var sessions = new[]
            {
                Session(28, [Bench(reps: [6, 6, 6, 6], rirs: [0, 0, 0, 0]), Triceps(isOmitted: true)]),
                Session(21, [Bench(reps: [6, 6, 6, 6], rirs: [0, 0, 0, 0]), Triceps(isOmitted: true)]),
                Session(14, [Bench(reps: [9, 9, 9, 9], rirs: [2, 2, 2, 2]), Triceps(isOmitted: false)]),
                Session(7, [Bench(reps: [6, 6, 6, 6], rirs: [0, 0, 0, 0]), Triceps(isOmitted: true)])
            };

            var first = TrainingPatternDetector.Analyze(EvalUtc, sessions);
            var second = TrainingPatternDetector.Analyze(EvalUtc, sessions);

            Assert.Equal(first.DetectedPatterns.Count, second.DetectedPatterns.Count);
            Assert.Equal(first.WorkloadSummary.CompletedPlannedSets, second.WorkloadSummary.CompletedPlannedSets);
            Assert.Equal(first.ReasonCodes, second.ReasonCodes);
            Assert.Equal(
                first.DetectedPatterns.Select(p => (p.Type, p.ExerciseId, p.OccurrenceCount, p.EvidenceLevel)),
                second.DetectedPatterns.Select(p => (p.Type, p.ExerciseId, p.OccurrenceCount, p.EvidenceLevel)));
        }

        [Fact]
        public async Task Case45_InternalUseCase_IsStrictlyReadOnlyAndNeverCallsSaveChanges()
        {
            var repo = new StubPatternRepository(new Dictionary<string, TrainingPatternHistoryQueryResult>
            {
                ["user-1"] = new([
                    Session(21, [Bench(reps: [6, 6, 6, 6], rirs: [0, 0, 0, 0])]),
                    Session(14, [Bench(reps: [6, 6, 6, 6], rirs: [0, 0, 0, 0])]),
                    Session(7, [Bench(reps: [6, 6, 6, 6], rirs: [0, 0, 0, 0])])
                ], false)
            });

            var handler = new AnalyzeTrainingPatternsQueryHandler(new StubUserService("user-1"), repo);
            var result = await handler.Handle(new AnalyzeTrainingPatternsQuery(EvalUtc), CancellationToken.None);

            Assert.NotEmpty(result.DetectedPatterns);
            Assert.Equal(0, repo.SaveCalls);
        }

        // === Helpers ===

        private static HistoricalSessionPatternSnapshot Session(
            int daysAgo,
            IReadOnlyCollection<HistoricalSessionExerciseRecord> exercises,
            HistoricalSessionAdaptationRecord? pre = null,
            IReadOnlyCollection<HistoricalLiveCoachAdaptationRecord>? live = null,
            EstadoSesionEntrenamiento state = EstadoSesionEntrenamiento.Completada,
            int durationMinutes = 55)
        {
            var start = EvalUtc.AddDays(-daysAgo);
            return new HistoricalSessionPatternSnapshot(
                Guid.NewGuid(),
                start,
                start.AddMinutes(durationMinutes),
                state,
                pre,
                live ?? [],
                exercises);
        }

        private static HistoricalSessionExerciseRecord Bench(
            int[] reps,
            int?[] rirs,
            int plannedSets = 4,
            int minReps = 8,
            int maxReps = 10,
            int minRir = 1,
            int maxRir = 2,
            int order = 1,
            bool includeSetSnapshots = true)
        {
            var sets = reps
                .Select((r, i) => includeSetSnapshots
                    ? new ProgressCompletedSet(i + 1, 100m, r, i < rirs.Length ? rirs[i] : null, minReps, maxReps, minRir, maxRir)
                    : new ProgressCompletedSet(i + 1, 100m, r, i < rirs.Length ? rirs[i] : null))
                .ToList();

            return new HistoricalSessionExerciseRecord(
                Guid.NewGuid(),
                BenchId,
                "Press banca",
                "Pecho",
                ["Tríceps", "Hombros"],
                order,
                IsOmitted: false,
                new ProgressPrescriptionSnapshot(plannedSets, minReps, maxReps, minRir, maxRir, 120),
                sets);
        }

        private static HistoricalSessionExerciseRecord Triceps(
            bool isOmitted,
            int[]? reps = null,
            int plannedSets = 3,
            int order = 2)
        {
            var actualReps = reps ?? (isOmitted ? [] : [10, 10, 10]);
            var sets = actualReps
                .Select((r, i) => new ProgressCompletedSet(i + 1, 30m, r, 2, 10, 12, 1, 2))
                .ToList();

            return new HistoricalSessionExerciseRecord(
                Guid.NewGuid(),
                TricepsId,
                "Extensión de tríceps en polea",
                "Tríceps",
                [],
                order,
                isOmitted,
                new ProgressPrescriptionSnapshot(plannedSets, 10, 12, 1, 2, 90),
                sets);
        }

        private static HistoricalSessionExerciseRecord Bodyweight(
            int[] reps,
            int?[] rirs,
            int plannedSets = 3)
        {
            var sets = reps
                .Select((r, i) => new ProgressCompletedSet(i + 1, 0m, r, i < rirs.Length ? rirs[i] : null, 8, 12, 1, 2))
                .ToList();

            return new HistoricalSessionExerciseRecord(
                Guid.NewGuid(),
                PushUpId,
                "Flexiones",
                "Pecho",
                ["Tríceps"],
                1,
                IsOmitted: false,
                new ProgressPrescriptionSnapshot(plannedSets, 8, 12, 1, 2, 90),
                sets);
        }

        private static HistoricalLiveCoachAdaptationRecord Live(
            TipoAdaptacionLiveCoach type,
            int daysAgo,
            Guid? id = null)
            => new(
                id ?? Guid.NewGuid(),
                type,
                EvalUtc.AddDays(-daysAgo).AddMinutes(15),
                ExerciseSessionId: null,
                EffectiveFromSetNumber: null,
                null, null, null, null, null, null, null, null);

        private sealed class StubUserService(string userId) : ICurrentUserService
        {
            public string? UserId => userId;
        }

        private sealed class StubPatternRepository(
            IReadOnlyDictionary<string, TrainingPatternHistoryQueryResult> byUser)
            : ITrainingSessionRepository
        {
            public int SaveCalls { get; private set; }

            public Task<TrainingPatternHistoryQueryResult> GetCompletedSessionsForPatternAnalysisAsync(
                string userId,
                DateTime fromUtc,
                DateTime toUtcInclusive,
                int maxDistinctSessions,
                CancellationToken cancellationToken = default)
                => Task.FromResult(byUser.TryGetValue(userId, out var res)
                    ? res
                    : new TrainingPatternHistoryQueryResult([], false));

            public Task SaveChangesAsync(CancellationToken cancellationToken = default)
            {
                SaveCalls++;
                return Task.CompletedTask;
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
        }
    }
}
