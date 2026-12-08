namespace Entrenate.Application.Coach.GlobalCoach.Context
{
    /// <summary>
    /// Narrow, read-only SQL projection store for Global Coach bounded queries.
    /// Keeps existing domain repositories focused and unchanged (ISP).
    /// </summary>
    public interface IGlobalCoachContextReadStore
    {
        Task<GlobalCoachProfileContext?> GetProfileSummaryByUserIdAsync(
            string userId,
            CancellationToken cancellationToken = default);

        Task<IReadOnlyList<Guid>> GetConfiguredEquipmentIdsByUserIdAsync(
            string userId,
            CancellationToken cancellationToken = default);

        Task<GlobalCoachActiveRoutineContext?> GetActiveRoutineSummaryByUserIdAsync(
            string userId,
            int maxDays,
            CancellationToken cancellationToken = default);

        Task<GlobalCoachActiveSessionContext?> GetActiveSessionSummaryByUserIdAsync(
            string userId,
            CancellationToken cancellationToken = default);

        Task<IReadOnlyList<GlobalCoachCompletedSessionContext>>
            GetRecentCompletedSessionSummariesByUserIdAsync(
                string userId,
                int maxCount,
                CancellationToken cancellationToken = default);

        Task<GlobalCoachCompletedSessionContext?>
            GetCompletedSessionSummaryByIdAndUserIdAsync(
                Guid sessionId,
                string userId,
                CancellationToken cancellationToken = default);
    }
}
