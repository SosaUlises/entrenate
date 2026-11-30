using Entrenate.Application.Coach.Progress.Analysis;
using Entrenate.Application.Coach.Progress.Recommendations;
using Entrenate.Domain.Enums;

namespace Entrenate.Application.Coach.Longitudinal
{
    public enum TrainingPatternType
    {
        RecurringMissedRepetitions = 1,
        RecurringExcessiveEffort = 2,
        RecurringExerciseOmission = 3,
        RecurringTimeConstraints = 4,
        RecurringReportedFatigue = 5,
        RecurringTrainingAdaptations = 6
    }

    public enum TrainingPatternScope
    {
        Exercise = 1,
        Session = 2,
        MuscleGroup = 3,
        OverallHistory = 4
    }

    public enum TrainingPatternReasonCode
    {
        RecurrenceThresholdMet = 1,
        SustainedRecurrenceAcrossSessions = 2,
        PersistedSetSnapshotEvidence = 3,
        LegacyFallbackEvidencePresent = 4,
        OmissionReasonUnknown = 5,
        TimeConstraintExplicitlyAudited = 6,
        ReportedFatigueExplicitlyAudited = 7,
        CombinedAdaptationWithoutComponentBreakdown = 8,
        MultipleEventsInSameSessionDeduplicated = 9,
        MultipleExerciseAppearancesInSameSessionCollapsed = 10,
        HistoryTruncatedBySessionLimit = 11,
        MuscleClassificationFromCurrentCatalog = 12,
        ObservablePlannedSetsReflectAdaptedSession = 13,
        ScheduledAttendanceDenominatorUnavailable = 14,
        InsufficientEvaluableOpportunities = 15,
        InsufficientRirCoverageForEffortAssessment = 16,
        NoCompletedSessionsInWindow = 17
    }

    public sealed record HistoricalPreSessionChangeRecord(
        TipoCambioAdaptacionSesion ChangeType,
        Guid? OriginalExerciseId,
        Guid? AdaptedExerciseId,
        int? OriginalSets,
        int? AdaptedSets,
        MotivoSustitucionAdaptacion? Reason);

    public sealed record HistoricalSessionAdaptationRecord(
        Guid AdaptationId,
        int? AvailableMinutes,
        PreferenciaEsfuerzoSesion EffortPreference,
        DateTime ConfirmedAtUtc,
        IReadOnlyCollection<HistoricalPreSessionChangeRecord> Changes);

    public sealed record HistoricalLiveCoachAdaptationRecord(
        Guid AdaptationId,
        TipoAdaptacionLiveCoach Type,
        DateTime AppliedAtUtc,
        Guid? ExerciseSessionId,
        int? EffectiveFromSetNumber,
        int? PreviousMinReps,
        int? PreviousMaxReps,
        int? NewMinReps,
        int? NewMaxReps,
        int? PreviousMinRir,
        int? PreviousMaxRir,
        int? NewMinRir,
        int? NewMaxRir);

    public sealed record HistoricalSessionExerciseRecord(
        Guid ExerciseSessionId,
        Guid ExerciseId,
        string ExerciseName,
        string PrimaryMuscleGroup,
        IReadOnlyCollection<string> SecondaryMuscleGroups,
        int Order,
        bool IsOmitted,
        ProgressPrescriptionSnapshot Prescription,
        IReadOnlyCollection<ProgressCompletedSet> CompletedSets);

    public sealed record HistoricalSessionPatternSnapshot(
        Guid SessionId,
        DateTime StartedAtUtc,
        DateTime? EndedAtUtc,
        EstadoSesionEntrenamiento SessionState,
        HistoricalSessionAdaptationRecord? PreSessionAdaptation,
        IReadOnlyCollection<HistoricalLiveCoachAdaptationRecord> LiveCoachAdaptations,
        IReadOnlyCollection<HistoricalSessionExerciseRecord> Exercises);

    public sealed record TrainingPatternHistoryQueryResult(
        IReadOnlyCollection<HistoricalSessionPatternSnapshot> Sessions,
        bool HasMoreSessionsInWindow);

    public sealed record TrainingPattern(
        TrainingPatternType Type,
        TrainingPatternScope Scope,
        Guid? ExerciseId,
        string? ExerciseName,
        string? MuscleGroup,
        int OccurrenceCount,
        int EvaluableOpportunities,
        decimal OccurrenceRatio,
        int DistinctSessionsInvolved,
        DateTime FirstOccurrenceUtc,
        DateTime LastOccurrenceUtc,
        EvidenceLevel EvidenceLevel,
        IReadOnlyCollection<TrainingPatternReasonCode> ReasonCodes,
        IReadOnlyCollection<string> Limitations);

    public sealed record MuscleGroupWorkloadSummary(
        string PrimaryMuscleGroup,
        int CompletedPlannedSets,
        int ExtraSetsCompleted,
        int TotalCompletedSets,
        int DistinctSessions,
        IReadOnlyCollection<string> ContextualSecondaryMusclesObserved);

    public sealed record TrainingWorkloadSummary(
        int CompletedSessionsInWindow,
        int ObservablePlannedSets,
        int CompletedPlannedSets,
        decimal? PlannedSetComplianceRatio,
        int ExtraSetsCompleted,
        int TotalCompletedSets,
        int UncompletedPlannedSets,
        int OmittedExerciseCount,
        int PartiallyCompletedExerciseCount,
        int CompletedPlannedSetsBeforeOmission,
        bool IncludesPreSessionAdaptedTargets,
        double? MedianObservedSessionDurationMinutes,
        IReadOnlyCollection<MuscleGroupWorkloadSummary> VolumeByPrimaryMuscle);

    public sealed record AdaptationHistorySummary(
        int TotalAdaptationEvents,
        int DistinctSessionsWithAdaptations,
        int TimeConstraintSessions,
        int ReportedFatigueSessions,
        int PerformanceAdaptationSessions,
        int CombinedAdaptationSessions,
        int PrescriptionRepReductionSessions,
        int PrescriptionRirAdjustmentSessions,
        int PreSessionLightModeSessions,
        int PreSessionSubstitutionOrExclusionSessions);

    public sealed record ExercisePatternEvidence(
        Guid ExerciseId,
        string ExerciseName,
        string PrimaryMuscleGroup,
        int SessionsPresent,
        int ExplicitOmissions,
        int RepEvaluableSessions,
        int MissedRepetitionSessions,
        int RirEvaluableSessions,
        int ExcessiveEffortSessions,
        LongitudinalPerformanceAnalysis? LongitudinalTrend);

    public sealed record TrainingPatternAnalysis(
        string PolicyVersion,
        DateTime EvaluatedAtUtc,
        DateTime WindowStartUtc,
        DateTime WindowEndUtc,
        int SessionsConsidered,
        bool IsHistoryTruncated,
        IReadOnlyCollection<TrainingPattern> DetectedPatterns,
        IReadOnlyCollection<ExercisePatternEvidence> ExerciseEvidence,
        TrainingWorkloadSummary WorkloadSummary,
        AdaptationHistorySummary AdaptationSummary,
        IReadOnlyCollection<TrainingPatternReasonCode> ReasonCodes,
        IReadOnlyCollection<string> Limitations);
}
