using Entrenate.Application.Coach.Progress.Analysis;
using Entrenate.Domain.Enums;

namespace Entrenate.Application.Coach.GlobalCoach.Context
{
    /// <summary>
    /// Internal authorized base snapshot for a single user. Contains internal IDs
    /// for backend entity resolution and must NOT be serialized directly to an LLM.
    /// </summary>
    public sealed record GlobalCoachSnapshot(
        DateTime RetrievedAtUtc,
        GlobalCoachProfileContext? Profile,
        GlobalCoachActiveRoutineContext? ActiveRoutine,
        GlobalCoachActiveSessionContext? ActiveSession,
        GlobalCoachCompletedSessionContext? LastCompletedSession,
        GlobalCoachAvailabilityState Availability);

    public sealed record GlobalCoachAvailabilityState(
        bool HasProfile,
        bool HasActiveRoutine,
        bool HasActiveSession,
        bool HasCompletedSession);

    /// <summary>
    /// Minimal sports-relevant training profile projection. Intentionally excludes
    /// email, credentials, tokens, full name, age, sex and body weight.
    /// </summary>
    public sealed record GlobalCoachProfileContext(
        ObjetivoEntrenamiento Goal,
        NivelExperiencia ExperienceLevel,
        int TrainingDaysPerWeek,
        IReadOnlyList<DiaSemana> PreferredDays,
        int SessionDurationMinutes,
        EntornoEntrenamiento TrainingEnvironment,
        int ConfiguredEquipmentCount);

    public sealed record GlobalCoachActiveRoutineContext(
        Guid RoutineId,
        string Name,
        bool IsActive,
        int TotalDays,
        IReadOnlyList<GlobalCoachRoutineDayRef> Days,
        bool DaysTruncated,
        bool HasScheduleAmbiguity);

    public sealed record GlobalCoachRoutineDayRef(
        Guid RoutineDayId,
        int Order,
        string Name,
        DiaSemana? DayOfWeek,
        int ExerciseCount);

    public sealed record GlobalCoachActiveSessionContext(
        Guid SessionId,
        Guid? RoutineId,
        Guid? RoutineDayId,
        string? RoutineDayName,
        DateTime StartedAtUtc,
        EstadoSesionEntrenamiento Status,
        int TotalExercises,
        int CompletedSets);

    public sealed record GlobalCoachCompletedSessionContext(
        Guid SessionId,
        Guid? RoutineDayId,
        string? RoutineDayName,
        DateTime StartedAtUtc,
        DateTime? CompletedAtUtc,
        int? DurationMinutes,
        int TotalExercises,
        int CompletedSets,
        EstadoSesionEntrenamiento Status);

    // --- On-demand specialized contexts (internal) ---

    public sealed record GlobalCoachRoutineDetailContext(
        Guid RoutineId,
        string Name,
        bool IsActive,
        IReadOnlyList<GlobalCoachRoutineDayDetailContext> Days);

    public sealed record GlobalCoachRoutineDayDetailContext(
        Guid RoutineDayId,
        Guid RoutineId,
        int Order,
        string Name,
        DiaSemana? DayOfWeek,
        IReadOnlyList<GlobalCoachRoutineExerciseRef> Exercises,
        bool ExercisesTruncated);

    public sealed record GlobalCoachRoutineExerciseRef(
        Guid ExerciseId,
        int Order,
        string ExerciseName,
        int TargetSets,
        int MinReps,
        int MaxReps,
        int MinRir,
        int MaxRir,
        int RestSeconds);

    public sealed record GlobalCoachEquipmentContext(
        IReadOnlyList<GlobalCoachEquipmentItem> Items,
        int TotalConfiguredCount,
        bool Truncated);

    public sealed record GlobalCoachEquipmentItem(
        Guid EquipmentId,
        string Name,
        CategoriaEquipamiento Category);

    public sealed record GlobalCoachExerciseExposuresContext(
        Guid ExerciseId,
        string ExerciseName,
        IReadOnlyList<ProgressExposure> RecentExposures);

    public sealed record GlobalCoachRecentHistoryContext(
        IReadOnlyList<GlobalCoachCompletedSessionContext> Sessions,
        int AppliedLimit);

    // --- Model-facing safe projection (trust boundary: NO UUIDs, NO PII) ---

    /// <summary>
    /// Sanitized, bounded projection intended for LLM prompts. Contains zero
    /// internal UUIDs, zero account/PII fields, and truncated untrusted user text.
    /// </summary>
    public sealed record GlobalCoachModelContext(
        GlobalCoachModelProfile? Profile,
        GlobalCoachModelActiveRoutine? ActiveRoutine,
        GlobalCoachModelActiveSession? ActiveSession,
        GlobalCoachModelCompletedSession? LastCompletedSession,
        bool TruncatedToCharBudget);

    public sealed record GlobalCoachModelProfile(
        string Goal,
        string ExperienceLevel,
        int TrainingDaysPerWeek,
        IReadOnlyList<string> PreferredDays,
        int SessionDurationMinutes,
        string TrainingEnvironment,
        int ConfiguredEquipmentCount);

    public sealed record GlobalCoachModelActiveRoutine(
        string Name,
        int TotalDays,
        IReadOnlyList<GlobalCoachModelRoutineDay> Days,
        bool DaysTruncated,
        bool HasScheduleAmbiguity);

    public sealed record GlobalCoachModelRoutineDay(
        int Order,
        string Name,
        string? DayOfWeek,
        int ExerciseCount);

    public sealed record GlobalCoachModelActiveSession(
        string? RoutineDayName,
        DateTime StartedAtUtc,
        int TotalExercises,
        int CompletedSets);

    public sealed record GlobalCoachModelCompletedSession(
        string? RoutineDayName,
        DateTime? CompletedAtUtc,
        int? DurationMinutes,
        int TotalExercises,
        int CompletedSets);
}
