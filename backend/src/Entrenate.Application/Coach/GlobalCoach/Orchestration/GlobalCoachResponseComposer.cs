using System.Text.Json;
using Entrenate.Application.Coach.GlobalCoach.Model;
using Entrenate.Application.Coach.GlobalCoach.Persistence;
using Microsoft.Extensions.Options;

namespace Entrenate.Application.Coach.GlobalCoach.Orchestration
{
    public interface IGlobalCoachResponseComposer
    {
        Task<string> ComposeAsync(
            GlobalCoachCapabilityExecutionResult capabilityResult,
            string userMessage,
            GlobalCoachContextWindowDto contextWindow,
            CancellationToken cancellationToken = default);
    }

    public sealed class GlobalCoachResponseComposer : IGlobalCoachResponseComposer
    {
        private static readonly JsonSerializerOptions JsonOptions = new()
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase
        };

        private readonly IGlobalCoachModelProvider _modelProvider;
        private readonly GlobalCoachPersistenceOptions _persistenceOptions;

        public GlobalCoachResponseComposer(
            IGlobalCoachModelProvider modelProvider,
            IOptions<GlobalCoachPersistenceOptions> persistenceOptions)
        {
            _modelProvider = modelProvider;
            _persistenceOptions = persistenceOptions.Value;
        }

        public async Task<string> ComposeAsync(
            GlobalCoachCapabilityExecutionResult capabilityResult,
            string userMessage,
            GlobalCoachContextWindowDto contextWindow,
            CancellationToken cancellationToken = default)
        {
            if (capabilityResult.SkipLlmComposer || capabilityResult.GroundedFacts is null)
            {
                return GlobalCoachPersonality.SanitizeCoachAnswer(
                    capabilityResult.DeterministicFallbackAnswer,
                    _persistenceOptions.MaxCoachResponseChars);
            }

            var recentTurns = contextWindow.Turns
                .SelectMany(t => new[]
                {
                    new GlobalCoachModelTurn("user", t.UserMessage),
                    new GlobalCoachModelTurn("assistant", t.CoachResponse)
                })
                .ToArray();

            var reply = await _modelProvider.GenerateReplyAsync(
                new GlobalCoachReplyRequest(
                    SystemInstructions: GlobalCoachPersonality.BuildReplySystemInstructions(),
                    GroundedFactsJson: JsonSerializer.Serialize(capabilityResult.GroundedFacts, JsonOptions),
                    RecentTurns: recentTurns,
                    UserMessage: userMessage),
                cancellationToken);

            var sanitized = GlobalCoachPersonality.SanitizeCoachAnswer(
                reply.Answer,
                _persistenceOptions.MaxCoachResponseChars);

            if (string.IsNullOrWhiteSpace(sanitized) ||
                !GlobalCoachProgressGrounding.IsCompatibleWithGrounding(
                    sanitized,
                    capabilityResult.GroundingExpectations))
            {
                GlobalCoachDiagnostics.RecordGroundingFallback();
                return GlobalCoachPersonality.SanitizeCoachAnswer(
                    capabilityResult.DeterministicFallbackAnswer,
                    _persistenceOptions.MaxCoachResponseChars);
            }

            return sanitized;
        }
    }
}
