namespace Entrenate.Application.Coach.GlobalCoach.Persistence
{
    /// <summary>
    /// Internal Application service for authenticated Global Coach conversation persistence.
    /// Always derives ownership from ICurrentUserService and enforces validation/limits.
    /// </summary>
    public interface IGlobalCoachConversationService
    {
        Task<GlobalCoachConversationSummaryDto> CreateConversationAsync(
            CancellationToken cancellationToken = default);

        Task<GlobalCoachConversationSummaryDto?> GetConversationAsync(
            Guid conversationId,
            CancellationToken cancellationToken = default);

        Task<IReadOnlyList<GlobalCoachConversationSummaryDto>> ListConversationsAsync(
            int? maxCount = null,
            CancellationToken cancellationToken = default);

        Task<GlobalCoachConversationPageDto> ListConversationsPageAsync(
            int? limit = null,
            string? cursor = null,
            CancellationToken cancellationToken = default);

        Task<GlobalCoachTurnPageDto?> GetTurnsPageAsync(
            Guid conversationId,
            int? pageSize = null,
            int? beforeSequence = null,
            CancellationToken cancellationToken = default);

        Task<GlobalCoachContextWindowDto?> GetRecentContextWindowAsync(
            Guid conversationId,
            CancellationToken cancellationToken = default);

        Task<BeginGlobalCoachTurnResult> BeginTurnAsync(
            Guid conversationId,
            string clientTurnId,
            string userMessage,
            CancellationToken cancellationToken = default);

        Task<CompleteGlobalCoachTurnResult> CompleteTurnAsync(
            Guid conversationId,
            Guid turnId,
            Guid attemptId,
            string coachResponse,
            GlobalCoachStructuredState? updatedStructuredState = null,
            bool updateStructuredState = false,
            string? structuredPayloadJson = null,
            GlobalCoachPendingProposalCommit? pendingProposal = null,
            CancellationToken cancellationToken = default);

        Task<FailGlobalCoachTurnResult> FailTurnAsync(
            Guid conversationId,
            Guid turnId,
            Guid attemptId,
            string safeErrorCode,
            string safeErrorMessage,
            CancellationToken cancellationToken = default);

        Task<bool> DeleteConversationAsync(
            Guid conversationId,
            CancellationToken cancellationToken = default);

        Task<PurgeExpiredConversationsResult> PurgeExpiredConversationsAsync(
            DateTime? asOfUtc = null,
            CancellationToken cancellationToken = default);
    }
}
