using Entrenate.Application.Coach.Longitudinal;

namespace Entrenate.Application.Coach.RoutinePlanner.Personalization
{
    public sealed record RoutinePlannerHistoricalContext(
        DateTime EvaluatedAtUtc,
        string PatternPolicyVersion,
        int SessionsConsidered,
        bool IsHistoryTruncated,
        IReadOnlyDictionary<Guid, ExercisePatternEvidence> ExerciseEvidenceById,
        IReadOnlyCollection<TrainingPattern> Patterns,
        TrainingWorkloadSummary WorkloadSummary,
        AdaptationHistorySummary AdaptationSummary,
        IReadOnlyCollection<string> Limitations)
    {
        public static RoutinePlannerHistoricalContext FromPatternAnalysis(
            TrainingPatternAnalysis analysis)
        {
            ArgumentNullException.ThrowIfNull(analysis);

            return new RoutinePlannerHistoricalContext(
                analysis.EvaluatedAtUtc,
                analysis.PolicyVersion,
                analysis.SessionsConsidered,
                analysis.IsHistoryTruncated,
                analysis.ExerciseEvidence.ToDictionary(e => e.ExerciseId),
                analysis.DetectedPatterns,
                analysis.WorkloadSummary,
                analysis.AdaptationSummary,
                analysis.Limitations);
        }
    }
}
