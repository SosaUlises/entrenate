using Entrenate.Application.Coach.AdaptiveTraining.DTOs;
using Entrenate.Application.Coach.GlobalCoach.Persistence;
using Entrenate.Application.Coach.RoutinePlanner.DTOs;

namespace Entrenate.Application.Coach.GlobalCoach.Proposals
{
    public sealed record GlobalCoachPreparedProposal(
        GlobalCoachProposalSummaryDto Summary,
        GlobalCoachPendingProposalCommit CommitPayload);

    public interface IGlobalCoachProposalService
    {
        GlobalCoachPreparedProposal PrepareRoutineProposal(
            Guid conversationId,
            RoutinePlannerProposalDto proposal);

        GlobalCoachPreparedProposal PrepareAdaptationProposal(
            Guid conversationId,
            SessionAdaptationProposalDto proposal,
            AdaptiveProposalRequestSnapshotV1 requestSnapshot);

        Task<GlobalCoachProposalSummaryDto> SaveRoutineProposalAsync(
            Guid conversationId,
            Guid turnId,
            RoutinePlannerProposalDto proposal,
            CancellationToken cancellationToken = default);

        Task<GlobalCoachProposalSummaryDto> SaveAdaptationProposalAsync(
            Guid conversationId,
            Guid turnId,
            SessionAdaptationProposalDto proposal,
            AdaptiveProposalRequestSnapshotV1 requestSnapshot,
            CancellationToken cancellationToken = default);

        Task<GlobalCoachProposalDetailDto?> GetProposalAsync(
            Guid conversationId,
            Guid proposalId,
            CancellationToken cancellationToken = default);

        Task<GlobalCoachProposalSummaryDto> RefreshProposalSummaryAsync(
            Guid conversationId,
            GlobalCoachProposalSummaryDto cachedSummary,
            CancellationToken cancellationToken = default);

        Task<GlobalCoachProposalConfirmationResponseDto> ConfirmProposalAsync(
            Guid conversationId,
            Guid proposalId,
            CancellationToken cancellationToken = default);

        Task<GlobalCoachProposalCancelResponseDto> CancelProposalAsync(
            Guid conversationId,
            Guid proposalId,
            CancellationToken cancellationToken = default);
    }
}
