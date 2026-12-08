using Entrenate.Domain.Enums;

namespace Entrenate.Application.Coach.GlobalCoach.Proposals
{
    public interface IGlobalCoachProposalStore
    {
        Task<GlobalCoachProposalRecord> CreatePendingProposalAsync(
            string userId,
            Guid conversationId,
            Guid turnId,
            TipoPropuestaConversacionCoach type,
            string externalProposalId,
            string proposalHash,
            int schemaVersion,
            string requestSnapshotJson,
            string reviewablePayloadJson,
            bool isFeasible,
            DateTime nowUtc,
            DateTime expiresAtUtc,
            CancellationToken cancellationToken = default);

        Task<GlobalCoachProposalRecord?> GetByIdAsync(
            string userId,
            Guid conversationId,
            Guid proposalId,
            CancellationToken cancellationToken = default);

        Task<GlobalCoachProposalRecord?> GetLatestForConversationAsync(
            string userId,
            Guid conversationId,
            CancellationToken cancellationToken = default);

        Task<ReserveProposalConfirmationResult> BeginConfirmationAsync(
            string userId,
            Guid conversationId,
            Guid proposalId,
            DateTime nowUtc,
            DateTime leaseExpiryUtc,
            bool allowTakeoverFromReconciliation = false,
            CancellationToken cancellationToken = default);

        Task<GlobalCoachProposalRecord?> MarkExecutedAsync(
            string userId,
            Guid conversationId,
            Guid proposalId,
            Guid? expectedAttemptId,
            Guid createdResourceId,
            string executionResultJson,
            DateTime nowUtc,
            CancellationToken cancellationToken = default);

        Task<GlobalCoachProposalRecord?> MarkStaleAsync(
            string userId,
            Guid conversationId,
            Guid proposalId,
            Guid expectedAttemptId,
            string? safeErrorMessage,
            DateTime nowUtc,
            CancellationToken cancellationToken = default);

        Task<GlobalCoachProposalRecord?> MarkExpiredAsync(
            string userId,
            Guid conversationId,
            Guid proposalId,
            Guid? expectedAttemptId,
            DateTime nowUtc,
            CancellationToken cancellationToken = default);

        Task<GlobalCoachProposalRecord?> MarkUncertainAsync(
            string userId,
            Guid conversationId,
            Guid proposalId,
            Guid expectedAttemptId,
            string? safeErrorCode,
            string? safeErrorMessage,
            DateTime nowUtc,
            CancellationToken cancellationToken = default);

        Task<GlobalCoachProposalRecord?> RestorePendingAsync(
            string userId,
            Guid conversationId,
            Guid proposalId,
            Guid expectedAttemptId,
            string? safeErrorCode,
            string? safeErrorMessage,
            DateTime nowUtc,
            CancellationToken cancellationToken = default);

        Task<GlobalCoachProposalRecord?> CancelPendingAsync(
            string userId,
            Guid conversationId,
            Guid proposalId,
            DateTime nowUtc,
            CancellationToken cancellationToken = default);

        /// <summary>
        /// Checks authoritative specialized sports tables (Rutinas / SesionesAdaptacion)
        /// for an already-committed resource matching (userId, externalProposalId, proposalHash)
        /// before allowing any retry of an uncertain or lease-expired confirmation.
        /// </summary>
        Task<ReconciledProposalResource?> FindReconciledResourceAsync(
            string userId,
            TipoPropuestaConversacionCoach type,
            string externalProposalId,
            string proposalHash,
            CancellationToken cancellationToken = default);
    }
}
