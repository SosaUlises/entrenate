using MediatR;

namespace Entrenate.Application.Coach.Longitudinal.Queries.AnalyzeExerciseLongitudinalPerformance
{
    public sealed record AnalyzeExerciseLongitudinalPerformanceQuery(
        Guid ExerciseId,
        DateTime? EvaluationDateUtc = null,
        LongitudinalAnalysisPolicy? Policy = null)
        : IRequest<LongitudinalPerformanceAnalysis>;
}
