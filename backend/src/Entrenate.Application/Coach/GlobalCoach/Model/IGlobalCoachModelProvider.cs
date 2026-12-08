using Entrenate.Application.Coach.GlobalCoach.Orchestration;

namespace Entrenate.Application.Coach.GlobalCoach.Model
{
    public sealed record GlobalCoachModelTurn(string Role, string Content);

    public sealed record GlobalCoachClassificationRequest(
        string UserMessage,
        string ModelContextJson,
        IReadOnlyList<GlobalCoachModelTurn> RecentTurns,
        string? PendingClarificationCode);

    public sealed record GlobalCoachClassificationResult(
        GlobalCoachIntent Intent,
        string? ExerciseMention,
        string? RoutineDayMention,
        string? SessionReference,
        bool HasMultipleIntents,
        string? ClarificationReason,
        bool UsedFallback);

    public sealed record GlobalCoachReplyRequest(
        string SystemInstructions,
        string GroundedFactsJson,
        IReadOnlyList<GlobalCoachModelTurn> RecentTurns,
        string UserMessage);

    public sealed record GlobalCoachReplyResult(string Answer);

    /// <summary>
    /// Dedicated provider abstraction for Global Coach separating structured intent
    /// classification from natural-language reply generation. Preserves
    /// ICoachConversationProvider and all specialized module consumers untouched.
    /// </summary>
    public interface IGlobalCoachModelProvider
    {
        Task<GlobalCoachClassificationResult> ClassifyAsync(
            GlobalCoachClassificationRequest request,
            CancellationToken cancellationToken = default);

        Task<GlobalCoachReplyResult> GenerateReplyAsync(
            GlobalCoachReplyRequest request,
            CancellationToken cancellationToken = default);
    }
}
