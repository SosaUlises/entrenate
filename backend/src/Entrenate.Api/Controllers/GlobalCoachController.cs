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
        public async Task<ActionResult<IReadOnlyList<GlobalCoachConversationSummaryDto>>> ListConversations(
            [FromQuery] int? limit,
            CancellationToken cancellationToken)
        {
            var conversations = await _conversationService.ListConversationsAsync(
                limit,
                cancellationToken);
            return Ok(conversations);
        }

        [HttpGet("{conversationId:guid}/turns")]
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

            return page is null ? NotFound() : Ok(page);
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
