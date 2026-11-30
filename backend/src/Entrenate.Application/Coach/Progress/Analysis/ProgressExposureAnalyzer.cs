using Entrenate.Application.Coach.Evidence;

namespace Entrenate.Application.Coach.Progress.Analysis
{
    public static class ProgressExposureAnalyzer
    {
        private const decimal OverloadThreshold = 0.5m;

        public static ProgressExposureAnalysis Analyze(
            ProgressExposure exposure)
        {
            ArgumentNullException.ThrowIfNull(exposure);

            var validSetEvidences = exposure.CompletedSets
                .Select(set => (
                    Set: set,
                    Evidence: HistoricalSetEvidenceEvaluator.Evaluate(
                        new HistoricalSetEvidenceInput(
                            exposure.ExerciseId,
                            exposure.SessionId,
                            exposure.ExerciseSessionId,
                            exposure.StartedAt,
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
                            exposure.Prescription.MaxRir))))
                .Where(item => item.Evidence.IsValidSet)
                .ToList();

            var plannedEvidences = validSetEvidences
                .Where(item => item.Evidence.IsPlannedSet)
                .OrderBy(item => item.Set.SetNumber)
                .ToList();

            var evaluatedSets = plannedEvidences
                .Select(item => MapEvaluatedSet(item.Evidence))
                .ToList();

            var extraSets = validSetEvidences
                .Where(item => !item.Evidence.IsPlannedSet)
                .OrderBy(item => item.Set.SetNumber)
                .Select(item => item.Set)
                .ToList();

            var completedPlannedSetNumbers = evaluatedSets
                .Select(set => set.SetNumber)
                .ToHashSet();

            var missingPlannedSetNumbers = Enumerable
                .Range(1, exposure.Prescription.PlannedSets)
                .Where(setNumber =>
                    !completedPlannedSetNumbers.Contains(setNumber))
                .ToList();

            var completeness = evaluatedSets.Count ==
                exposure.Prescription.PlannedSets
                    ? ExposureCompleteness.Full
                    : ExposureCompleteness.Partial;

            var hasUniformPrescription = HasUniformCompleteTargets(
                plannedEvidences.Select(item => item.Evidence).ToList());

            var hasMixedTargetProvenance =
                plannedEvidences.Any(item =>
                    item.Evidence.Target.Provenance ==
                        HistoricalTargetProvenance.PersistedSetSnapshot) &&
                plannedEvidences.Any(item =>
                    item.Evidence.Target.Provenance ==
                        HistoricalTargetProvenance.ExerciseSessionFallback);

            var knownRirSets = evaluatedSets
                .Where(set => set.Rir.HasValue)
                .ToList();

            var rirCoverage = evaluatedSets.Count == 0
                ? (decimal?)null
                : (decimal)knownRirSets.Count / evaluatedSets.Count;

            var loadClassification = ClassifyLoad(evaluatedSets);
            var referenceLoad = loadClassification ==
                LoadClassification.StableLoad
                    ? evaluatedSets[0].Weight
                    : loadClassification == LoadClassification.ZeroLoad
                        ? 0m
                        : (decimal?)null;

            var repEvaluableSets = plannedEvidences
                .Where(item => item.Evidence.Target.HasRepetitionTarget)
                .ToList();

            var belowRangeCount = repEvaluableSets.Count(item =>
                item.Evidence.HasRepetitionDeviation);

            var hasRepetitionOverload = repEvaluableSets.Count > 0 &&
                (decimal)belowRangeCount / repEvaluableSets.Count >=
                    OverloadThreshold;

            var rirEvaluableKnownSets = plannedEvidences
                .Where(item =>
                    item.Evidence.Rir.HasValue &&
                    item.Evidence.Target.HasRirTarget)
                .ToList();

            var harderThanTargetCount = rirEvaluableKnownSets.Count(item =>
                item.Evidence.HasExcessiveEffort);

            var hasRirOverload = rirCoverage >= OverloadThreshold &&
                rirEvaluableKnownSets.Count > 0 &&
                (decimal)harderThanTargetCount / rirEvaluableKnownSets.Count >=
                    OverloadThreshold;

            var isTopMastery =
                completeness == ExposureCompleteness.Full &&
                hasUniformPrescription &&
                !hasMixedTargetProvenance &&
                evaluatedSets.All(set =>
                    set.RepClassification == RepClassification.TopRange) &&
                evaluatedSets.All(set =>
                    set.RirClassification !=
                        RirClassification.HarderThanTarget);

            return new ProgressExposureAnalysis(
                exposure.ExerciseSessionId,
                exposure.SessionId,
                exposure.ExerciseId,
                exposure.StartedAt,
                exposure.Prescription,
                completeness,
                evaluatedSets.Count,
                evaluatedSets,
                extraSets,
                missingPlannedSetNumbers,
                rirCoverage,
                loadClassification,
                referenceLoad,
                hasRepetitionOverload,
                hasRirOverload,
                isTopMastery,
                hasRepetitionOverload || hasRirOverload,
                hasUniformPrescription,
                hasMixedTargetProvenance);
        }

        private static ProgressEvaluatedSetAnalysis MapEvaluatedSet(
            HistoricalSetEvidence evidence)
        {
            var repClassification = evidence.RepetitionEvaluation switch
            {
                HistoricalRepetitionEvaluation.BelowTarget =>
                    RepClassification.BelowRange,
                HistoricalRepetitionEvaluation.WithinTarget when
                    evidence.ReachedUpperRepetitionTarget =>
                        RepClassification.TopRange,
                HistoricalRepetitionEvaluation.AboveTarget =>
                    RepClassification.TopRange,
                _ => RepClassification.InRange
            };

            var rirClassification = evidence.EffortEvaluation switch
            {
                HistoricalEffortEvaluation.HarderThanTarget =>
                    RirClassification.HarderThanTarget,
                HistoricalEffortEvaluation.OnTarget =>
                    RirClassification.OnTarget,
                HistoricalEffortEvaluation.EasierThanTarget =>
                    RirClassification.EasierThanTarget,
                _ => RirClassification.Unknown
            };

            return new ProgressEvaluatedSetAnalysis(
                evidence.SetNumber,
                evidence.Weight,
                evidence.Repetitions,
                evidence.Rir,
                repClassification,
                rirClassification,
                evidence.Target);
        }

        private static bool HasUniformCompleteTargets(
            IReadOnlyList<HistoricalSetEvidence> evidences)
        {
            if (evidences.Count == 0 ||
                evidences.Any(item => !item.Target.HasCompleteTarget))
            {
                return false;
            }

            var firstTarget = evidences[0].Target;
            return evidences.All(item =>
                item.Target.HasSameTargetValues(firstTarget));
        }

        private static LoadClassification? ClassifyLoad(
            IReadOnlyList<ProgressEvaluatedSetAnalysis> evaluatedSets)
        {
            if (evaluatedSets.Count == 0)
            {
                return null;
            }

            if (evaluatedSets.All(set => set.Weight == 0m))
            {
                return LoadClassification.ZeroLoad;
            }

            var referenceLoad = evaluatedSets[0].Weight;

            return referenceLoad > 0m &&
                evaluatedSets.All(set => set.Weight == referenceLoad)
                    ? LoadClassification.StableLoad
                    : LoadClassification.MixedLoad;
        }
    }
}
