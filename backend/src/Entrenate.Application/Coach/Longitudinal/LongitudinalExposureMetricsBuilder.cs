using Entrenate.Application.Coach.Evidence;
using Entrenate.Application.Coach.Progress.Analysis;

namespace Entrenate.Application.Coach.Longitudinal
{
    public static class LongitudinalExposureMetricsBuilder
    {
        public static LongitudinalExposureMetrics Build(
            LongitudinalHistoricalExposure exposure,
            LongitudinalAnalysisPolicy? policy = null)
        {
            ArgumentNullException.ThrowIfNull(exposure);
            var activePolicy = policy ?? LongitudinalAnalysisPolicy.Default;

            var validEvidences = exposure.CompletedSets
                .Select(set => HistoricalSetEvidenceEvaluator.Evaluate(
                    new HistoricalSetEvidenceInput(
                        exposure.ExerciseId,
                        exposure.SessionId,
                        exposure.ExerciseSessionId,
                        exposure.StartedAtUtc,
                        SetId: null,
                        set.SetNumber,
                        set.Weight,
                        set.Repetitions,
                        set.Rir,
                        IsCompleted: true,
                        RecordedAtUtc: null,
                        exposure.Prescription.PlannedSets,
                        set.TargetMinReps,
                        set.TargetMaxReps,
                        set.TargetMinRir,
                        set.TargetMaxRir,
                        exposure.Prescription.MinReps,
                        exposure.Prescription.MaxReps,
                        exposure.Prescription.MinRir,
                        exposure.Prescription.MaxRir)))
                .Where(item => item.IsValidSet)
                .GroupBy(item => item.SetNumber)
                .Select(group => group.Last())
                .OrderBy(item => item.SetNumber)
                .ToList();

            var plannedEvidences = validEvidences
                .Where(item => item.IsPlannedSet)
                .ToList();

            var extraSetCount = validEvidences.Count(item => !item.IsPlannedSet);
            var completedPlannedSets = plannedEvidences.Count;
            var isComplete = !exposure.IsOmitted &&
                exposure.Prescription.PlannedSets >= 1 &&
                completedPlannedSets == exposure.Prescription.PlannedSets;

            var totalReps = plannedEvidences.Sum(item => item.Repetitions);
            var avgReps = completedPlannedSets == 0
                ? 0m
                : Math.Round((decimal)totalReps / completedPlannedSets, 4);

            var loadClassification = ClassifyLoad(plannedEvidences);
            var referenceLoad = loadClassification == LoadClassification.StableLoad
                ? plannedEvidences[0].Weight
                : loadClassification == LoadClassification.ZeroLoad
                    ? 0m
                    : (decimal?)null;

            var knownRirValues = plannedEvidences
                .Where(item => item.Rir.HasValue)
                .Select(item => (decimal)item.Rir!.Value)
                .ToList();

            var rirCoverage = completedPlannedSets == 0
                ? (decimal?)null
                : (decimal)knownRirValues.Count / completedPlannedSets;

            var representativeRir = knownRirValues.Count == 0
                ? (decimal?)null
                : CalculateMedian(knownRirValues);

            var rirsByPosition = Enumerable
                .Range(1, Math.Max(0, exposure.Prescription.PlannedSets))
                .Select(pos => plannedEvidences.FirstOrDefault(item => item.SetNumber == pos)?.Rir)
                .ToArray();

            var hasUniformPrescription = HasUniformCompleteTargets(plannedEvidences);
            var hasMixedProvenance =
                plannedEvidences.Any(item => item.Target.Provenance == HistoricalTargetProvenance.PersistedSetSnapshot) &&
                plannedEvidences.Any(item => item.Target.Provenance == HistoricalTargetProvenance.ExerciseSessionFallback);

            var dominantProvenance = plannedEvidences.Count == 0
                ? (HistoricalTargetProvenance?)null
                : plannedEvidences
                    .GroupBy(item => item.Target.Provenance)
                    .OrderByDescending(group => group.Count())
                    .ThenBy(group => (int)group.Key)
                    .First().Key;

            var effectiveUniformTarget = hasUniformPrescription
                ? plannedEvidences[0].Target
                : null;

            var repEvaluable = plannedEvidences
                .Where(item => item.Target.HasRepetitionTarget)
                .ToList();
            var repTargetMetCount = repEvaluable.Count(item => item.MetRepetitionTarget);
            var belowTargetRepCount = repEvaluable.Count(item => item.HasRepetitionDeviation);
            var topRangeRepCount = repEvaluable.Count(item => item.ReachedUpperRepetitionTarget);

            var hasRepetitionOverload = repEvaluable.Count > 0 &&
                (decimal)belowTargetRepCount / repEvaluable.Count >= activePolicy.OverloadRatioThreshold;

            var rirEvaluableKnown = plannedEvidences
                .Where(item => item.Rir.HasValue && item.Target.HasRirTarget)
                .ToList();
            var excessiveEffortCount = rirEvaluableKnown.Count(item => item.HasExcessiveEffort);

            var hasRirOverload = rirCoverage >= activePolicy.OverloadRatioThreshold &&
                rirEvaluableKnown.Count > 0 &&
                (decimal)excessiveEffortCount / rirEvaluableKnown.Count >= activePolicy.OverloadRatioThreshold;

            var isTopMastery =
                isComplete &&
                hasUniformPrescription &&
                !hasMixedProvenance &&
                repEvaluable.Count == completedPlannedSets &&
                topRangeRepCount == completedPlannedSets &&
                excessiveEffortCount == 0;

            return new LongitudinalExposureMetrics(
                exposure.ExerciseSessionId,
                exposure.SessionId,
                exposure.ExerciseId,
                exposure.StartedAtUtc,
                exposure.Prescription.PlannedSets,
                completedPlannedSets,
                extraSetCount,
                totalReps,
                avgReps,
                loadClassification,
                referenceLoad,
                rirCoverage,
                representativeRir,
                rirsByPosition,
                repTargetMetCount,
                belowTargetRepCount,
                topRangeRepCount,
                excessiveEffortCount,
                isComplete,
                exposure.IsOmitted,
                hasUniformPrescription,
                hasMixedProvenance,
                dominantProvenance,
                effectiveUniformTarget,
                hasRepetitionOverload,
                hasRirOverload,
                isTopMastery);
        }

        internal static decimal CalculateMedian(IReadOnlyList<decimal> values)
        {
            if (values.Count == 0)
                throw new InvalidOperationException("Cannot compute median of an empty sequence.");

            var sorted = values.OrderBy(v => v).ToArray();
            var mid = sorted.Length / 2;

            return sorted.Length % 2 == 1
                ? sorted[mid]
                : (sorted[mid - 1] + sorted[mid]) / 2m;
        }

        private static bool HasUniformCompleteTargets(
            IReadOnlyList<HistoricalSetEvidence> evidences)
        {
            if (evidences.Count == 0 || evidences.Any(item => !item.Target.HasCompleteTarget))
            {
                return false;
            }

            var first = evidences[0].Target;
            return evidences.All(item => item.Target.HasSameTargetValues(first));
        }

        private static LoadClassification? ClassifyLoad(
            IReadOnlyList<HistoricalSetEvidence> plannedEvidences)
        {
            if (plannedEvidences.Count == 0)
            {
                return null;
            }

            if (plannedEvidences.All(item => item.Weight == 0m))
            {
                return LoadClassification.ZeroLoad;
            }

            var first = plannedEvidences[0].Weight;
            return first > 0m && plannedEvidences.All(item => item.Weight == first)
                ? LoadClassification.StableLoad
                : LoadClassification.MixedLoad;
        }
    }
}
