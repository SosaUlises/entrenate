using Entrenate.Application.Coach.Progress.Recommendations;

namespace Entrenate.Application.Coach.RoutinePlanner.Personalization
{
    public enum RoutinePlannerHistoricalInfluenceType
    {
        PreferExerciseContinuity = 1,
        DeprioritizeRecurringOmittedAccessory = 2,
        PreferCompactTimeSelection = 3,
        IncreaseTargetRir = 4,
        InformPossiblePlateau = 5,
        InformDecliningPerformance = 6,
        InformRecurringMissedRepetitions = 7,
        InformRecurringReportedFatigue = 8,
        InformRecurringOmission = 9
    }

    public enum RoutinePlannerInfluenceDisposition
    {
        Applied = 1,
        ObservedOnly = 2,
        Discarded = 3
    }

    public sealed record RoutinePlannerHistoricalInfluence(
        RoutinePlannerHistoricalInfluenceType Type,
        RoutinePlannerInfluenceDisposition Disposition,
        Guid? ExerciseId,
        string? ExerciseCode,
        string? ExerciseName,
        EvidenceLevel EvidenceLevel,
        string ReasonCode,
        string? DiscardReason,
        string Summary);

    public sealed record RoutinePlannerPersonalizationPolicy(
        string PolicyVersion = "lti-1.3.0",
        decimal CompactDurationRatio = 0.95m,
        decimal MaxDurationIncreaseRatioForHistoricalTimeConstraint = 1.25m,
        int MaxRirIncrement = 1,
        int DomainMaxRir = 5)
    {
        public static RoutinePlannerPersonalizationPolicy Default { get; } = new();
    }

    public sealed class RoutinePlannerPersonalizationPlan
    {
        private readonly List<RoutinePlannerHistoricalInfluence> _influences = [];

        public string PolicyVersion { get; }
        public RoutinePlannerPersonalizationPolicy Policy { get; }
        public IReadOnlySet<Guid> ContinuityPreferredExerciseIds { get; }
        public IReadOnlySet<Guid> OmissionDeprioritizedAccessoryIds { get; }
        public IReadOnlySet<Guid> RirIncrementExerciseIds { get; }
        public bool PreferCompactTimeBudget { get; }
        public IReadOnlyList<RoutinePlannerHistoricalInfluence> Influences => _influences;

        public RoutinePlannerPersonalizationPlan(
            RoutinePlannerPersonalizationPolicy policy,
            IReadOnlySet<Guid> continuityPreferredExerciseIds,
            IReadOnlySet<Guid> omissionDeprioritizedAccessoryIds,
            IReadOnlySet<Guid> rirIncrementExerciseIds,
            bool preferCompactTimeBudget,
            IEnumerable<RoutinePlannerHistoricalInfluence> initialInfluences)
        {
            Policy = policy;
            PolicyVersion = policy.PolicyVersion;
            ContinuityPreferredExerciseIds = continuityPreferredExerciseIds;
            OmissionDeprioritizedAccessoryIds = omissionDeprioritizedAccessoryIds;
            RirIncrementExerciseIds = rirIncrementExerciseIds;
            PreferCompactTimeBudget = preferCompactTimeBudget;
            _influences.AddRange(initialInfluences);
        }

        public void RecordInfluence(RoutinePlannerHistoricalInfluence influence)
        {
            ArgumentNullException.ThrowIfNull(influence);

            if (_influences.Any(existing =>
                existing.Type == influence.Type &&
                existing.Disposition == influence.Disposition &&
                existing.ExerciseId == influence.ExerciseId &&
                string.Equals(existing.ReasonCode, influence.ReasonCode, StringComparison.Ordinal)))
            {
                return;
            }

            _influences.Add(influence);
        }
    }
}
