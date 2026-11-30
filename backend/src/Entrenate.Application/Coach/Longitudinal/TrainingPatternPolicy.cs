namespace Entrenate.Application.Coach.Longitudinal
{
    public sealed record TrainingPatternPolicy(
        string PolicyVersion = "lti-1.2.0",
        int WindowDays = 56,
        int MaxDistinctSessions = 24,
        int MinEvaluableOpportunities = 3,
        int MinDistinctSessionOccurrences = 2,
        decimal MinRecurrenceRatio = 0.50m,
        decimal ExposureAffectedSetRatio = 0.50m,
        decimal MinPlannedSetCoverageForRepPattern = 0.50m,
        decimal MinRirCoverageForEffortPattern = 0.50m,
        int HighEvidenceMinOpportunities = 4,
        int HighEvidenceMinOccurrences = 3,
        int HighEvidenceMinSpanDays = 14,
        LongitudinalAnalysisPolicy? LongitudinalPolicy = null)
    {
        public static TrainingPatternPolicy Default { get; } = new();

        public LongitudinalAnalysisPolicy EffectiveLongitudinalPolicy =>
            LongitudinalPolicy ?? LongitudinalAnalysisPolicy.Default;

        public void Validate()
        {
            if (string.IsNullOrWhiteSpace(PolicyVersion))
                throw new ArgumentException("PolicyVersion is required.", nameof(PolicyVersion));
            if (WindowDays < 1)
                throw new ArgumentOutOfRangeException(nameof(WindowDays));
            if (MaxDistinctSessions < 1)
                throw new ArgumentOutOfRangeException(nameof(MaxDistinctSessions));
            if (MinEvaluableOpportunities < 1)
                throw new ArgumentOutOfRangeException(nameof(MinEvaluableOpportunities));
            if (MinDistinctSessionOccurrences < 1)
                throw new ArgumentOutOfRangeException(nameof(MinDistinctSessionOccurrences));
            if (MinRecurrenceRatio is <= 0m or > 1m)
                throw new ArgumentOutOfRangeException(nameof(MinRecurrenceRatio));
            if (ExposureAffectedSetRatio is <= 0m or > 1m)
                throw new ArgumentOutOfRangeException(nameof(ExposureAffectedSetRatio));
            if (MinRirCoverageForEffortPattern is <= 0m or > 1m)
                throw new ArgumentOutOfRangeException(nameof(MinRirCoverageForEffortPattern));
            if (HighEvidenceMinOpportunities < MinEvaluableOpportunities)
                throw new ArgumentOutOfRangeException(nameof(HighEvidenceMinOpportunities));
            if (HighEvidenceMinOccurrences < MinDistinctSessionOccurrences)
                throw new ArgumentOutOfRangeException(nameof(HighEvidenceMinOccurrences));
            if (HighEvidenceMinSpanDays < 1)
                throw new ArgumentOutOfRangeException(nameof(HighEvidenceMinSpanDays));

            EffectiveLongitudinalPolicy.Validate();
        }
    }
}
