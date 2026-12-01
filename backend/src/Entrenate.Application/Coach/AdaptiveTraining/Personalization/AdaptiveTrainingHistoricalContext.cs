using Entrenate.Application.Coach.Longitudinal;
using Entrenate.Application.Coach.Progress.Recommendations;

namespace Entrenate.Application.Coach.AdaptiveTraining.Personalization
{
    public sealed record AdaptiveHistoricalExerciseTrend(
        Guid ExerciseId,
        string ExerciseName,
        LongitudinalPerformanceClassification PrimaryClassification,
        IReadOnlyList<LongitudinalPerformanceClassification> ComplementarySignals,
        EvidenceLevel EvidenceLevel,
        int ComparableSessionCount,
        IReadOnlyList<string> InterpretationLimitations);

    public sealed record AdaptiveHistoricalExercisePattern(
        Guid ExerciseId,
        string ExerciseName,
        TrainingPatternType PatternType,
        EvidenceLevel EvidenceLevel,
        int OccurrenceCount,
        int OpportunityCount,
        decimal RecurrenceRatio);

    public sealed record AdaptiveHistoricalSessionPattern(
        TrainingPatternType PatternType,
        EvidenceLevel EvidenceLevel,
        int OccurrenceCount,
        int OpportunityCount,
        decimal RecurrenceRatio);

    public sealed record AdaptiveTrainingHistoricalContext(
        DateTime EvaluatedAtUtc,
        string PatternPolicyVersion,
        DateTime WindowStartUtc,
        DateTime WindowEndUtc,
        int SessionsConsidered,
        bool IsHistoryTruncated,
        IReadOnlyDictionary<Guid, AdaptiveHistoricalExerciseTrend> ExerciseTrendsById,
        IReadOnlyDictionary<Guid, IReadOnlyList<AdaptiveHistoricalExercisePattern>> ExercisePatternsById,
        IReadOnlyList<AdaptiveHistoricalSessionPattern> SessionPatterns,
        int? HistoricalAvailableMinutesMedian,
        IReadOnlyList<string> Limitations)
    {
        public static AdaptiveTrainingHistoricalContext FromPatternAnalysis(
            TrainingPatternAnalysis analysis)
        {
            ArgumentNullException.ThrowIfNull(analysis);

            var trendsById = new Dictionary<Guid, AdaptiveHistoricalExerciseTrend>();
            foreach (var evidence in analysis.ExerciseEvidence)
            {
                var trend = evidence.LongitudinalTrend;
                if (trend is null)
                {
                    continue;
                }

                trendsById[evidence.ExerciseId] = new AdaptiveHistoricalExerciseTrend(
                    evidence.ExerciseId,
                    evidence.ExerciseName,
                    trend.PrimaryClassification,
                    trend.ComplementarySignals.ToArray(),
                    trend.EvidenceLevel,
                    trend.ComparableSessionCount,
                    trend.InterpretationLimitations.ToArray());
            }

            var exercisePatternsById = analysis.DetectedPatterns
                .Where(p => p.ExerciseId.HasValue)
                .GroupBy(p => p.ExerciseId!.Value)
                .ToDictionary(
                    g => g.Key,
                    g => (IReadOnlyList<AdaptiveHistoricalExercisePattern>)g
                        .Select(p => new AdaptiveHistoricalExercisePattern(
                            p.ExerciseId!.Value,
                            p.ExerciseName ?? string.Empty,
                            p.Type,
                            p.EvidenceLevel,
                            p.OccurrenceCount,
                            p.EvaluableOpportunities,
                            p.OccurrenceRatio))
                        .ToArray());

            var sessionPatterns = analysis.DetectedPatterns
                .Where(p => !p.ExerciseId.HasValue)
                .Select(p => new AdaptiveHistoricalSessionPattern(
                    p.Type,
                    p.EvidenceLevel,
                    p.OccurrenceCount,
                    p.EvaluableOpportunities,
                    p.OccurrenceRatio))
                .ToArray();

            int? medianObservedDurationMinutes = analysis.WorkloadSummary.MedianObservedSessionDurationMinutes.HasValue
                ? (int)Math.Round(analysis.WorkloadSummary.MedianObservedSessionDurationMinutes.Value)
                : null;

            return new AdaptiveTrainingHistoricalContext(
                analysis.EvaluatedAtUtc,
                analysis.PolicyVersion,
                analysis.WindowStartUtc,
                analysis.WindowEndUtc,
                analysis.SessionsConsidered,
                analysis.IsHistoryTruncated,
                trendsById,
                exercisePatternsById,
                sessionPatterns,
                medianObservedDurationMinutes,
                analysis.Limitations.ToArray());
        }
    }
}
