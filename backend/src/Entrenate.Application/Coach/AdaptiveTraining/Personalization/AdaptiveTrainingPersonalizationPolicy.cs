using Entrenate.Application.Coach.Progress.Recommendations;

namespace Entrenate.Application.Coach.AdaptiveTraining.Personalization
{
    public sealed record AdaptiveTrainingPersonalizationPolicy(
        string PolicyVersion,
        EvidenceLevel MinEvidenceForContinuity,
        EvidenceLevel MinEvidenceForOptionalTrimPriority,
        bool CapTrendEvidenceBelowHighWhenTruncated)
    {
        public static AdaptiveTrainingPersonalizationPolicy Default { get; } = new(
            PolicyVersion: "lti-1.4.0",
            MinEvidenceForContinuity: EvidenceLevel.Medium,
            MinEvidenceForOptionalTrimPriority: EvidenceLevel.High,
            CapTrendEvidenceBelowHighWhenTruncated: true);
    }

    public enum AdaptiveHistoricalInfluenceType
    {
        PreferExerciseContinuity = 1,
        PrioritizeOptionalAccessoryTrim = 2,
        PreferHistoricallySuccessfulSubstitute = 3,
        ObserveRecurringExcessiveEffort = 4,
        ObserveReportedFatigue = 5,
        ObserveRecurringTimeConstraints = 6,
        ObserveLongitudinalSignal = 7,
        HistoricalEvidenceInsufficient = 8
    }

    public enum AdaptiveInfluenceDisposition
    {
        ObservedOnly = 1,
        Applied = 2,
        Discarded = 3
    }

    public sealed record AdaptiveHistoricalInfluence(
        AdaptiveHistoricalInfluenceType InfluenceType,
        AdaptiveInfluenceDisposition Disposition,
        Guid? ExerciseId,
        string? ExerciseCode,
        string? ExerciseName,
        Guid? RelatedExerciseId,
        string? RelatedExerciseCode,
        EvidenceLevel EvidenceLevel,
        string ReasonCode,
        string? DiscardReason,
        string? PrimaryAdaptationReason,
        string Summary);

    internal sealed class AdaptivePersonalizationPlan
    {
        public string PolicyVersion { get; }
        public IReadOnlySet<Guid> ContinuityPreferredExerciseIds { get; }
        public IReadOnlyDictionary<Guid, EvidenceLevel> ContinuityEvidenceByExerciseId { get; }
        public IReadOnlySet<Guid> OmissionDeprioritizedAccessoryIds { get; }
        public IReadOnlySet<Guid> ConflictingExerciseIds { get; }
        public List<AdaptiveHistoricalInfluence> Influences { get; }

        public bool HasActiveSubstitutionSignals =>
            ContinuityPreferredExerciseIds.Count > 0;

        public bool HasActiveTimeSignals =>
            ContinuityPreferredExerciseIds.Count > 0 ||
            OmissionDeprioritizedAccessoryIds.Count > 0;

        public AdaptivePersonalizationPlan(
            string policyVersion,
            IReadOnlySet<Guid> continuityPreferredExerciseIds,
            IReadOnlyDictionary<Guid, EvidenceLevel> continuityEvidenceByExerciseId,
            IReadOnlySet<Guid> omissionDeprioritizedAccessoryIds,
            IReadOnlySet<Guid> conflictingExerciseIds,
            IEnumerable<AdaptiveHistoricalInfluence> initialInfluences)
        {
            PolicyVersion = policyVersion;
            ContinuityPreferredExerciseIds = continuityPreferredExerciseIds;
            ContinuityEvidenceByExerciseId = continuityEvidenceByExerciseId;
            OmissionDeprioritizedAccessoryIds = omissionDeprioritizedAccessoryIds;
            ConflictingExerciseIds = conflictingExerciseIds;
            Influences = new List<AdaptiveHistoricalInfluence>(initialInfluences);
        }

        public void RecordInfluence(AdaptiveHistoricalInfluence influence)
        {
            if (Influences.Any(existing =>
                existing.InfluenceType == influence.InfluenceType &&
                existing.Disposition == influence.Disposition &&
                existing.ExerciseId == influence.ExerciseId &&
                existing.RelatedExerciseId == influence.RelatedExerciseId &&
                string.Equals(existing.ReasonCode, influence.ReasonCode, StringComparison.Ordinal)))
            {
                return;
            }

            Influences.Add(influence);
        }
    }
}
