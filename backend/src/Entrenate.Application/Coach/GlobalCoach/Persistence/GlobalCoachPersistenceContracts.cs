using Entrenate.Domain.Enums;

namespace Entrenate.Application.Coach.GlobalCoach.Persistence
{
    public sealed record GlobalCoachConversationSummaryDto(
        Guid ConversationId,
        DateTime CreatedAtUtc,
        DateTime LastActivityAtUtc,
        int LastSequence,
        GlobalCoachStructuredState? StructuredState,
        string? FirstUserMessage = null);

    public sealed record GlobalCoachConversationPageDto(
        IReadOnlyList<GlobalCoachConversationSummaryDto> Items,
        bool HasMore,
        string? NextCursor);

    public sealed record GlobalCoachTurnDto(
        Guid TurnId,
        Guid ConversationId,
        string ClientTurnId,
        int Sequence,
        string UserMessage,
        string? CoachResponse,
        EstadoTurnoConversacionalCoach Status,
        Guid? ActiveAttemptId,
        string? ErrorCode,
        string? SafeErrorMessage,
        DateTime CreatedAtUtc,
        DateTime? CompletedAtUtc,
        string? StructuredPayloadJson = null);

    public sealed record GlobalCoachTurnPageDto(
        Guid ConversationId,
        IReadOnlyList<GlobalCoachTurnDto> Turns,
        bool HasMore,
        int? NextBeforeSequence);

    public sealed record GlobalCoachContextWindowTurnDto(
        int Sequence,
        string UserMessage,
        string CoachResponse,
        DateTime CompletedAtUtc);

    public sealed record GlobalCoachContextWindowDto(
        Guid ConversationId,
        IReadOnlyList<GlobalCoachContextWindowTurnDto> Turns,
        GlobalCoachStructuredState? StructuredState);

    public enum BeginGlobalCoachTurnOutcome
    {
        Reserved = 1,
        ReplayedCompleted = 2,
        AlreadyProcessing = 3,
        ConversationBusy = 4,
        IdempotencyConflict = 5,
        ConversationNotFound = 6,
        SupersededTurn = 7
    }

    public sealed record BeginGlobalCoachTurnResult(
        BeginGlobalCoachTurnOutcome Outcome,
        GlobalCoachTurnDto? Turn,
        Guid? AttemptId);

    public enum CompleteGlobalCoachTurnOutcome
    {
        Completed = 1,
        StaleAttempt = 2,
        ConversationNotFound = 3,
        TurnNotFound = 4
    }

    public sealed record CompleteGlobalCoachTurnResult(
        CompleteGlobalCoachTurnOutcome Outcome,
        GlobalCoachTurnDto? Turn);

    public enum FailGlobalCoachTurnOutcome
    {
        Failed = 1,
        StaleAttempt = 2,
        ConversationNotFound = 3,
        TurnNotFound = 4
    }

    public sealed record FailGlobalCoachTurnResult(
        FailGlobalCoachTurnOutcome Outcome,
        GlobalCoachTurnDto? Turn);

    public sealed record GlobalCoachPendingProposalCommit(
        Guid ProposalId,
        TipoPropuestaConversacionCoach Type,
        string ExternalProposalId,
        string ProposalHash,
        int SchemaVersion,
        string RequestSnapshotJson,
        string ReviewablePayloadJson,
        bool IsFeasible,
        DateTime ExpiresAtUtc);

    public sealed record PurgeExpiredConversationsResult(
        int DeletedConversationsCount,
        DateTime CutoffUtc,
        int DeferredForReconciliationCount = 0);
}
