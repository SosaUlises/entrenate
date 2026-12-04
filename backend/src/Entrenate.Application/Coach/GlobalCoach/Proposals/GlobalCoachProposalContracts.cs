using Entrenate.Application.Coach.AdaptiveTraining.DTOs;
using Entrenate.Application.Coach.AdaptiveTraining.Proposal;
using Entrenate.Application.Coach.GlobalCoach.Orchestration;
using Entrenate.Application.Coach.RoutinePlanner.DTOs;
using Entrenate.Domain.Enums;

namespace Entrenate.Application.Coach.GlobalCoach.Proposals
{
    public sealed record RoutineProposalRequestSnapshotV1(
        int SchemaVersion = 1);

    public sealed record AdaptiveProposalRequestSnapshotV1(
        Guid RoutineDayId,
        string? RoutineDayName,
        int? AvailableMinutes,
        IReadOnlyList<Guid>? AvailableEquipmentIds,
        IReadOnlyList<Guid>? ExcludedExerciseIds,
        SessionEffortPreference EffortPreference,
        int SchemaVersion = 1);

    public sealed record GlobalCoachProposalExecutionResultDto(
        Guid CreatedResourceId,
        string ResourceKind,
        string Route,
        bool? IsActiveRoutine,
        string Summary);

    public sealed record GlobalCoachProposalRecord(
        Guid ProposalId,
        Guid ConversationId,
        Guid TurnId,
        string UserId,
        TipoPropuestaConversacionCoach Type,
        string ExternalProposalId,
        string ProposalHash,
        int SchemaVersion,
        string RequestSnapshotJson,
        string ReviewablePayloadJson,
        bool IsFeasible,
        EstadoPropuestaConversacionCoach Status,
        DateTime CreatedAtUtc,
        DateTime ExpiresAtUtc,
        DateTime UpdatedAtUtc,
        Guid? ConfirmationAttemptId,
        DateTime? ConfirmationLeaseExpiresAtUtc,
        Guid? CreatedResourceId,
        string? ExecutionResultJson,
        string? LastErrorCode,
        string? LastSafeErrorMessage);

    public sealed record GlobalCoachProposalSummaryDto(
        Guid ProposalId,
        Guid ConversationId,
        string Type,
        string Status,
        bool IsFeasible,
        bool IsConfirmable,
        string Title,
        string? Subtitle,
        IReadOnlyList<GlobalCoachStructuredMetricDto> Metrics,
        IReadOnlyList<string> Highlights,
        IReadOnlyList<string> Warnings,
        DateTime ExpiresAtUtc,
        Guid? CreatedResourceId);

    public sealed record GlobalCoachProposalDetailDto(
        Guid ProposalId,
        Guid ConversationId,
        Guid TurnId,
        string Type,
        string ExternalProposalId,
        string ProposalHash,
        string Status,
        bool IsFeasible,
        bool IsConfirmable,
        DateTime CreatedAtUtc,
        DateTime ExpiresAtUtc,
        Guid? CreatedResourceId,
        RoutinePlannerProposalDto? RoutineProposal,
        SessionAdaptationProposalDto? AdaptationProposal,
        GlobalCoachProposalExecutionResultDto? ExecutionResult);

    public sealed record GlobalCoachProposalConfirmationResponseDto(
        Guid ProposalId,
        Guid ConversationId,
        string Type,
        string Status,
        bool WasReplayed,
        Guid CreatedResourceId,
        string ResourceKind,
        string Route,
        string Summary);

    public sealed record GlobalCoachProposalCancelResponseDto(
        Guid ProposalId,
        Guid ConversationId,
        string Status,
        string Message);

    public sealed record ReconciledProposalResource(
        Guid ResourceId,
        string ResourceKind,
        string Route,
        bool? IsActiveRoutine,
        string Summary);

    public enum ReserveProposalConfirmationOutcome
    {
        Reserved = 1,
        NotFound = 2,
        AlreadyExecuted = 3,
        NotFeasible = 4,
        AlreadyConfirming = 5,
        Expired = 6,
        NotConfirmableState = 7,
        NeedsReconciliation = 8
    }

    public sealed record ReserveProposalConfirmationResult(
        ReserveProposalConfirmationOutcome Outcome,
        GlobalCoachProposalRecord? Proposal,
        Guid? AttemptId);
}
