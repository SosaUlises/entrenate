using Entrenate.Application.Coach.Evidence;

namespace Entrenate.Application.Coach.Progress.Analysis
{
    public record ProgressEvaluatedSetAnalysis(
        int SetNumber,
        decimal Weight,
        int Repetitions,
        int? Rir,
        RepClassification RepClassification,
        RirClassification RirClassification,
        HistoricalSetTarget? HistoricalTarget = null);

    public record ProgressExposureAnalysis(
        Guid ExerciseSessionId,
        Guid SessionId,
        Guid ExerciseId,
        DateTime StartedAt,
        ProgressPrescriptionSnapshot Prescription,
        ExposureCompleteness Completeness,
        int CompletedPlannedSets,
        IReadOnlyCollection<ProgressEvaluatedSetAnalysis> EvaluatedSets,
        IReadOnlyCollection<ProgressCompletedSet> ExtraSets,
        IReadOnlyCollection<int> MissingPlannedSetNumbers,
        decimal? RirCoverage,
        LoadClassification? LoadClassification,
        decimal? ReferenceLoad,
        bool HasRepetitionOverload,
        bool HasRirOverload,
        bool IsTopMastery,
        bool IsOverloaded,
        bool HasUniformPrescription = true,
        bool HasMixedTargetProvenance = false)
    {
        public bool HasReliableComparablePrescription =>
            HasUniformPrescription && !HasMixedTargetProvenance;

        public bool HasSameRelevantPrescription(ProgressExposureAnalysis other)
        {
            ArgumentNullException.ThrowIfNull(other);

            if (!HasReliableComparablePrescription ||
                !other.HasReliableComparablePrescription ||
                Prescription.PlannedSets != other.Prescription.PlannedSets)
            {
                return false;
            }

            var first = GetEffectiveTargetTuple();
            var second = other.GetEffectiveTargetTuple();

            return first == second;
        }

        private (int MinReps, int MaxReps, int MinRir, int MaxRir) GetEffectiveTargetTuple()
        {
            var setTarget = EvaluatedSets.FirstOrDefault()?.HistoricalTarget;
            if (setTarget is { HasCompleteTarget: true })
            {
                return (
                    setTarget.MinReps!.Value,
                    setTarget.MaxReps!.Value,
                    setTarget.MinRir!.Value,
                    setTarget.MaxRir!.Value);
            }

            return (
                Prescription.MinReps,
                Prescription.MaxReps,
                Prescription.MinRir,
                Prescription.MaxRir);
        }
    }
}
