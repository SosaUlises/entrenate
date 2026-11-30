using Entrenate.Application.Common.Exceptions;
using Entrenate.Application.Common.Interfaces;
using MediatR;

namespace Entrenate.Application.Coach.Longitudinal.Queries.AnalyzeExerciseLongitudinalPerformance
{
    public sealed class AnalyzeExerciseLongitudinalPerformanceQueryHandler
        : IRequestHandler<AnalyzeExerciseLongitudinalPerformanceQuery, LongitudinalPerformanceAnalysis>
    {
        private readonly ICurrentUserService _currentUserService;
        private readonly IExerciseRepository _exerciseRepository;
        private readonly ITrainingSessionRepository _sessionRepository;
        private readonly TimeProvider _timeProvider;

        public AnalyzeExerciseLongitudinalPerformanceQueryHandler(
            ICurrentUserService currentUserService,
            IExerciseRepository exerciseRepository,
            ITrainingSessionRepository sessionRepository,
            TimeProvider? timeProvider = null)
        {
            _currentUserService = currentUserService;
            _exerciseRepository = exerciseRepository;
            _sessionRepository = sessionRepository;
            _timeProvider = timeProvider ?? TimeProvider.System;
        }

        public async Task<LongitudinalPerformanceAnalysis> Handle(
            AnalyzeExerciseLongitudinalPerformanceQuery request,
            CancellationToken cancellationToken)
        {
            var userId = _currentUserService.UserId;
            if (string.IsNullOrWhiteSpace(userId))
            {
                throw new UnauthorizedAccessException(
                    "No se pudo identificar al usuario autenticado.");
            }

            var exercise = await _exerciseRepository.GetByIdAsync(
                request.ExerciseId,
                cancellationToken);

            if (exercise is null)
            {
                throw new NotFoundException("El ejercicio no existe.");
            }

            var policy = request.Policy ?? LongitudinalAnalysisPolicy.Default;
            policy.Validate();

            var evaluatedAtUtc = request.EvaluationDateUtc ?? _timeProvider.GetUtcNow().UtcDateTime;
            if (evaluatedAtUtc.Kind != DateTimeKind.Utc)
            {
                evaluatedAtUtc = DateTime.SpecifyKind(evaluatedAtUtc, DateTimeKind.Utc);
            }

            var windowStartUtc = evaluatedAtUtc.AddDays(-policy.WindowDays);

            var exposures = await _sessionRepository.GetLongitudinalExerciseExposuresByUserIdAsync(
                exercise.Id,
                userId,
                windowStartUtc,
                evaluatedAtUtc,
                policy.MaxDistinctSessions,
                cancellationToken);

            return LongitudinalPerformanceAnalyzer.Analyze(
                exercise.Id,
                evaluatedAtUtc,
                exposures,
                policy);
        }
    }
}
