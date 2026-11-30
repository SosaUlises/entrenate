namespace Entrenate.Application.Coach.Evidence
{
    public enum HistoricalTargetProvenance
    {
        PersistedSetSnapshot = 1,
        ExerciseSessionFallback = 2,
        Unavailable = 3
    }

    public enum HistoricalRepetitionEvaluation
    {
        NotEvaluable = 0,
        BelowTarget = 1,
        WithinTarget = 2,
        AboveTarget = 3
    }

    public enum HistoricalEffortEvaluation
    {
        NotEvaluable = 0,
        HarderThanTarget = 1,
        OnTarget = 2,
        EasierThanTarget = 3
    }

    public sealed record HistoricalSetTarget(
        int? MinReps,
        int? MaxReps,
        int? MinRir,
        int? MaxRir,
        HistoricalTargetProvenance Provenance)
    {
        public static HistoricalSetTarget UnavailableTarget { get; } =
            new(null, null, null, null, HistoricalTargetProvenance.Unavailable);

        public bool HasRepetitionTarget =>
            MinReps.HasValue &&
            MaxReps.HasValue &&
            MinReps.Value >= 1 &&
            MaxReps.Value >= MinReps.Value;

        public bool HasRirTarget =>
            MinRir.HasValue &&
            MaxRir.HasValue &&
            MinRir.Value >= 0 &&
            MaxRir.Value <= 5 &&
            MaxRir.Value >= MinRir.Value;

        public bool HasCompleteTarget =>
            HasRepetitionTarget && HasRirTarget;

        public bool HasSameTargetValues(HistoricalSetTarget other)
        {
            ArgumentNullException.ThrowIfNull(other);

            return MinReps == other.MinReps &&
                MaxReps == other.MaxReps &&
                MinRir == other.MinRir &&
                MaxRir == other.MaxRir;
        }
    }

    public sealed record HistoricalSetEvidenceInput(
        Guid ExerciseId,
        Guid SessionId,
        Guid ExerciseSessionId,
        DateTime SessionStartedAtUtc,
        Guid? SetId,
        int SetNumber,
        decimal Weight,
        int Repetitions,
        int? Rir,
        bool IsCompleted,
        DateTime? RecordedAtUtc,
        int PlannedSets,
        int? SnapshotMinReps,
        int? SnapshotMaxReps,
        int? SnapshotMinRir,
        int? SnapshotMaxRir,
        int? ExerciseMinReps,
        int? ExerciseMaxReps,
        int? ExerciseMinRir,
        int? ExerciseMaxRir);

    public sealed record HistoricalSetEvidence(
        Guid ExerciseId,
        Guid SessionId,
        Guid ExerciseSessionId,
        DateTime SessionStartedAtUtc,
        Guid? SetId,
        int SetNumber,
        decimal Weight,
        int Repetitions,
        int? Rir,
        bool IsPlannedSet,
        bool IsValidSet,
        HistoricalSetTarget Target,
        bool IsEvaluable,
        HistoricalRepetitionEvaluation RepetitionEvaluation,
        bool ReachedUpperRepetitionTarget,
        int RepetitionShortfall,
        HistoricalEffortEvaluation EffortEvaluation,
        int RirShortfall)
    {
        public bool HasRepetitionDeviation =>
            RepetitionEvaluation == HistoricalRepetitionEvaluation.BelowTarget;

        public bool HasExcessiveEffort =>
            EffortEvaluation == HistoricalEffortEvaluation.HarderThanTarget;

        public bool MetRepetitionTarget =>
            RepetitionEvaluation == HistoricalRepetitionEvaluation.WithinTarget;
    }
}
