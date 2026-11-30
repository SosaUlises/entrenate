using Entrenate.Application.Coach.Longitudinal;
using Entrenate.Application.Coach.Longitudinal.Queries.AnalyzeExerciseLongitudinalPerformance;
using Entrenate.Application.Coach.Progress.Analysis;
using Entrenate.Application.Coach.Progress.Recommendations;
using Entrenate.Application.Common.Interfaces;
using Entrenate.Domain.Entidades;
using Entrenate.Domain.Enums;
using Xunit;

namespace Entrenate.Application.UnitTests.Coach.Longitudinal
{
    public sealed class LongitudinalPerformanceAnalyzerTests
    {
        private static readonly Guid ExerciseId = Guid.Parse("20000000-0000-0000-0000-000000000001");
        private static readonly DateTime EvalUtc = new(2026, 11, 30, 12, 0, 0, DateTimeKind.Utc);

        // 1. InsufficientEvidence
        [Fact]
        public void Case01_InsufficientEvidence_WhenFewerThanThreeComparableSessions()
        {
            var exposures = new[]
            {
                MakeExposure(daysAgo: 10, weight: 100m, reps: [8, 8, 8, 8], rirs: [2, 2, 2, 2]),
                MakeExposure(daysAgo: 3, weight: 100m, reps: [9, 9, 8, 8], rirs: [2, 2, 2, 2])
            };

            var result = LongitudinalPerformanceAnalyzer.Analyze(ExerciseId, EvalUtc, exposures);

            Assert.Equal(LongitudinalPerformanceClassification.InsufficientEvidence, result.PrimaryClassification);
            Assert.Equal(EvidenceLevel.Low, result.EvidenceLevel);
            Assert.Contains(LongitudinalReasonCode.InsufficientComparableSessions, result.ReasonCodes);
        }

        // 2. ImprovingRepetitions (Prompt Bench Press fixture: 29, 32, 33, 36, 38, 40)
        [Fact]
        public void Case02_ImprovingRepetitions_BenchPressPromptFixture()
        {
            var exposures = new[]
            {
                MakeExposure(daysAgo: 35, weight: 100m, reps: [8, 7, 7, 7], rirs: [2, 2, 1, 1], minReps: 6, maxReps: 10),   // 29
                MakeExposure(daysAgo: 28, weight: 100m, reps: [8, 8, 8, 8], rirs: [2, 2, 1, 1], minReps: 6, maxReps: 10),   // 32
                MakeExposure(daysAgo: 21, weight: 100m, reps: [9, 8, 8, 8], rirs: [2, 2, 1, 1], minReps: 6, maxReps: 10),   // 33
                MakeExposure(daysAgo: 14, weight: 100m, reps: [9, 9, 9, 9], rirs: [2, 2, 1, 1], minReps: 6, maxReps: 10),   // 36
                MakeExposure(daysAgo: 7, weight: 100m, reps: [10, 10, 9, 9], rirs: [2, 2, 1, 1], minReps: 6, maxReps: 10),  // 38
                MakeExposure(daysAgo: 2, weight: 100m, reps: [10, 10, 10, 10], rirs: [2, 2, 1, 1], minReps: 6, maxReps: 10) // 40
            };

            var result = LongitudinalPerformanceAnalyzer.Analyze(ExerciseId, EvalUtc, exposures);

            Assert.Equal(LongitudinalPerformanceClassification.ImprovingRepetitions, result.PrimaryClassification);
            Assert.Equal(EvidenceLevel.High, result.EvidenceLevel);
            Assert.Equal(6, result.ComparableSessionCount);
            Assert.Contains(LongitudinalReasonCode.RepetitionsImprovedConsistently, result.ReasonCodes);
            Assert.Equal(32m, result.BaselineMetrics!.MedianTotalRepetitions);
            Assert.Equal(38m, result.RecentMetrics!.MedianTotalRepetitions);
        }

        // 3. ImprovingLoad (Prompt fixture: 100, 100, 102.5, 102.5, 105, 105)
        [Fact]
        public void Case03_ImprovingLoad_PromptFixtureWithSupportedPerformance()
        {
            var exposures = new[]
            {
                MakeExposure(daysAgo: 35, weight: 100m, reps: [8, 8, 8, 8], rirs: [2, 2, 2, 1]),
                MakeExposure(daysAgo: 28, weight: 100m, reps: [9, 9, 8, 8], rirs: [2, 2, 2, 1]),
                MakeExposure(daysAgo: 21, weight: 102.5m, reps: [8, 8, 8, 8], rirs: [2, 2, 2, 1]),
                MakeExposure(daysAgo: 14, weight: 102.5m, reps: [9, 8, 8, 8], rirs: [2, 2, 2, 1]),
                MakeExposure(daysAgo: 7, weight: 105m, reps: [8, 8, 8, 8], rirs: [2, 2, 1, 1]),
                MakeExposure(daysAgo: 2, weight: 105m, reps: [8, 8, 8, 8], rirs: [2, 2, 2, 1])
            };

            var result = LongitudinalPerformanceAnalyzer.Analyze(ExerciseId, EvalUtc, exposures);

            Assert.Equal(LongitudinalPerformanceClassification.ImprovingLoad, result.PrimaryClassification);
            Assert.Equal(EvidenceLevel.High, result.EvidenceLevel);
            Assert.Contains(LongitudinalReasonCode.LoadImprovedWithSupportedPerformance, result.ReasonCodes);
            Assert.Equal(5m, result.ObservedChanges!.LoadDelta);
        }

        // 4. ImprovingEfficiency (Prompt OHP fixture: 60kg 4x8, RIR 0-1 -> RIR 2)
        [Fact]
        public void Case04_ImprovingEfficiency_OverheadPressPromptFixture()
        {
            var exposures = new[]
            {
                MakeExposure(daysAgo: 28, weight: 60m, reps: [8, 8, 8, 8], rirs: [1, 1, 0, 0]),
                MakeExposure(daysAgo: 21, weight: 60m, reps: [8, 8, 8, 8], rirs: [1, 1, 1, 0]),
                MakeExposure(daysAgo: 14, weight: 60m, reps: [8, 8, 8, 8], rirs: [2, 2, 2, 2]),
                MakeExposure(daysAgo: 5, weight: 60m, reps: [8, 8, 8, 8], rirs: [2, 2, 2, 2])
            };

            var result = LongitudinalPerformanceAnalyzer.Analyze(ExerciseId, EvalUtc, exposures);

            Assert.Equal(LongitudinalPerformanceClassification.ImprovingEfficiency, result.PrimaryClassification);
            Assert.Equal(EvidenceLevel.High, result.EvidenceLevel);
            Assert.Contains(LongitudinalReasonCode.EfficiencyImprovedWithEquivalentWork, result.ReasonCodes);
            Assert.True(result.ObservedChanges!.RepresentativeRirDelta >= 1m);
        }

        // 5. StablePerformance (Prompt Bicep Curl fixture: 20kg 30, 31, 30, 31 in <21d)
        [Fact]
        public void Case05_StablePerformance_BicepCurlPromptFixture()
        {
            var exposures = new[]
            {
                MakeExposure(daysAgo: 14, weight: 20m, reps: [8, 8, 7, 7], rirs: [2, 2, 2, 1], minReps: 6, maxReps: 10), // 30
                MakeExposure(daysAgo: 10, weight: 20m, reps: [8, 8, 8, 7], rirs: [2, 2, 2, 1], minReps: 6, maxReps: 10), // 31
                MakeExposure(daysAgo: 6, weight: 20m, reps: [8, 8, 7, 7], rirs: [2, 2, 2, 1], minReps: 6, maxReps: 10),  // 30
                MakeExposure(daysAgo: 2, weight: 20m, reps: [8, 8, 8, 7], rirs: [2, 2, 2, 1], minReps: 6, maxReps: 10)   // 31
            };

            var result = LongitudinalPerformanceAnalyzer.Analyze(ExerciseId, EvalUtc, exposures);

            Assert.Equal(LongitudinalPerformanceClassification.StablePerformance, result.PrimaryClassification);
            Assert.Contains(LongitudinalReasonCode.PerformanceStableWithinTolerance, result.ReasonCodes);
        }

        // 6. PossiblePlateau (>=4 comparable sessions, >=21 days, below upper range, known effort)
        [Fact]
        public void Case06_PossiblePlateau_SustainedStagnationOver21DaysWithKnownEffort()
        {
            var exposures = new[]
            {
                MakeExposure(daysAgo: 30, weight: 80m, reps: [8, 8, 7, 7], rirs: [1, 1, 1, 1], minReps: 6, maxReps: 10),
                MakeExposure(daysAgo: 21, weight: 80m, reps: [8, 8, 8, 7], rirs: [1, 1, 1, 1], minReps: 6, maxReps: 10),
                MakeExposure(daysAgo: 12, weight: 80m, reps: [8, 8, 7, 7], rirs: [1, 1, 1, 1], minReps: 6, maxReps: 10),
                MakeExposure(daysAgo: 3, weight: 80m, reps: [8, 8, 8, 7], rirs: [1, 1, 1, 1], minReps: 6, maxReps: 10)
            };

            var result = LongitudinalPerformanceAnalyzer.Analyze(ExerciseId, EvalUtc, exposures);

            Assert.Equal(LongitudinalPerformanceClassification.PossiblePlateau, result.PrimaryClassification);
            Assert.Equal(EvidenceLevel.High, result.EvidenceLevel);
            Assert.Contains(LongitudinalReasonCode.SustainedStagnationBelowUpperRange, result.ReasonCodes);
        }

        // 7. DecliningPerformance (Prompt Squat fixture: 120kg 36, 35, 33, 32, 30, 28)
        [Fact]
        public void Case07_DecliningPerformance_SquatPromptFixture()
        {
            var exposures = new[]
            {
                MakeExposure(daysAgo: 35, weight: 120m, reps: [9, 9, 9, 9], rirs: [2, 2, 1, 1], minReps: 6, maxReps: 10), // 36
                MakeExposure(daysAgo: 28, weight: 120m, reps: [9, 9, 9, 8], rirs: [2, 2, 1, 1], minReps: 6, maxReps: 10), // 35
                MakeExposure(daysAgo: 21, weight: 120m, reps: [9, 8, 8, 8], rirs: [2, 1, 1, 1], minReps: 6, maxReps: 10), // 33
                MakeExposure(daysAgo: 14, weight: 120m, reps: [8, 8, 8, 8], rirs: [1, 1, 1, 1], minReps: 6, maxReps: 10), // 32
                MakeExposure(daysAgo: 7, weight: 120m, reps: [8, 8, 7, 7], rirs: [1, 1, 1, 1], minReps: 6, maxReps: 10),  // 30
                MakeExposure(daysAgo: 2, weight: 120m, reps: [7, 7, 7, 7], rirs: [1, 1, 1, 0], minReps: 6, maxReps: 10)   // 28
            };

            var result = LongitudinalPerformanceAnalyzer.Analyze(ExerciseId, EvalUtc, exposures);

            Assert.Equal(LongitudinalPerformanceClassification.DecliningPerformance, result.PrimaryClassification);
            Assert.Equal(EvidenceLevel.High, result.EvidenceLevel);
            Assert.Contains(LongitudinalReasonCode.PerformanceDeclinedConsistently, result.ReasonCodes);
        }

        // 8. Single exceptional session does not create false positive trend
        [Fact]
        public void Case08_SingleExceptionalSession_IsNotClassifiedAsImprovingTrend()
        {
            var exposures = new[]
            {
                MakeExposure(daysAgo: 15, weight: 100m, reps: [8, 8, 7, 7], rirs: [2, 2, 2, 1], minReps: 6, maxReps: 10), // 30
                MakeExposure(daysAgo: 11, weight: 100m, reps: [8, 8, 7, 7], rirs: [2, 2, 2, 1], minReps: 6, maxReps: 10), // 30
                MakeExposure(daysAgo: 7, weight: 100m, reps: [8, 8, 7, 7], rirs: [2, 2, 2, 1], minReps: 6, maxReps: 10),  // 30
                MakeExposure(daysAgo: 2, weight: 100m, reps: [9, 9, 9, 9], rirs: [2, 2, 2, 1], minReps: 6, maxReps: 10)   // 36 outlier
            };

            var result = LongitudinalPerformanceAnalyzer.Analyze(ExerciseId, EvalUtc, exposures);

            Assert.NotEqual(LongitudinalPerformanceClassification.ImprovingRepetitions, result.PrimaryClassification);
            Assert.Contains(LongitudinalReasonCode.IsolatedOutlierNotTrend, result.ReasonCodes);
        }

        // 9. Single bad session does not create false declining trend
        [Fact]
        public void Case09_SingleBadSession_IsNotClassifiedAsDecliningTrend()
        {
            var exposures = new[]
            {
                MakeExposure(daysAgo: 15, weight: 100m, reps: [8, 8, 8, 8], rirs: [2, 2, 2, 1], minReps: 6, maxReps: 10), // 32
                MakeExposure(daysAgo: 11, weight: 100m, reps: [8, 8, 8, 8], rirs: [2, 2, 2, 1], minReps: 6, maxReps: 10), // 32
                MakeExposure(daysAgo: 7, weight: 100m, reps: [8, 8, 8, 8], rirs: [2, 2, 2, 1], minReps: 6, maxReps: 10),  // 32
                MakeExposure(daysAgo: 2, weight: 100m, reps: [6, 6, 6, 6], rirs: [2, 2, 2, 1], minReps: 6, maxReps: 10)   // 24 bad day
            };

            var result = LongitudinalPerformanceAnalyzer.Analyze(ExerciseId, EvalUtc, exposures);

            Assert.NotEqual(LongitudinalPerformanceClassification.DecliningPerformance, result.PrimaryClassification);
            Assert.Contains(LongitudinalReasonCode.IsolatedOutlierNotTrend, result.ReasonCodes);
        }

        // 10. Normal minor fluctuations remain StablePerformance
        [Fact]
        public void Case10_MinorNormalFluctuations_ClassifiedAsStable()
        {
            var exposures = new[]
            {
                MakeExposure(daysAgo: 15, weight: 50m, reps: [8, 8, 8, 8], rirs: [2, 2, 2, 2], minReps: 6, maxReps: 10), // 32
                MakeExposure(daysAgo: 10, weight: 50m, reps: [8, 8, 8, 7], rirs: [2, 2, 2, 2], minReps: 6, maxReps: 10), // 31
                MakeExposure(daysAgo: 6, weight: 50m, reps: [9, 8, 8, 8], rirs: [2, 2, 2, 2], minReps: 6, maxReps: 10),  // 33
                MakeExposure(daysAgo: 2, weight: 50m, reps: [8, 8, 8, 8], rirs: [2, 2, 2, 2], minReps: 6, maxReps: 10)   // 32
            };

            var result = LongitudinalPerformanceAnalyzer.Analyze(ExerciseId, EvalUtc, exposures);

            Assert.Equal(LongitudinalPerformanceClassification.StablePerformance, result.PrimaryClassification);
        }

        // 11. Non-monotonic positive trend still recognized as ImprovingRepetitions
        [Fact]
        public void Case11_NonMonotonicPositiveTrend_StillRecognizedAsImprovingRepetitions()
        {
            var exposures = new[]
            {
                MakeExposure(daysAgo: 35, weight: 90m, reps: [7, 7, 7, 7], rirs: [2, 2, 2, 1], minReps: 6, maxReps: 10), // 28
                MakeExposure(daysAgo: 28, weight: 90m, reps: [8, 8, 8, 7], rirs: [2, 2, 2, 1], minReps: 6, maxReps: 10), // 31
                MakeExposure(daysAgo: 21, weight: 90m, reps: [8, 8, 7, 7], rirs: [2, 2, 2, 1], minReps: 6, maxReps: 10), // 30 (dip)
                MakeExposure(daysAgo: 14, weight: 90m, reps: [9, 9, 8, 8], rirs: [2, 2, 2, 1], minReps: 6, maxReps: 10), // 34
                MakeExposure(daysAgo: 7, weight: 90m, reps: [9, 8, 8, 8], rirs: [2, 2, 2, 1], minReps: 6, maxReps: 10),  // 33 (dip)
                MakeExposure(daysAgo: 2, weight: 90m, reps: [10, 9, 9, 9], rirs: [2, 2, 2, 1], minReps: 6, maxReps: 10)  // 37
            };

            var result = LongitudinalPerformanceAnalyzer.Analyze(ExerciseId, EvalUtc, exposures);

            Assert.Equal(LongitudinalPerformanceClassification.ImprovingRepetitions, result.PrimaryClassification);
        }

        // 12. Load increase with sharp rep drop is NOT ImprovingLoad
        [Fact]
        public void Case12_LoadIncreaseWithSharpRepDrop_DoesNotClassifyAsImprovingLoad()
        {
            var exposures = new[]
            {
                MakeExposure(daysAgo: 28, weight: 100m, reps: [10, 10, 10, 10], rirs: [2, 2, 2, 2], minReps: 8, maxReps: 10), // 40
                MakeExposure(daysAgo: 21, weight: 100m, reps: [10, 10, 10, 10], rirs: [2, 2, 2, 2], minReps: 8, maxReps: 10), // 40
                MakeExposure(daysAgo: 14, weight: 115m, reps: [6, 6, 5, 5], rirs: [2, 2, 1, 1], minReps: 8, maxReps: 10),     // 22 sharp drop + below min
                MakeExposure(daysAgo: 5, weight: 115m, reps: [6, 6, 5, 5], rirs: [2, 2, 1, 1], minReps: 8, maxReps: 10)       // 22
            };

            var result = LongitudinalPerformanceAnalyzer.Analyze(ExerciseId, EvalUtc, exposures);

            Assert.Equal(LongitudinalPerformanceClassification.InsufficientEvidence, result.PrimaryClassification);
            Assert.Contains(LongitudinalReasonCode.LoadIncreaseAccompaniedByRepDrop, result.ReasonCodes);
            Assert.Contains(LongitudinalReasonCode.ContradictorySignalsDetected, result.ReasonCodes);
        }

        // 13. Load increase with excessive effort is NOT ImprovingLoad
        [Fact]
        public void Case13_LoadIncreaseWithExcessiveEffort_DoesNotClassifyAsImprovingLoad()
        {
            var exposures = new[]
            {
                MakeExposure(daysAgo: 28, weight: 100m, reps: [8, 8, 8, 8], rirs: [2, 2, 2, 2], minReps: 8, maxReps: 10, minRir: 1, maxRir: 2),
                MakeExposure(daysAgo: 21, weight: 100m, reps: [8, 8, 8, 8], rirs: [2, 2, 2, 2], minReps: 8, maxReps: 10, minRir: 1, maxRir: 2),
                MakeExposure(daysAgo: 14, weight: 110m, reps: [8, 8, 8, 8], rirs: [0, 0, 0, 0], minReps: 8, maxReps: 10, minRir: 1, maxRir: 2),
                MakeExposure(daysAgo: 5, weight: 110m, reps: [8, 8, 8, 8], rirs: [0, 0, 0, 0], minReps: 8, maxReps: 10, minRir: 1, maxRir: 2)
            };

            var result = LongitudinalPerformanceAnalyzer.Analyze(ExerciseId, EvalUtc, exposures);

            Assert.Equal(LongitudinalPerformanceClassification.InsufficientEvidence, result.PrimaryClassification);
            Assert.Contains(LongitudinalReasonCode.LoadIncreaseAccompaniedByExcessiveEffort, result.ReasonCodes);
        }

        // 14. Same performance with better RIR -> ImprovingEfficiency
        [Fact]
        public void Case14_SamePerformanceWithBetterRir_ClassifiedAsImprovingEfficiency()
        {
            var exposures = new[]
            {
                MakeExposure(daysAgo: 20, weight: 70m, reps: [8, 8, 8, 8], rirs: [1, 1, 1, 1]),
                MakeExposure(daysAgo: 12, weight: 70m, reps: [8, 8, 8, 8], rirs: [2, 2, 2, 2]),
                MakeExposure(daysAgo: 4, weight: 70m, reps: [8, 8, 8, 8], rirs: [2, 2, 2, 2])
            };

            var result = LongitudinalPerformanceAnalyzer.Analyze(ExerciseId, EvalUtc, exposures);

            Assert.Equal(LongitudinalPerformanceClassification.ImprovingEfficiency, result.PrimaryClassification);
        }

        // 15. Unknown RIR still allows objective rep improvement but lowers certainty and adds limitation
        [Fact]
        public void Case15_UnknownRir_AllowsObjectiveRepTrendWithLowerCertainty()
        {
            var exposures = new[]
            {
                MakeExposure(daysAgo: 30, weight: 80m, reps: [7, 7, 7, 7], rirs: [null, null, null, null], minReps: 6, maxReps: 10),
                MakeExposure(daysAgo: 20, weight: 80m, reps: [8, 8, 8, 7], rirs: [null, null, null, null], minReps: 6, maxReps: 10),
                MakeExposure(daysAgo: 10, weight: 80m, reps: [9, 9, 8, 8], rirs: [null, null, null, null], minReps: 6, maxReps: 10),
                MakeExposure(daysAgo: 2, weight: 80m, reps: [9, 9, 9, 9], rirs: [null, null, null, null], minReps: 6, maxReps: 10)
            };

            var result = LongitudinalPerformanceAnalyzer.Analyze(ExerciseId, EvalUtc, exposures);

            Assert.Equal(LongitudinalPerformanceClassification.ImprovingRepetitions, result.PrimaryClassification);
            Assert.NotEqual(EvidenceLevel.High, result.EvidenceLevel);
            Assert.Contains(LongitudinalReasonCode.UnknownRirLimitsEffortConclusions, result.ReasonCodes);
            Assert.Equal(0m, result.OverallRirCoverage);
        }

        // 16. Insufficient RIR coverage (<75%) blocks ImprovingEfficiency
        [Fact]
        public void Case16_InsufficientRirCoverage_BlocksImprovingEfficiency()
        {
            var exposures = new[]
            {
                MakeExposure(daysAgo: 28, weight: 60m, reps: [8, 8, 8, 8], rirs: [1, 1, null, null]), // 50%
                MakeExposure(daysAgo: 21, weight: 60m, reps: [8, 8, 8, 8], rirs: [1, 1, null, null]),
                MakeExposure(daysAgo: 14, weight: 60m, reps: [8, 8, 8, 8], rirs: [2, 2, null, null]),
                MakeExposure(daysAgo: 5, weight: 60m, reps: [8, 8, 8, 8], rirs: [2, 2, null, null])
            };

            var result = LongitudinalPerformanceAnalyzer.Analyze(ExerciseId, EvalUtc, exposures);

            Assert.NotEqual(LongitudinalPerformanceClassification.ImprovingEfficiency, result.PrimaryClassification);
            Assert.Contains(LongitudinalReasonCode.InsufficientRirCoverage, result.ReasonCodes);
        }

        // 17. Heterogeneous prescriptions excluded from comparability
        [Fact]
        public void Case17_HeterogeneousPrescriptions_ExcludedFromComparability()
        {
            var heterogeneous = new LongitudinalHistoricalExposure(
                Guid.NewGuid(), Guid.NewGuid(), ExerciseId, EvalUtc.AddDays(-2),
                EstadoSesionEntrenamiento.Completada, IsOmitted: false,
                new ProgressPrescriptionSnapshot(2, 6, 8, 1, 2, 120),
                [
                    new ProgressCompletedSet(1, 100m, 8, 2, 8, 10, 1, 2),
                    new ProgressCompletedSet(2, 100m, 8, 2, 6, 8, 1, 2)
                ]);

            var exposures = new[]
            {
                MakeExposure(daysAgo: 14, weight: 100m, reps: [8, 8], rirs: [2, 2], plannedSets: 2),
                MakeExposure(daysAgo: 7, weight: 100m, reps: [9, 9], rirs: [2, 2], plannedSets: 2),
                heterogeneous
            };

            var result = LongitudinalPerformanceAnalyzer.Analyze(ExerciseId, EvalUtc, exposures);

            Assert.Equal(LongitudinalPerformanceClassification.InsufficientEvidence, result.PrimaryClassification);
            Assert.Contains(result.ExcludedExposures, e => e.Reason == LongitudinalExclusionReason.HeterogeneousPrescription);
            Assert.Contains(LongitudinalReasonCode.HeterogeneousPrescriptionExcluded, result.ReasonCodes);
        }

        // 18. Prescription change between sessions breaks comparability
        [Fact]
        public void Case18_PrescriptionChangeBetweenSessions_BreaksComparability()
        {
            var exposures = new[]
            {
                MakeExposure(daysAgo: 28, weight: 100m, reps: [10, 10, 10, 10], rirs: [2, 2, 2, 2], minReps: 8, maxReps: 12),
                MakeExposure(daysAgo: 21, weight: 100m, reps: [10, 10, 10, 10], rirs: [2, 2, 2, 2], minReps: 8, maxReps: 12),
                MakeExposure(daysAgo: 10, weight: 110m, reps: [6, 6, 6, 6], rirs: [2, 2, 2, 2], minReps: 5, maxReps: 7),
                MakeExposure(daysAgo: 3, weight: 110m, reps: [7, 7, 7, 7], rirs: [2, 2, 2, 2], minReps: 5, maxReps: 7)
            };

            var result = LongitudinalPerformanceAnalyzer.Analyze(ExerciseId, EvalUtc, exposures);

            Assert.Equal(LongitudinalPerformanceClassification.InsufficientEvidence, result.PrimaryClassification);
            Assert.Equal(2, result.ComparableSessionCount);
            Assert.Contains(LongitudinalReasonCode.PrescriptionChangedAcrossSessions, result.ReasonCodes);
        }

        // 19. Partial / mixed provenance snapshots excluded
        [Fact]
        public void Case19_MixedProvenanceSnapshots_ExcludedFromComparability()
        {
            var mixed = new LongitudinalHistoricalExposure(
                Guid.NewGuid(), Guid.NewGuid(), ExerciseId, EvalUtc.AddDays(-2),
                EstadoSesionEntrenamiento.Completada, IsOmitted: false,
                new ProgressPrescriptionSnapshot(2, 8, 10, 1, 2, 120),
                [
                    new ProgressCompletedSet(1, 100m, 9, 2, 8, 10, 1, 2), // PersistedSetSnapshot
                    new ProgressCompletedSet(2, 100m, 9, 2)               // ExerciseSessionFallback
                ]);

            var exposures = new[]
            {
                MakeExposure(daysAgo: 14, weight: 100m, reps: [8, 8], rirs: [2, 2], plannedSets: 2),
                MakeExposure(daysAgo: 7, weight: 100m, reps: [9, 9], rirs: [2, 2], plannedSets: 2),
                mixed
            };

            var result = LongitudinalPerformanceAnalyzer.Analyze(ExerciseId, EvalUtc, exposures);

            Assert.Equal(LongitudinalPerformanceClassification.InsufficientEvidence, result.PrimaryClassification);
            Assert.Contains(result.ExcludedExposures, e => e.Reason == LongitudinalExclusionReason.MixedSnapshotProvenance);
            Assert.Contains(LongitudinalReasonCode.MixedSnapshotProvenanceExcluded, result.ReasonCodes);
        }

        // 20. Mixed loads excluded
        [Fact]
        public void Case20_MixedLoadExposures_ExcludedFromComparability()
        {
            var mixedLoad = new LongitudinalHistoricalExposure(
                Guid.NewGuid(), Guid.NewGuid(), ExerciseId, EvalUtc.AddDays(-2),
                EstadoSesionEntrenamiento.Completada, IsOmitted: false,
                new ProgressPrescriptionSnapshot(2, 8, 10, 1, 2, 120),
                [
                    new ProgressCompletedSet(1, 100m, 9, 2, 8, 10, 1, 2),
                    new ProgressCompletedSet(2, 90m, 9, 2, 8, 10, 1, 2)
                ]);

            var exposures = new[]
            {
                MakeExposure(daysAgo: 14, weight: 100m, reps: [8, 8], rirs: [2, 2], plannedSets: 2),
                MakeExposure(daysAgo: 7, weight: 100m, reps: [9, 9], rirs: [2, 2], plannedSets: 2),
                mixedLoad
            };

            var result = LongitudinalPerformanceAnalyzer.Analyze(ExerciseId, EvalUtc, exposures);

            Assert.Equal(LongitudinalPerformanceClassification.InsufficientEvidence, result.PrimaryClassification);
            Assert.Contains(LongitudinalReasonCode.MixedLoadExcluded, result.ReasonCodes);
        }

        // 21. Zero external load (bodyweight) tracks reps cleanly without load progression
        [Fact]
        public void Case21_ZeroExternalLoad_EvaluatesRepProgressionConservatively()
        {
            var exposures = new[]
            {
                MakeExposure(daysAgo: 21, weight: 0m, reps: [8, 8, 8], rirs: [2, 2, 2], plannedSets: 3, minReps: 6, maxReps: 15),
                MakeExposure(daysAgo: 14, weight: 0m, reps: [10, 10, 10], rirs: [2, 2, 2], plannedSets: 3, minReps: 6, maxReps: 15),
                MakeExposure(daysAgo: 7, weight: 0m, reps: [12, 12, 11], rirs: [2, 2, 2], plannedSets: 3, minReps: 6, maxReps: 15)
            };

            var result = LongitudinalPerformanceAnalyzer.Analyze(ExerciseId, EvalUtc, exposures);

            Assert.Equal(LongitudinalPerformanceClassification.ImprovingRepetitions, result.PrimaryClassification);
            Assert.Contains(LongitudinalReasonCode.ZeroExternalLoad, result.ReasonCodes);
        }

        // 22. Extra sets preserved as contextual count without distorting planned reps
        [Fact]
        public void Case22_ExtraSets_DoNotInflatePlannedTotalRepetitions()
        {
            var withExtra = new LongitudinalHistoricalExposure(
                Guid.NewGuid(), Guid.NewGuid(), ExerciseId, EvalUtc.AddDays(-2),
                EstadoSesionEntrenamiento.Completada, IsOmitted: false,
                new ProgressPrescriptionSnapshot(3, 6, 10, 1, 2, 120),
                [
                    new ProgressCompletedSet(1, 80m, 8, 2, 6, 10, 1, 2),
                    new ProgressCompletedSet(2, 80m, 8, 2, 6, 10, 1, 2),
                    new ProgressCompletedSet(3, 80m, 8, 2, 6, 10, 1, 2),
                    new ProgressCompletedSet(4, 80m, 15, 0) // extra set
                ]);

            var exposures = new[]
            {
                MakeExposure(daysAgo: 14, weight: 80m, reps: [8, 8, 8], rirs: [2, 2, 2], plannedSets: 3, minReps: 6, maxReps: 10),
                MakeExposure(daysAgo: 7, weight: 80m, reps: [8, 8, 8], rirs: [2, 2, 2], plannedSets: 3, minReps: 6, maxReps: 10),
                withExtra
            };

            var result = LongitudinalPerformanceAnalyzer.Analyze(ExerciseId, EvalUtc, exposures);

            Assert.Equal(LongitudinalPerformanceClassification.StablePerformance, result.PrimaryClassification);
            Assert.Equal(1, result.ComparableExposures.Last().ExtraSetCount);
            Assert.Equal(24, result.ComparableExposures.Last().TotalEvaluableRepetitions);
        }

        // 23. Incomplete exposures excluded
        [Fact]
        public void Case23_IncompleteExposures_ExcludedFromComparability()
        {
            var incomplete = MakeExposure(daysAgo: 2, weight: 100m, reps: [8, 8], rirs: [2, 2], plannedSets: 4);
            var exposures = new[]
            {
                MakeExposure(daysAgo: 14, weight: 100m, reps: [8, 8, 8, 8], rirs: [2, 2, 2, 2]),
                MakeExposure(daysAgo: 7, weight: 100m, reps: [9, 9, 9, 9], rirs: [2, 2, 2, 2]),
                incomplete
            };

            var result = LongitudinalPerformanceAnalyzer.Analyze(ExerciseId, EvalUtc, exposures);

            Assert.Equal(LongitudinalPerformanceClassification.InsufficientEvidence, result.PrimaryClassification);
            Assert.Contains(LongitudinalReasonCode.IncompleteExposureExcluded, result.ReasonCodes);
        }

        // 24. Omitted exercises excluded (not treated as failure)
        [Fact]
        public void Case24_OmittedExercises_ExcludedAndNotTreatedAsDecline()
        {
            var omitted = MakeExposure(daysAgo: 2, weight: 100m, reps: [8], rirs: [2], plannedSets: 4, isOmitted: true);
            var exposures = new[]
            {
                MakeExposure(daysAgo: 14, weight: 100m, reps: [8, 8, 8, 8], rirs: [2, 2, 2, 2]),
                MakeExposure(daysAgo: 7, weight: 100m, reps: [8, 8, 8, 8], rirs: [2, 2, 2, 2]),
                omitted
            };

            var result = LongitudinalPerformanceAnalyzer.Analyze(ExerciseId, EvalUtc, exposures);

            Assert.Equal(LongitudinalPerformanceClassification.InsufficientEvidence, result.PrimaryClassification);
            Assert.Contains(LongitudinalReasonCode.OmittedExposureExcluded, result.ReasonCodes);
        }

        // 25. Cancelled sessions excluded
        [Fact]
        public void Case25_CancelledSessions_ExcludedAsPrimaryEvidence()
        {
            var exposures = new[]
            {
                MakeExposure(daysAgo: 14, weight: 100m, reps: [8, 8, 8, 8], rirs: [2, 2, 2, 2]),
                MakeExposure(daysAgo: 7, weight: 100m, reps: [9, 9, 9, 9], rirs: [2, 2, 2, 2]),
                MakeExposure(daysAgo: 2, weight: 100m, reps: [10, 10, 10, 10], rirs: [2, 2, 2, 2], state: EstadoSesionEntrenamiento.Cancelada)
            };

            var result = LongitudinalPerformanceAnalyzer.Analyze(ExerciseId, EvalUtc, exposures);

            Assert.Equal(LongitudinalPerformanceClassification.InsufficientEvidence, result.PrimaryClassification);
            Assert.Contains(result.ExcludedExposures, e => e.Reason == LongitudinalExclusionReason.NotCompletedSession);
        }

        // 26. Active sessions excluded
        [Fact]
        public void Case26_ActiveSessions_ExcludedAsPrimaryEvidence()
        {
            var exposures = new[]
            {
                MakeExposure(daysAgo: 14, weight: 100m, reps: [8, 8, 8, 8], rirs: [2, 2, 2, 2]),
                MakeExposure(daysAgo: 7, weight: 100m, reps: [9, 9, 9, 9], rirs: [2, 2, 2, 2]),
                MakeExposure(daysAgo: 1, weight: 100m, reps: [10, 10, 10, 10], rirs: [2, 2, 2, 2], state: EstadoSesionEntrenamiento.EnCurso)
            };

            var result = LongitudinalPerformanceAnalyzer.Analyze(ExerciseId, EvalUtc, exposures);

            Assert.Equal(LongitudinalPerformanceClassification.InsufficientEvidence, result.PrimaryClassification);
            Assert.Contains(result.ExcludedExposures, e => e.Reason == LongitudinalExclusionReason.NotCompletedSession);
        }

        // 27. Multiple exposures in same session never double-counted or arbitrarily selected as best
        [Fact]
        public void Case27_MultipleExposuresInSameSession_NeverCountedAsMultipleSessions()
        {
            var sharedSession = Guid.NewGuid();
            var exposures = new[]
            {
                MakeExposure(daysAgo: 14, weight: 100m, reps: [8, 8, 8, 8], rirs: [2, 2, 2, 2]),
                MakeExposure(daysAgo: 7, weight: 100m, reps: [9, 9, 9, 9], rirs: [2, 2, 2, 2], sessionId: sharedSession),
                MakeExposure(daysAgo: 7, weight: 100m, reps: [10, 10, 10, 10], rirs: [2, 2, 2, 2], sessionId: sharedSession)
            };

            var result = LongitudinalPerformanceAnalyzer.Analyze(ExerciseId, EvalUtc, exposures);

            Assert.Equal(LongitudinalPerformanceClassification.InsufficientEvidence, result.PrimaryClassification);
            Assert.Equal(1, result.ComparableSessionCount);
            Assert.Contains(LongitudinalReasonCode.MultipleSameSessionExposuresExcluded, result.ReasonCodes);
        }

        // 28. Data outside 56-day window excluded
        [Fact]
        public void Case28_ExposuresOutsideWindow_ExcludedAndNotUsedToBackfill()
        {
            var exposures = new[]
            {
                MakeExposure(daysAgo: 70, weight: 100m, reps: [7, 7, 7, 7], rirs: [2, 2, 2, 2]), // outside 56 days
                MakeExposure(daysAgo: 14, weight: 100m, reps: [9, 9, 9, 9], rirs: [2, 2, 2, 2]),
                MakeExposure(daysAgo: 4, weight: 100m, reps: [10, 10, 10, 10], rirs: [2, 2, 2, 2])
            };

            var result = LongitudinalPerformanceAnalyzer.Analyze(ExerciseId, EvalUtc, exposures);

            Assert.Equal(LongitudinalPerformanceClassification.InsufficientEvidence, result.PrimaryClassification);
            Assert.Equal(2, result.ComparableSessionCount);
            Assert.Contains(LongitudinalReasonCode.ExposuresOutsideWindowExcluded, result.ReasonCodes);
        }

        // 29. Maximum 8 distinct sessions enforced
        [Fact]
        public void Case29_MaxEightDistinctSessions_CapsComparableWindowAtEight()
        {
            var exposures = Enumerable.Range(1, 10)
                .Select(i => MakeExposure(daysAgo: i * 4, weight: 80m, reps: [8, 8, 8, 8], rirs: [2, 2, 2, 2]))
                .ToArray();

            var result = LongitudinalPerformanceAnalyzer.Analyze(ExerciseId, EvalUtc, exposures);

            Assert.Equal(8, result.SessionsConsidered);
            Assert.Equal(8, result.ComparableSessionCount);
            Assert.Equal(2, result.ExcludedExposures.Count(e => e.Reason == LongitudinalExclusionReason.OutsideWindow));
        }

        // 30. Exactly 3 comparable sessions (1 baseline + 2 recent)
        [Fact]
        public void Case30_ExactlyThreeComparableSessions_UsesFirstAsBaselineAndNextTwoForConsistency()
        {
            var exposures = new[]
            {
                MakeExposure(daysAgo: 14, weight: 80m, reps: [7, 7, 7, 7], rirs: [2, 2, 2, 2], minReps: 6, maxReps: 10), // 28
                MakeExposure(daysAgo: 7, weight: 80m, reps: [8, 8, 8, 8], rirs: [2, 2, 2, 2], minReps: 6, maxReps: 10),  // 32
                MakeExposure(daysAgo: 2, weight: 80m, reps: [9, 8, 8, 8], rirs: [2, 2, 2, 2], minReps: 6, maxReps: 10)   // 33
            };

            var result = LongitudinalPerformanceAnalyzer.Analyze(ExerciseId, EvalUtc, exposures);

            Assert.Equal(LongitudinalPerformanceClassification.ImprovingRepetitions, result.PrimaryClassification);
            Assert.Equal(EvidenceLevel.Medium, result.EvidenceLevel);
            Assert.Equal(1, result.BaselineMetrics!.SessionCount);
            Assert.Equal(2, result.RecentMetrics!.SessionCount);
        }

        // 31. Four sessions in less than 21 days -> StablePerformance (NOT PossiblePlateau)
        [Fact]
        public void Case31_FourSessionsUnder21Days_ClassifiedAsStableNotPlateau()
        {
            var exposures = new[]
            {
                MakeExposure(daysAgo: 15, weight: 80m, reps: [8, 8, 7, 7], rirs: [1, 1, 1, 1], minReps: 6, maxReps: 10),
                MakeExposure(daysAgo: 11, weight: 80m, reps: [8, 8, 7, 7], rirs: [1, 1, 1, 1], minReps: 6, maxReps: 10),
                MakeExposure(daysAgo: 7, weight: 80m, reps: [8, 8, 7, 7], rirs: [1, 1, 1, 1], minReps: 6, maxReps: 10),
                MakeExposure(daysAgo: 2, weight: 80m, reps: [8, 8, 7, 7], rirs: [1, 1, 1, 1], minReps: 6, maxReps: 10)
            };

            var result = LongitudinalPerformanceAnalyzer.Analyze(ExerciseId, EvalUtc, exposures);

            Assert.Equal(LongitudinalPerformanceClassification.StablePerformance, result.PrimaryClassification);
            Assert.True(result.ObservedChanges!.TimeSpanDays < 21);
        }

        // 32. Four sessions over >= 21 days -> PossiblePlateau
        [Fact]
        public void Case32_FourSessionsOver21Days_ClassifiedAsPossiblePlateau()
        {
            var exposures = new[]
            {
                MakeExposure(daysAgo: 25, weight: 80m, reps: [8, 8, 7, 7], rirs: [1, 1, 1, 1], minReps: 6, maxReps: 10),
                MakeExposure(daysAgo: 18, weight: 80m, reps: [8, 8, 7, 7], rirs: [1, 1, 1, 1], minReps: 6, maxReps: 10),
                MakeExposure(daysAgo: 11, weight: 80m, reps: [8, 8, 7, 7], rirs: [1, 1, 1, 1], minReps: 6, maxReps: 10),
                MakeExposure(daysAgo: 4, weight: 80m, reps: [8, 8, 7, 7], rirs: [1, 1, 1, 1], minReps: 6, maxReps: 10)
            };

            var result = LongitudinalPerformanceAnalyzer.Analyze(ExerciseId, EvalUtc, exposures);

            Assert.Equal(LongitudinalPerformanceClassification.PossiblePlateau, result.PrimaryClassification);
            Assert.True(result.ObservedChanges!.TimeSpanDays >= 21);
        }

        // 33. Stable reps with efficiency improvement -> ImprovingEfficiency (NOT PossiblePlateau)
        [Fact]
        public void Case33_StableRepsWithEfficiencyImprovementOver21Days_IsImprovingEfficiencyNotPlateau()
        {
            var exposures = new[]
            {
                MakeExposure(daysAgo: 28, weight: 80m, reps: [8, 8, 7, 7], rirs: [1, 1, 1, 1], minReps: 6, maxReps: 10),
                MakeExposure(daysAgo: 21, weight: 80m, reps: [8, 8, 7, 7], rirs: [1, 1, 1, 1], minReps: 6, maxReps: 10),
                MakeExposure(daysAgo: 10, weight: 80m, reps: [8, 8, 7, 7], rirs: [2, 2, 2, 2], minReps: 6, maxReps: 10),
                MakeExposure(daysAgo: 3, weight: 80m, reps: [8, 8, 7, 7], rirs: [2, 2, 2, 2], minReps: 6, maxReps: 10)
            };

            var result = LongitudinalPerformanceAnalyzer.Analyze(ExerciseId, EvalUtc, exposures);

            Assert.Equal(LongitudinalPerformanceClassification.ImprovingEfficiency, result.PrimaryClassification);
        }

        // 34. Top-range mastery without load progression -> StablePerformance (NOT PossiblePlateau)
        [Fact]
        public void Case34_TopRangeMasteryWithoutLoadProgression_IsNotPossiblePlateau()
        {
            var exposures = new[]
            {
                MakeExposure(daysAgo: 28, weight: 80m, reps: [10, 10, 10, 10], rirs: [2, 2, 2, 2], minReps: 6, maxReps: 10),
                MakeExposure(daysAgo: 21, weight: 80m, reps: [10, 10, 10, 10], rirs: [2, 2, 2, 2], minReps: 6, maxReps: 10),
                MakeExposure(daysAgo: 12, weight: 80m, reps: [10, 10, 10, 10], rirs: [2, 2, 2, 2], minReps: 6, maxReps: 10),
                MakeExposure(daysAgo: 3, weight: 80m, reps: [10, 10, 10, 10], rirs: [2, 2, 2, 2], minReps: 6, maxReps: 10)
            };

            var result = LongitudinalPerformanceAnalyzer.Analyze(ExerciseId, EvalUtc, exposures);

            Assert.Equal(LongitudinalPerformanceClassification.StablePerformance, result.PrimaryClassification);
            Assert.Contains(LongitudinalReasonCode.TopRangeMasteredWithoutLoadProgression, result.ReasonCodes);
        }

        // 35. Simultaneous positive signals: ImprovingRepetitions + ImprovingEfficiency
        [Fact]
        public void Case35_SimultaneousPositiveSignals_PreservesPrimaryAndComplementary()
        {
            var exposures = new[]
            {
                MakeExposure(daysAgo: 28, weight: 80m, reps: [7, 7, 7, 7], rirs: [1, 1, 1, 1], minReps: 6, maxReps: 10),
                MakeExposure(daysAgo: 21, weight: 80m, reps: [8, 7, 7, 7], rirs: [1, 1, 1, 1], minReps: 6, maxReps: 10),
                MakeExposure(daysAgo: 12, weight: 80m, reps: [9, 9, 9, 8], rirs: [2, 2, 2, 2], minReps: 6, maxReps: 10),
                MakeExposure(daysAgo: 3, weight: 80m, reps: [9, 9, 9, 9], rirs: [2, 2, 2, 2], minReps: 6, maxReps: 10)
            };

            var result = LongitudinalPerformanceAnalyzer.Analyze(ExerciseId, EvalUtc, exposures);

            Assert.Equal(LongitudinalPerformanceClassification.ImprovingRepetitions, result.PrimaryClassification);
            Assert.Contains(LongitudinalPerformanceClassification.ImprovingEfficiency, result.ComplementarySignals);
        }

        // 36. Contradictory signals: fewer reps with much easier RIR -> InsufficientEvidence
        [Fact]
        public void Case36_ContradictorySignals_RepDropWithSignificantlyLowerEffort_DoesNotForceDecline()
        {
            var exposures = new[]
            {
                MakeExposure(daysAgo: 28, weight: 100m, reps: [9, 9, 9, 9], rirs: [1, 1, 1, 1], minReps: 6, maxReps: 10),
                MakeExposure(daysAgo: 21, weight: 100m, reps: [9, 9, 9, 9], rirs: [1, 1, 1, 1], minReps: 6, maxReps: 10),
                MakeExposure(daysAgo: 12, weight: 100m, reps: [7, 7, 7, 7], rirs: [3, 3, 3, 3], minReps: 6, maxReps: 10),
                MakeExposure(daysAgo: 3, weight: 100m, reps: [7, 7, 7, 7], rirs: [3, 3, 3, 3], minReps: 6, maxReps: 10)
            };

            var result = LongitudinalPerformanceAnalyzer.Analyze(ExerciseId, EvalUtc, exposures);

            Assert.Equal(LongitudinalPerformanceClassification.InsufficientEvidence, result.PrimaryClassification);
            Assert.Contains(LongitudinalReasonCode.RepDropOffsetByLowerEffort, result.ReasonCodes);
            Assert.Contains(LongitudinalReasonCode.ContradictorySignalsDetected, result.ReasonCodes);
        }

        // 37. User isolation through internal MediatR query handler
        [Fact]
        public async Task Case37_InternalUseCase_EnforcesUserIsolation()
        {
            var userA = "user-a";
            var userB = "user-b";

            var repo = new StubLongitudinalRepository(new Dictionary<string, IReadOnlyCollection<LongitudinalHistoricalExposure>>
            {
                [userA] =
                [
                    MakeExposure(daysAgo: 21, weight: 80m, reps: [7, 7, 7, 7], rirs: [2, 2, 2, 2], minReps: 6, maxReps: 10),
                    MakeExposure(daysAgo: 14, weight: 80m, reps: [8, 8, 8, 8], rirs: [2, 2, 2, 2], minReps: 6, maxReps: 10),
                    MakeExposure(daysAgo: 7, weight: 80m, reps: [9, 9, 9, 8], rirs: [2, 2, 2, 2], minReps: 6, maxReps: 10)
                ],
                [userB] =
                [
                    MakeExposure(daysAgo: 21, weight: 140m, reps: [9, 9, 9, 9], rirs: [1, 1, 1, 1], minReps: 6, maxReps: 10),
                    MakeExposure(daysAgo: 14, weight: 140m, reps: [7, 7, 7, 7], rirs: [1, 1, 1, 1], minReps: 6, maxReps: 10),
                    MakeExposure(daysAgo: 7, weight: 140m, reps: [6, 6, 6, 6], rirs: [0, 0, 0, 0], minReps: 6, maxReps: 10)
                ]
            });

            var handler = new AnalyzeExerciseLongitudinalPerformanceQueryHandler(
                new StubCurrentUserService(userA),
                new StubExerciseRepository(new Ejercicio { Id = ExerciseId, Nombre = "Press banca", GrupoMuscularPrincipal = "Pecho", Activo = true }),
                repo);

            var result = await handler.Handle(
                new AnalyzeExerciseLongitudinalPerformanceQuery(ExerciseId, EvalUtc),
                CancellationToken.None);

            Assert.Equal(LongitudinalPerformanceClassification.ImprovingRepetitions, result.PrimaryClassification);
            Assert.Equal(80m, result.BaselineMetrics!.MedianReferenceLoad);
        }

        // 38. Strict determinism with identical inputs, policy, and evaluation date
        [Fact]
        public void Case38_Determinism_IdenticalInputsProduceIdenticalResult()
        {
            var exposures = new[]
            {
                MakeExposure(daysAgo: 30, weight: 100m, reps: [7, 7, 7, 7], rirs: [2, 2, 1, 1], minReps: 6, maxReps: 10),
                MakeExposure(daysAgo: 20, weight: 100m, reps: [8, 8, 8, 7], rirs: [2, 2, 1, 1], minReps: 6, maxReps: 10),
                MakeExposure(daysAgo: 10, weight: 100m, reps: [9, 9, 8, 8], rirs: [2, 2, 1, 1], minReps: 6, maxReps: 10),
                MakeExposure(daysAgo: 2, weight: 100m, reps: [10, 9, 9, 9], rirs: [2, 2, 1, 1], minReps: 6, maxReps: 10)
            };

            var first = LongitudinalPerformanceAnalyzer.Analyze(ExerciseId, EvalUtc, exposures);
            var second = LongitudinalPerformanceAnalyzer.Analyze(ExerciseId, EvalUtc, exposures);

            Assert.Equal(first.PrimaryClassification, second.PrimaryClassification);
            Assert.Equal(first.EvidenceLevel, second.EvidenceLevel);
            Assert.Equal(first.PolicyVersion, second.PolicyVersion);
            Assert.Equal(first.ReasonCodes, second.ReasonCodes);
            Assert.Equal(first.BaselineMetrics, second.BaselineMetrics);
            Assert.Equal(first.RecentMetrics, second.RecentMetrics);
            Assert.Equal(first.ObservedChanges, second.ObservedChanges);
        }

        private static LongitudinalHistoricalExposure MakeExposure(
            int daysAgo,
            decimal weight,
            int[] reps,
            int?[] rirs,
            int plannedSets = 4,
            int minReps = 8,
            int maxReps = 10,
            int minRir = 1,
            int maxRir = 2,
            bool isOmitted = false,
            EstadoSesionEntrenamiento state = EstadoSesionEntrenamiento.Completada,
            Guid? sessionId = null)
        {
            var sets = reps
                .Select((r, idx) => new ProgressCompletedSet(
                    idx + 1,
                    weight,
                    r,
                    idx < rirs.Length ? rirs[idx] : null,
                    minReps,
                    maxReps,
                    minRir,
                    maxRir))
                .ToList();

            return new LongitudinalHistoricalExposure(
                Guid.NewGuid(),
                sessionId ?? Guid.NewGuid(),
                ExerciseId,
                EvalUtc.AddDays(-daysAgo),
                state,
                isOmitted,
                new ProgressPrescriptionSnapshot(plannedSets, minReps, maxReps, minRir, maxRir, 120),
                sets);
        }

        private sealed class StubCurrentUserService(string userId) : ICurrentUserService
        {
            public string? UserId => userId;
        }

        private sealed class StubExerciseRepository(Ejercicio exercise) : IExerciseRepository
        {
            public Task<IReadOnlyCollection<Ejercicio>> GetActiveAsync(CancellationToken cancellationToken = default)
                => Task.FromResult<IReadOnlyCollection<Ejercicio>>([exercise]);
            public Task<Ejercicio?> GetActiveByIdAsync(Guid id, CancellationToken cancellationToken = default)
                => Task.FromResult<Ejercicio?>(id == exercise.Id ? exercise : null);
            public Task<Ejercicio?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
                => Task.FromResult<Ejercicio?>(id == exercise.Id ? exercise : null);
            public Task<IReadOnlyCollection<Guid>> GetValidActiveIdsAsync(IEnumerable<Guid> ids, CancellationToken cancellationToken = default)
                => Task.FromResult<IReadOnlyCollection<Guid>>(ids.Contains(exercise.Id) ? [exercise.Id] : []);
        }

        private sealed class StubLongitudinalRepository(
            IReadOnlyDictionary<string, IReadOnlyCollection<LongitudinalHistoricalExposure>> byUser)
            : ITrainingSessionRepository
        {
            public Task<IReadOnlyCollection<LongitudinalHistoricalExposure>> GetLongitudinalExerciseExposuresByUserIdAsync(
                Guid exerciseId,
                string userId,
                DateTime fromUtc,
                DateTime toUtcInclusive,
                int maxDistinctSessions,
                CancellationToken cancellationToken = default)
                => Task.FromResult(byUser.TryGetValue(userId, out var list)
                    ? list
                    : (IReadOnlyCollection<LongitudinalHistoricalExposure>)[]);

            public Task<TrainingPatternHistoryQueryResult> GetCompletedSessionsForPatternAnalysisAsync(string userId, DateTime fromUtc, DateTime toUtcInclusive, int maxDistinctSessions, CancellationToken cancellationToken = default) => throw new NotImplementedException();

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
            public Task AddAsync(SesionEntrenamiento session, CancellationToken cancellationToken = default) => throw new NotImplementedException();
            public Task<Entrenate.Application.Coach.AdaptiveTraining.DTOs.AdaptiveSessionPersistenceResult> ConfirmAdaptiveSessionAsync(SesionEntrenamiento session, SesionAdaptacion adaptation, CancellationToken cancellationToken = default) => throw new NotImplementedException();
            public Task SaveChangesAsync(CancellationToken cancellationToken = default) => throw new NotImplementedException();
        }
    }
}
