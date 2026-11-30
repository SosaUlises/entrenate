using Entrenate.Application.Coach.Evidence;
using Entrenate.Application.Coach.Progress.Analysis;
using Entrenate.Application.Coach.Progress.Recommendations;
using Entrenate.Domain.Enums;

namespace Entrenate.Application.Coach.Longitudinal
{
    public enum LongitudinalPerformanceClassification
    {
        InsufficientEvidence = 1,
        ImprovingRepetitions = 2,
        ImprovingLoad = 3,
        ImprovingEfficiency = 4,
        StablePerformance = 5,
        PossiblePlateau = 6,
        DecliningPerformance = 7
    }

    public enum LongitudinalExclusionReason
    {
        OutsideWindow = 1,
        NotCompletedSession = 2,
        OmittedExercise = 3,
        MultipleExposuresInSameSession = 4,
        NoValidPlannedSets = 5,
        IncompleteExposure = 6,
        MixedLoad = 7,
        HeterogeneousPrescription = 8,
        MixedSnapshotProvenance = 9,
        IncompatiblePrescription = 10,
        IncompatibleLoadContext = 11
    }

    public enum LongitudinalReasonCode
    {
        InsufficientComparableSessions = 1,
        NoCompletedExposuresInWindow = 2,
        ExposuresOutsideWindowExcluded = 3,
        OmittedExposureExcluded = 4,
        IncompleteExposureExcluded = 5,
        MixedLoadExcluded = 6,
        HeterogeneousPrescriptionExcluded = 7,
        MixedSnapshotProvenanceExcluded = 8,
        MultipleSameSessionExposuresExcluded = 9,
        PrescriptionChangedAcrossSessions = 10,
        LoadContextChanged = 11,
        ZeroExternalLoad = 12,
        RepetitionsImprovedConsistently = 13,
        LoadImprovedWithSupportedPerformance = 14,
        EfficiencyImprovedWithEquivalentWork = 15,
        PerformanceStableWithinTolerance = 16,
        SustainedStagnationBelowUpperRange = 17,
        PerformanceDeclinedConsistently = 18,
        LoadIncreaseAccompaniedByRepDrop = 19,
        LoadIncreaseAccompaniedByExcessiveEffort = 20,
        RepIncreaseOffsetByHigherEffort = 21,
        RepDropOffsetByLowerEffort = 22,
        InsufficientRirCoverage = 23,
        UnknownRirLimitsEffortConclusions = 24,
        TopRangeMasteredWithoutLoadProgression = 25,
        ContradictorySignalsDetected = 26,
        IsolatedOutlierNotTrend = 27
    }

    public sealed record LongitudinalHistoricalExposure(
        Guid ExerciseSessionId,
        Guid SessionId,
        Guid ExerciseId,
        DateTime StartedAtUtc,
        EstadoSesionEntrenamiento SessionState,
        bool IsOmitted,
        ProgressPrescriptionSnapshot Prescription,
        IReadOnlyCollection<ProgressCompletedSet> CompletedSets);

    public sealed record LongitudinalExposureMetrics(
        Guid ExerciseSessionId,
        Guid SessionId,
        Guid ExerciseId,
        DateTime StartedAtUtc,
        int PlannedSets,
        int CompletedPlannedSets,
        int ExtraSetCount,
        int TotalEvaluableRepetitions,
        decimal AverageRepetitionsPerSet,
        LoadClassification? LoadClassification,
        decimal? ReferenceLoad,
        decimal? RirCoverage,
        decimal? RepresentativeRir,
        IReadOnlyList<int?> PlannedSetRirsByPosition,
        int RepTargetMetCount,
        int BelowTargetRepCount,
        int TopRangeRepCount,
        int ExcessiveEffortCount,
        bool IsComplete,
        bool IsOmitted,
        bool HasUniformPrescription,
        bool HasMixedTargetProvenance,
        HistoricalTargetProvenance? DominantTargetProvenance,
        HistoricalSetTarget? EffectiveUniformTarget,
        bool HasRepetitionOverload,
        bool HasRirOverload,
        bool IsTopMastery)
    {
        public bool HasReliableComparablePrescription =>
            HasUniformPrescription &&
            !HasMixedTargetProvenance &&
            EffectiveUniformTarget is { HasCompleteTarget: true };

        public bool HasCompatiblePrescriptionWith(LongitudinalExposureMetrics other)
        {
            ArgumentNullException.ThrowIfNull(other);

            return HasReliableComparablePrescription &&
                other.HasReliableComparablePrescription &&
                PlannedSets == other.PlannedSets &&
                EffectiveUniformTarget!.HasSameTargetValues(other.EffectiveUniformTarget!);
        }
    }

    public sealed record ExcludedLongitudinalExposure(
        Guid ExerciseSessionId,
        Guid SessionId,
        DateTime StartedAtUtc,
        LongitudinalExclusionReason Reason);

    public sealed record LongitudinalPeriodSummary(
        int SessionCount,
        DateTime StartDateUtc,
        DateTime EndDateUtc,
        decimal? MedianReferenceLoad,
        decimal MedianTotalRepetitions,
        decimal MedianAverageRepetitions,
        decimal? MedianRepresentativeRir,
        decimal AverageRirCoverage);

    public sealed record LongitudinalObservedChanges(
        decimal? LoadDelta,
        decimal? TotalRepetitionsDelta,
        decimal? TotalRepetitionsChangeRatio,
        decimal? RepresentativeRirDelta,
        int TimeSpanDays);

    public sealed record LongitudinalPerformanceAnalysis(
        Guid ExerciseId,
        string PolicyVersion,
        DateTime EvaluatedAtUtc,
        DateTime WindowStartUtc,
        DateTime WindowEndUtc,
        int SessionsConsidered,
        int ComparableSessionCount,
        IReadOnlyCollection<LongitudinalExposureMetrics> ComparableExposures,
        IReadOnlyCollection<ExcludedLongitudinalExposure> ExcludedExposures,
        LongitudinalPerformanceClassification PrimaryClassification,
        IReadOnlyCollection<LongitudinalPerformanceClassification> ComplementarySignals,
        EvidenceLevel EvidenceLevel,
        IReadOnlyCollection<LongitudinalReasonCode> ReasonCodes,
        LongitudinalPeriodSummary? BaselineMetrics,
        LongitudinalPeriodSummary? RecentMetrics,
        LongitudinalObservedChanges? ObservedChanges,
        decimal? OverallRirCoverage,
        IReadOnlyCollection<string> InterpretationLimitations);
}
