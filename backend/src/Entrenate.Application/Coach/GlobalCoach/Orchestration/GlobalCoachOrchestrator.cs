using System.Diagnostics;
using Entrenate.Application.Coach.GlobalCoach.Context;
using Entrenate.Application.Coach.GlobalCoach.Model;
using Entrenate.Application.Coach.GlobalCoach.Persistence;
using Entrenate.Application.Coach.GlobalCoach.Proposals;
using Entrenate.Application.Common.Exceptions;
using Entrenate.Domain.Enums;
using Microsoft.Extensions.Options;

namespace Entrenate.Application.Coach.GlobalCoach.Orchestration
{
    public interface IGlobalCoachOrchestrator
    {
        Task<GlobalCoachTurnResponseDto> SendTurnAsync(
            Guid conversationId,
            string clientTurnId,
            string userMessage,
            CancellationToken cancellationToken = default);
    }

    public sealed class GlobalCoachOrchestrator : IGlobalCoachOrchestrator
    {
        private readonly IGlobalCoachConversationService _conversationService;
        private readonly IGlobalCoachContextBuilder _contextBuilder;
        private readonly IGlobalCoachIntentRouter _intentRouter;
        private readonly IGlobalCoachCapabilityDispatcher _capabilityDispatcher;
        private readonly IGlobalCoachResponseComposer _responseComposer;
        private readonly GlobalCoachModelOptions _modelOptions;
        private readonly IGlobalCoachProposalService? _proposalService;

        public GlobalCoachOrchestrator(
            IGlobalCoachConversationService conversationService,
            IGlobalCoachContextBuilder contextBuilder,
            IGlobalCoachIntentRouter intentRouter,
            IGlobalCoachCapabilityDispatcher capabilityDispatcher,
            IGlobalCoachResponseComposer responseComposer,
            IOptions<GlobalCoachModelOptions> modelOptions,
            IGlobalCoachProposalService? proposalService = null)
        {
            _conversationService = conversationService;
            _contextBuilder = contextBuilder;
            _intentRouter = intentRouter;
            _capabilityDispatcher = capabilityDispatcher;
            _responseComposer = responseComposer;
            _modelOptions = modelOptions.Value;
            _proposalService = proposalService;
        }

        public async Task<GlobalCoachTurnResponseDto> SendTurnAsync(
            Guid conversationId,
            string clientTurnId,
            string userMessage,
            CancellationToken cancellationToken = default)
        {
            // Step 1: Reserve turn (short DB transaction inside store)
            var begin = await _conversationService.BeginTurnAsync(
                conversationId,
                clientTurnId,
                userMessage,
                cancellationToken);

            switch (begin.Outcome)
            {
                case BeginGlobalCoachTurnOutcome.ConversationNotFound:
                    throw new NotFoundException("Conversación no encontrada.");

                case BeginGlobalCoachTurnOutcome.IdempotencyConflict:
                    throw new ConflictException(
                        "Ese identificador de turno ya fue utilizado con otro mensaje.");

                case BeginGlobalCoachTurnOutcome.AlreadyProcessing:
                    throw new ConflictException(
                        "Este mensaje todavía se está procesando.");

                case BeginGlobalCoachTurnOutcome.ConversationBusy:
                    throw new ConflictException(
                        "Hay otro turno en procesamiento en esta conversación. Esperá a que finalice.");

                case BeginGlobalCoachTurnOutcome.SupersededTurn:
                    throw new ConflictException(
                        "Este turno quedó superado por un mensaje posterior. Enviá una nueva consulta.");

                case BeginGlobalCoachTurnOutcome.ReplayedCompleted:
                    return await BuildReplayedResponseAsync(begin.Turn!, cancellationToken);
            }

            var sw = Stopwatch.StartNew();
            var turn = begin.Turn!;
            var attemptId = begin.AttemptId!.Value;

            // Step 2: Process turn OUTSIDE any open DB transaction with bounded total budget
            using var turnBudgetCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            turnBudgetCts.CancelAfter(TimeSpan.FromSeconds(_modelOptions.TotalTurnBudgetSeconds));

            try
            {
                var snapshot = await _contextBuilder.BuildBaseSnapshotAsync(turnBudgetCts.Token);
                var modelContext = _contextBuilder.BuildModelContext(snapshot);
                var contextWindow = await _conversationService.GetRecentContextWindowAsync(
                    conversationId,
                    turnBudgetCts.Token)
                    ?? new GlobalCoachContextWindowDto(conversationId, [], null);

                var routing = await _intentRouter.RouteAsync(
                    turn.UserMessage,
                    snapshot,
                    modelContext,
                    contextWindow,
                    turnBudgetCts.Token);

                var capabilityResult = await _capabilityDispatcher.ExecuteAsync(
                    conversationId,
                    turn.TurnId,
                    routing,
                    turn.UserMessage,
                    snapshot,
                    modelContext,
                    contextWindow.StructuredState,
                    turnBudgetCts.Token);

                var answer = await _responseComposer.ComposeAsync(
                    capabilityResult,
                    turn.UserMessage,
                    contextWindow,
                    turnBudgetCts.Token);

                var payload = new GlobalCoachPersistedTurnPayload(
                    SchemaVersion: GlobalCoachPersistedTurnPayload.CurrentSchemaVersion,
                    StructuredContent: capabilityResult.StructuredContent,
                    Clarification: capabilityResult.Clarification,
                    Handoff: capabilityResult.Handoff,
                    Proposal: capabilityResult.Proposal);
                var payloadJson = GlobalCoachPersistedTurnPayload.Serialize(payload);

                // Step 3: Conditional atomic persistence of turn + optional proposal guarded by AttemptId + ownership
                var completed = await _conversationService.CompleteTurnAsync(
                    conversationId,
                    turn.TurnId,
                    attemptId,
                    answer,
                    updatedStructuredState: capabilityResult.UpdatedState,
                    updateStructuredState: true,
                    structuredPayloadJson: payloadJson,
                    pendingProposal: capabilityResult.PendingProposalCommit,
                    cancellationToken: CancellationToken.None);

                if (completed.Outcome == CompleteGlobalCoachTurnOutcome.ConversationNotFound)
                    throw new NotFoundException("La conversación fue eliminada durante el procesamiento.");

                if (completed.Outcome != CompleteGlobalCoachTurnOutcome.Completed)
                    throw new ConflictException("El turno fue reemplazado por un intento más reciente.");

                GlobalCoachDiagnostics.RecordTurnCompleted(
                    routing.Intent.ToString(),
                    routing.UsedDeterministicRoute,
                    sw.Elapsed.TotalMilliseconds);
                if (capabilityResult.Proposal is not null)
                    GlobalCoachDiagnostics.RecordProposalGenerated(capabilityResult.Proposal.Type);

                return new GlobalCoachTurnResponseDto(
                    ConversationId: conversationId,
                    TurnId: turn.TurnId,
                    ClientTurnId: turn.ClientTurnId,
                    Sequence: turn.Sequence,
                    Status: EstadoTurnoConversacionalCoach.Completado,
                    Answer: answer,
                    WasReplayed: false,
                    StructuredContent: capabilityResult.StructuredContent,
                    Clarification: capabilityResult.Clarification,
                    Handoff: capabilityResult.Handoff,
                    Proposal: capabilityResult.Proposal);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                await TryMarkFailedAsync(
                    conversationId,
                    turn.TurnId,
                    attemptId,
                    "ClientCancelled",
                    "La consulta fue cancelada antes de completarse.");
                throw;
            }
            catch (AiProviderException ex)
            {
                var (code, safeMsg) = ex.Failure switch
                {
                    AiProviderFailure.LocalLimit or AiProviderFailure.ProviderRateLimited =>
                        ("CoachRateLimited", "Alcanzaste temporalmente el límite de consultas. Intentá de nuevo en unos instantes."),
                    AiProviderFailure.Timeout =>
                        ("ProviderTimeout", "El Coach tardó más de lo esperado en responder. Podés reintentar."),
                    _ =>
                        ("ProviderUnavailable", "No pudimos completar esta respuesta ahora. Intentá nuevamente.")
                };

                await TryMarkFailedAsync(conversationId, turn.TurnId, attemptId, code, safeMsg);
                throw;
            }
            catch (OperationCanceledException)
            {
                await TryMarkFailedAsync(
                    conversationId,
                    turn.TurnId,
                    attemptId,
                    "TurnBudgetExceeded",
                    "La consulta tardó demasiado en procesarse. Podés reintentar.");
                throw new AiProviderException(AiProviderFailure.Timeout);
            }
            catch (Exception ex) when (ex is not NotFoundException and not ConflictException and not UnauthorizedAccessException)
            {
                await TryMarkFailedAsync(
                    conversationId,
                    turn.TurnId,
                    attemptId,
                    "ProcessingFailed",
                    "Ocurrió un problema al procesar tu consulta. Podés reintentar.");
                throw;
            }
        }

        private async Task TryMarkFailedAsync(
            Guid conversationId,
            Guid turnId,
            Guid attemptId,
            string code,
            string safeMessage)
        {
            try
            {
                await _conversationService.FailTurnAsync(
                    conversationId,
                    turnId,
                    attemptId,
                    code,
                    safeMessage,
                    CancellationToken.None);
            }
            catch
            {
                // Best-effort failure marking; lease expiration guarantees eventual recovery.
            }
        }

        private async Task<GlobalCoachTurnResponseDto> BuildReplayedResponseAsync(
            GlobalCoachTurnDto turn,
            CancellationToken cancellationToken)
        {
            var payload = GlobalCoachPersistedTurnPayload.DeserializeSafe(turn.StructuredPayloadJson);
            var hydratedProposal = payload?.Proposal;
            if (hydratedProposal is not null && _proposalService is not null)
            {
                hydratedProposal = await _proposalService.RefreshProposalSummaryAsync(
                    turn.ConversationId,
                    hydratedProposal,
                    cancellationToken);
            }

            return new GlobalCoachTurnResponseDto(
                ConversationId: turn.ConversationId,
                TurnId: turn.TurnId,
                ClientTurnId: turn.ClientTurnId,
                Sequence: turn.Sequence,
                Status: turn.Status,
                Answer: turn.CoachResponse,
                WasReplayed: true,
                StructuredContent: payload?.StructuredContent,
                Clarification: payload?.Clarification,
                Handoff: payload?.Handoff,
                Proposal: hydratedProposal);
        }
    }
}
