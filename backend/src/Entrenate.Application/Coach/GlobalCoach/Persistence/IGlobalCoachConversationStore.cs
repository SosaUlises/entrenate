using Entrenate.Application.Coach.GlobalCoach.Voice;

namespace Entrenate.Application.Coach.GlobalCoach.Persistence
{
    public interface IGlobalCoachConversationStore
    {
        Task<GlobalCoachConversationSummaryDto> CreateConversationAsync(
            string userId,
            DateTime nowUtc,
            CancellationToken cancellationToken = default);

        Task<GlobalCoachConversationSummaryDto?> GetConversationAsync(
            Guid conversationId,
            string userId,
            CancellationToken cancellationToken = default);

        Task<IReadOnlyList<GlobalCoachConversationSummaryDto>> ListConversationsAsync(
            string userId,
            int maxCount,
            CancellationToken cancellationToken = default);

        Task<GlobalCoachConversationPageDto> ListConversationsPageAsync(
            string userId,
            int pageSize,
            DateTime? cursorLastActivityUtc,
            Guid? cursorConversationId,
            CancellationToken cancellationToken = default);

        Task<GlobalCoachTurnPageDto?> GetTurnsPageAsync(
            Guid conversationId,
            string userId,
            int pageSize,
            int? beforeSequence,
            CancellationToken cancellationToken = default);

        Task<GlobalCoachContextWindowDto?> GetRecentContextWindowAsync(
            Guid conversationId,
            string userId,
            int maxTurns,
            CancellationToken cancellationToken = default);

        Task<BeginGlobalCoachTurnResult> BeginTurnAsync(
            Guid conversationId,
            string userId,
            string clientTurnId,
            string normalizedUserMessage,
            DateTime nowUtc,
            TimeSpan processingLease,
            CancellationToken cancellationToken = default);

        Task<CompleteGlobalCoachTurnResult> CompleteTurnAsync(
            Guid conversationId,
            string userId,
            Guid turnId,
            Guid attemptId,
            string coachResponse,
            string? structuredStateJson,
            int structuredStateVersion,
            bool updateStructuredState,
            DateTime nowUtc,
            string? structuredPayloadJson = null,
            GlobalCoachPendingProposalCommit? pendingProposal = null,
            CancellationToken cancellationToken = default);

        Task<FailGlobalCoachTurnResult> FailTurnAsync(
            Guid conversationId,
            string userId,
            Guid turnId,
            Guid attemptId,
            string safeErrorCode,
            string safeErrorMessage,
            DateTime nowUtc,
            CancellationToken cancellationToken = default);

        Task<bool> DeleteConversationAsync(
            Guid conversationId,
            string userId,
            CancellationToken cancellationToken = default);

        Task<PurgeExpiredConversationsResult> PurgeExpiredConversationsAsync(
            DateTime cutoffUtc,
            int batchSize = 100,
            CancellationToken cancellationToken = default);

        Task<GlobalCoachSpeakableTurnDto?> GetTurnForSpeechAsync(
            Guid conversationId,
            Guid turnId,
            string userId,
            CancellationToken cancellationToken = default);
    }
}
