namespace Entrenate.Application.Coach.GlobalCoach.Context
{
    public interface IGlobalCoachContextBuilder
    {
        /// <summary>
        /// Builds a fresh, authorized, bounded base snapshot for the authenticated user.
        /// Never uses a client-supplied user ID.
        /// </summary>
        Task<GlobalCoachSnapshot> BuildBaseSnapshotAsync(
            CancellationToken cancellationToken = default);

        /// <summary>
        /// Projects an internal snapshot into a model-safe context with zero UUIDs,
        /// zero PII, truncated untrusted text, and deterministic char-budget enforcement.
        /// </summary>
        GlobalCoachModelContext BuildModelContext(GlobalCoachSnapshot snapshot);

        /// <summary>On-demand authorized routine detail with bounded exercises per day.</summary>
        Task<GlobalCoachRoutineDetailContext?> GetRoutineDetailAsync(
            Guid routineId,
            CancellationToken cancellationToken = default);

        /// <summary>On-demand authorized routine day detail with bounded exercises.</summary>
        Task<GlobalCoachRoutineDayDetailContext?> GetRoutineDayDetailAsync(
            Guid routineDayId,
            CancellationToken cancellationToken = default);

        /// <summary>On-demand active equipment configured in the user's training profile.</summary>
        Task<GlobalCoachEquipmentContext> GetUserEquipmentAsync(
            CancellationToken cancellationToken = default);

        /// <summary>
        /// On-demand recent completed exposures for a single exercise (reuses
        /// Progress Coach's 3-session repository query without duplicating ProgressAnalyzer).
        /// </summary>
        Task<GlobalCoachExerciseExposuresContext?> GetRecentExerciseExposuresAsync(
            Guid exerciseId,
            CancellationToken cancellationToken = default);

        /// <summary>
        /// On-demand bounded recent completed sessions (SQL Take enforced; excludes cancelled/in-progress).
        /// </summary>
        Task<GlobalCoachRecentHistoryContext> GetRecentCompletedSessionsAsync(
            int? maxSessions = null,
            CancellationToken cancellationToken = default);

        /// <summary>
        /// On-demand ownership-verified completed session reference for Post-Session Coach.
        /// </summary>
        Task<GlobalCoachCompletedSessionContext?> GetCompletedSessionReferenceAsync(
            Guid sessionId,
            CancellationToken cancellationToken = default);
    }
}
