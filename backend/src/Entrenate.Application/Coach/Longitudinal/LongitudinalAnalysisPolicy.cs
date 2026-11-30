namespace Entrenate.Application.Coach.Longitudinal
{
    public sealed record LongitudinalAnalysisPolicy(
        string PolicyVersion = "lti-1.1.0",
        int WindowDays = 56,
        int MaxDistinctSessions = 8,
        int MinComparableSessionsForTrend = 3,
        int MinComparableSessionsForPlateau = 4,
        int MinPlateauSpanDays = 21,
        int MinAbsoluteRepetitionChange = 2,
        decimal MinRelativeRepetitionChangeRatio = 0.05m,
        decimal MinMeaningfulRirDelta = 1.0m,
        decimal MinEfficiencyRirCoverage = 0.75m,
        decimal MinPlateauRirCoverage = 0.50m,
        decimal OverloadRatioThreshold = 0.50m,
        decimal MaxAcceptableRepDropOnLoadIncreaseRatio = 0.15m)
    {
        public static LongitudinalAnalysisPolicy Default { get; } = new();

        public void Validate()
        {
            if (string.IsNullOrWhiteSpace(PolicyVersion))
                throw new ArgumentException("PolicyVersion is required.", nameof(PolicyVersion));
            if (WindowDays < 1)
                throw new ArgumentOutOfRangeException(nameof(WindowDays));
            if (MaxDistinctSessions < 1)
                throw new ArgumentOutOfRangeException(nameof(MaxDistinctSessions));
            if (MinComparableSessionsForTrend < 2)
                throw new ArgumentOutOfRangeException(nameof(MinComparableSessionsForTrend));
            if (MinComparableSessionsForPlateau < MinComparableSessionsForTrend)
                throw new ArgumentOutOfRangeException(nameof(MinComparableSessionsForPlateau));
            if (MinPlateauSpanDays < 1)
                throw new ArgumentOutOfRangeException(nameof(MinPlateauSpanDays));
            if (MinAbsoluteRepetitionChange < 1)
                throw new ArgumentOutOfRangeException(nameof(MinAbsoluteRepetitionChange));
            if (MinRelativeRepetitionChangeRatio is <= 0m or > 1m)
                throw new ArgumentOutOfRangeException(nameof(MinRelativeRepetitionChangeRatio));
            if (MinMeaningfulRirDelta <= 0m)
                throw new ArgumentOutOfRangeException(nameof(MinMeaningfulRirDelta));
            if (MinEfficiencyRirCoverage is <= 0m or > 1m)
                throw new ArgumentOutOfRangeException(nameof(MinEfficiencyRirCoverage));
            if (MinPlateauRirCoverage is <= 0m or > 1m)
                throw new ArgumentOutOfRangeException(nameof(MinPlateauRirCoverage));
        }

        public decimal GetRepetitionChangeThreshold(decimal baselineTotalRepetitions)
        {
            var relative = baselineTotalRepetitions * MinRelativeRepetitionChangeRatio;
            return Math.Max(MinAbsoluteRepetitionChange, relative);
        }
    }
}
