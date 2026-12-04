using Entrenate.Api.Configuration;
using Entrenate.Api.Requests.Coach;
using Entrenate.Application.Coach.GlobalCoach.Orchestration;
using Entrenate.Application.Coach.GlobalCoach.Persistence;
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

        public GlobalCoachController(
            IGlobalCoachConversationService conversationService,
            IGlobalCoachOrchestrator orchestrator)
        {
            _conversationService = conversationService;
            _orchestrator = orchestrator;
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
    }
}
