namespace Entrenate.Application.Coach.Progress.Analysis
{
    public record ProgressPrescriptionSnapshot(
        int PlannedSets,
        int MinReps,
        int MaxReps,
        int MinRir,
        int MaxRir,
        int RestSeconds);

    public record ProgressCompletedSet(
        int SetNumber,
        decimal Weight,
        int Repetitions,
        int? Rir,
        int? TargetMinReps = null,
        int? TargetMaxReps = null,
        int? TargetMinRir = null,
        int? TargetMaxRir = null);

    public record ProgressExposure(
        Guid ExerciseSessionId,
        Guid SessionId,
        Guid ExerciseId,
        DateTime StartedAt,
        ProgressPrescriptionSnapshot Prescription,
        IReadOnlyCollection<ProgressCompletedSet> CompletedSets);
}
