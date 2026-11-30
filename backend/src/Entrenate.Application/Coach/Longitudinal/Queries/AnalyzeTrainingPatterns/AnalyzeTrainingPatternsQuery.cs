using MediatR;

namespace Entrenate.Application.Coach.Longitudinal.Queries.AnalyzeTrainingPatterns
{
    public sealed record AnalyzeTrainingPatternsQuery(
        DateTime? EvaluationDateUtc = null,
        TrainingPatternPolicy? Policy = null)
        : IRequest<TrainingPatternAnalysis>;
}
