using Entrenate.Api.Configuration;
using Entrenate.Api.Requests.Coach;
using Entrenate.Application.Coach.GlobalCoach.Orchestration;
using Entrenate.Application.Coach.GlobalCoach.Persistence;
using Entrenate.Application.Coach.GlobalCoach.Proposals;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Entrenate.Api.Controllers
{
    [ApiController]
    [Authorize]
    [Route("api/coach/global/conversations")]
    public sealed class GlobalCoachController : ControllerBase
    {
        private readonly IGlobalCoachConversationService _conversationService;
        private readonly IGlobalCoachOrchestrator _orchestrator;
        private readonly IGlobalCoachProposalService _proposalService;

        public GlobalCoachController(
            IGlobalCoachConversationService conversationService,
            IGlobalCoachOrchestrator orchestrator,
            IGlobalCoachProposalService proposalService)
        {
            _conversationService = conversationService;
            _orchestrator = orchestrator;
            _proposalService = proposalService;
        }

        [HttpPost]
        [EnableRateLimiting(GlobalCoachRateLimitingConfiguration.GlobalCoachManagement)]
        public async Task<ActionResult<GlobalCoachConversationSummaryDto>> CreateConversation(
            CancellationToken cancellationToken)
        {
            var created = await _conversationService.CreateConversationAsync(cancellationToken);
            return CreatedAtAction(
                nameof(GetTurns),
                new { conversationId = created.ConversationId },
                created);
        }

        [HttpGet]
        [EnableRateLimiting(GlobalCoachRateLimitingConfiguration.GlobalCoachManagement)]
        public async Task<IActionResult> ListConversations(
            [FromQuery] int? limit,
            [FromQuery] string? cursor,
            [FromQuery] bool paged = false,
            CancellationToken cancellationToken = default)
        {
            if (limit.HasValue && limit.Value <= 0)
            {
                return BadRequest(new ProblemDetails
                {
                    Status = StatusCodes.Status400BadRequest,
                    Title = "Parámetro inválido",
                    Detail = "limit debe ser mayor que cero."
                });
            }

            if (!string.IsNullOrWhiteSpace(cursor) &&
                !GlobalCoachConversationCursor.TryDecode(cursor, out _, out _))
            {
                return BadRequest(new ProblemDetails
                {
                    Status = StatusCodes.Status400BadRequest,
                    Title = "Cursor inválido",
                    Detail = "El cursor de paginación es inválido."
                });
            }

            var page = await _conversationService.ListConversationsPageAsync(
                limit,
                cursor,
                cancellationToken);

            Response.Headers["X-Has-More"] = page.HasMore ? "true" : "false";
            if (!string.IsNullOrEmpty(page.NextCursor))
            {
                Response.Headers["X-Next-Cursor"] = page.NextCursor;
            }

            return paged ? Ok(page) : Ok(page.Items);
        }

        [HttpGet("{conversationId:guid}/turns")]
        [EnableRateLimiting(GlobalCoachRateLimitingConfiguration.GlobalCoachManagement)]
        public async Task<ActionResult<GlobalCoachTurnPageDto>> GetTurns(
            Guid conversationId,
            [FromQuery] int? pageSize,
            [FromQuery] int? beforeSequence,
            CancellationToken cancellationToken)
        {
            var page = await _conversationService.GetTurnsPageAsync(
                conversationId,
                pageSize,
                beforeSequence,
                cancellationToken);

            if (page is null)
                return NotFound();

            // Hydrate live proposal status/confirmability so historical turns never show stale PendienteConfirmacion
            var hydratedTurns = new List<GlobalCoachTurnDto>(page.Turns.Count);
            foreach (var turn in page.Turns)
            {
                var payload = GlobalCoachPersistedTurnPayload.DeserializeSafe(turn.StructuredPayloadJson);
                if (payload?.Proposal is not null)
                {
                    var liveProposal = await _proposalService.RefreshProposalSummaryAsync(
                        conversationId,
                        payload.Proposal,
                        cancellationToken);
                    var updatedPayloadJson = GlobalCoachPersistedTurnPayload.Serialize(payload with { Proposal = liveProposal });
                    hydratedTurns.Add(turn with { StructuredPayloadJson = updatedPayloadJson });
                }
                else
                {
                    hydratedTurns.Add(turn);
                }
            }

            return Ok(page with { Turns = hydratedTurns });
        }

        [HttpPost("{conversationId:guid}/turns")]
        [EnableRateLimiting(GlobalCoachRateLimitingConfiguration.GlobalCoachTurns)]
        public async Task<ActionResult<GlobalCoachTurnResponseDto>> SendTurn(
            Guid conversationId,
            [FromBody] SendGlobalCoachTurnRequest request,
            CancellationToken cancellationToken)
        {
            var response = await _orchestrator.SendTurnAsync(
                conversationId,
                request.ClientTurnId,
                request.Message,
                cancellationToken);

            return Ok(response);
        }

        [HttpDelete("{conversationId:guid}")]
        [EnableRateLimiting(GlobalCoachRateLimitingConfiguration.GlobalCoachManagement)]
        public async Task<IActionResult> DeleteConversation(
            Guid conversationId,
            CancellationToken cancellationToken)
        {
            var deleted = await _conversationService.DeleteConversationAsync(
                conversationId,
                cancellationToken);

            return deleted ? NoContent() : NotFound();
        }

        [HttpGet("{conversationId:guid}/proposals/{proposalId:guid}")]
        [EnableRateLimiting(GlobalCoachRateLimitingConfiguration.GlobalCoachManagement)]
        public async Task<ActionResult<GlobalCoachProposalDetailDto>> GetProposal(
            Guid conversationId,
            Guid proposalId,
            CancellationToken cancellationToken)
        {
            var proposal = await _proposalService.GetProposalAsync(
                conversationId,
                proposalId,
                cancellationToken);

            return proposal is null ? NotFound() : Ok(proposal);
        }

        [HttpPost("{conversationId:guid}/proposals/{proposalId:guid}/confirm")]
        [EnableRateLimiting(GlobalCoachRateLimitingConfiguration.GlobalCoachTurns)]
        public async Task<ActionResult<GlobalCoachProposalConfirmationResponseDto>> ConfirmProposal(
            Guid conversationId,
            Guid proposalId,
            CancellationToken cancellationToken)
        {
            var result = await _proposalService.ConfirmProposalAsync(
                conversationId,
                proposalId,
                cancellationToken);

            return Ok(result);
        }

        [HttpPost("{conversationId:guid}/proposals/{proposalId:guid}/cancel")]
        [EnableRateLimiting(GlobalCoachRateLimitingConfiguration.GlobalCoachTurns)]
        public async Task<ActionResult<GlobalCoachProposalCancelResponseDto>> CancelProposal(
            Guid conversationId,
            Guid proposalId,
            CancellationToken cancellationToken)
        {
            var result = await _proposalService.CancelProposalAsync(
                conversationId,
                proposalId,
                cancellationToken);

            return Ok(result);
        }
    }
}
