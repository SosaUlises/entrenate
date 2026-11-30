using Entrenate.Application.Common.Interfaces;
using MediatR;

namespace Entrenate.Application.Coach.Longitudinal.Queries.AnalyzeTrainingPatterns
{
    public sealed class AnalyzeTrainingPatternsQueryHandler
        : IRequestHandler<AnalyzeTrainingPatternsQuery, TrainingPatternAnalysis>
    {
        private readonly ICurrentUserService _currentUserService;
        private readonly ITrainingSessionRepository _sessionRepository;
        private readonly TimeProvider _timeProvider;

        public AnalyzeTrainingPatternsQueryHandler(
            ICurrentUserService currentUserService,
            ITrainingSessionRepository sessionRepository,
            TimeProvider? timeProvider = null)
        {
            _currentUserService = currentUserService;
            _sessionRepository = sessionRepository;
            _timeProvider = timeProvider ?? TimeProvider.System;
        }

        public async Task<TrainingPatternAnalysis> Handle(
            AnalyzeTrainingPatternsQuery request,
            CancellationToken cancellationToken)
        {
            var userId = _currentUserService.UserId;
            if (string.IsNullOrWhiteSpace(userId))
            {
                throw new UnauthorizedAccessException(
                    "No se pudo identificar al usuario autenticado.");
            }

            var policy = request.Policy ?? TrainingPatternPolicy.Default;
            policy.Validate();

            var evaluatedAtUtc = request.EvaluationDateUtc ?? _timeProvider.GetUtcNow().UtcDateTime;
            if (evaluatedAtUtc.Kind != DateTimeKind.Utc)
            {
                evaluatedAtUtc = DateTime.SpecifyKind(evaluatedAtUtc, DateTimeKind.Utc);
            }

            var windowStartUtc = evaluatedAtUtc.AddDays(-policy.WindowDays);

            var history = await _sessionRepository.GetCompletedSessionsForPatternAnalysisAsync(
                userId,
                windowStartUtc,
                evaluatedAtUtc,
                policy.MaxDistinctSessions,
                cancellationToken);

            return TrainingPatternDetector.Analyze(
                evaluatedAtUtc,
                history.Sessions,
                history.HasMoreSessionsInWindow,
                policy);
        }
    }
}
