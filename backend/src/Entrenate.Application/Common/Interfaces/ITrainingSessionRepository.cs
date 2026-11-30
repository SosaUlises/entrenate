using Entrenate.Domain.Entidades;
using Entrenate.Application.Coach.Longitudinal;
using Entrenate.Application.Coach.Progress.Analysis;
using Entrenate.Application.Coach.AdaptiveTraining.DTOs;
using Entrenate.Application.Progress.DTOs;
using Entrenate.Application.TrainingSessions.DTOs;

namespace Entrenate.Application.Common.Interfaces
{
    public interface ITrainingSessionRepository
    {
        Task<bool> HasActiveSessionAsync(
            string userId,
            CancellationToken cancellationToken = default);

        Task<SesionEntrenamiento?> GetActiveByUserIdAsync(
            string userId,
            CancellationToken cancellationToken = default);

        Task<SesionEntrenamiento?> GetByIdAndUserIdAsync(
            Guid sessionId,
            string userId,
            CancellationToken cancellationToken = default);

        Task<IReadOnlyCollection<TrainingSessionHistorySummaryDto>>
            GetHistoryByUserIdAsync(
                string userId,
                CancellationToken cancellationToken = default);

        Task<IReadOnlyCollection<DateTime>>
            GetCompletedSessionStartTimesByUserIdAsync(
                string userId,
                DateTime fromUtc,
                DateTime toUtcExclusive,
                CancellationToken cancellationToken = default);

        Task<SesionEntrenamiento?> GetByIdAndUserIdAsNoTrackingAsync(
            Guid sessionId,
            string userId,
            CancellationToken cancellationToken = default);

        Task<IReadOnlyCollection<ExerciseProgressEntryDto>>
            GetCompletedExerciseProgressByUserIdAsync(
                Guid exerciseId,
                string userId,
                CancellationToken cancellationToken = default);

        Task<IReadOnlyCollection<ExerciseProgressEntryDto>>
            GetCompletedExerciseProgressTrendByUserIdAsync(
                Guid exerciseId,
                string userId,
                DateTime? fromUtc,
                DateTime? toUtcExclusive,
                CancellationToken cancellationToken = default);

        Task<bool> HasCompletedExerciseProgressByUserIdAsync(
            Guid exerciseId,
            string userId,
            CancellationToken cancellationToken = default);

        Task<IReadOnlyCollection<ExerciseProgressHubSourceDto>>
            GetCompletedExerciseProgressHubByUserIdAsync(
                string userId,
                CancellationToken cancellationToken = default);

        Task<IReadOnlyCollection<ProgressExposure>>
            GetRecentCompletedExerciseExposuresByUserIdAsync(
                Guid exerciseId,
                string userId,
                CancellationToken cancellationToken = default);

        Task<IReadOnlyCollection<LongitudinalHistoricalExposure>>
            GetLongitudinalExerciseExposuresByUserIdAsync(
                Guid exerciseId,
                string userId,
                DateTime fromUtc,
                DateTime toUtcInclusive,
                int maxDistinctSessions,
                CancellationToken cancellationToken = default);

        Task<TrainingPatternHistoryQueryResult>
            GetCompletedSessionsForPatternAnalysisAsync(
                string userId,
                DateTime fromUtc,
                DateTime toUtcInclusive,
                int maxDistinctSessions,
                CancellationToken cancellationToken = default);

        Task AddAsync(
            SesionEntrenamiento session,
            CancellationToken cancellationToken = default);

        Task<AdaptiveSessionPersistenceResult> ConfirmAdaptiveSessionAsync(
            SesionEntrenamiento session,
            SesionAdaptacion adaptation,
            CancellationToken cancellationToken = default);

        Task SaveChangesAsync(
            CancellationToken cancellationToken = default);
    }
}
