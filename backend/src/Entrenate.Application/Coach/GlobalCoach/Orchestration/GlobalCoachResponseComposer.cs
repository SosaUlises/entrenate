using System.Diagnostics;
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
            var sw = Stopwatch.StartNew();
            var capabilityName = capabilityResult.GroundingContract?.Capability
                ?? capabilityResult.UpdatedState?.ActiveIntent
                ?? "Unknown";

            if (capabilityResult.SkipLlmComposer || capabilityResult.GroundedFacts is null)
            {
                sw.Stop();
                GlobalCoachDiagnostics.RecordGroundingValidation(
                    capabilityName,
                    outcome: "deterministic",
                    fallbackUsed: false,
                    incompatibilityReason: null,
                    missingRequiredWarning: false,
                    compositionElapsedMs: sw.Elapsed.TotalMilliseconds,
                    modelCalls: 0);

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
                    SystemInstructions: GlobalCoachPersonality.BuildReplySystemInstructions(
                        capabilityResult.GroundingContract?.ResponseMode,
                        capabilityResult.GroundingContract?.UserExperienceLevel),
                    GroundedFactsJson: JsonSerializer.Serialize(capabilityResult.GroundedFacts, JsonOptions),
                    RecentTurns: recentTurns,
                    UserMessage: userMessage),
                cancellationToken);

            var sanitized = GlobalCoachPersonality.SanitizeCoachAnswer(
                reply.Answer,
                _persistenceOptions.MaxCoachResponseChars);

            var validation = GlobalCoachGroundingValidator.Validate(
                sanitized,
                capabilityResult.GroundingContract,
                capabilityResult.GroundingExpectations);

            sw.Stop();

            if (!validation.IsValid)
            {
                GlobalCoachDiagnostics.RecordGroundingFallback();
                GlobalCoachDiagnostics.RecordGroundingValidation(
                    capabilityName,
                    outcome: "rejected_fallback",
                    fallbackUsed: true,
                    incompatibilityReason: validation.IncompatibilityReason,
                    missingRequiredWarning: validation.MissingWarningCode is not null,
                    compositionElapsedMs: sw.Elapsed.TotalMilliseconds,
                    modelCalls: 1);

                return GlobalCoachPersonality.SanitizeCoachAnswer(
                    capabilityResult.DeterministicFallbackAnswer,
                    _persistenceOptions.MaxCoachResponseChars);
            }

            GlobalCoachDiagnostics.RecordGroundingValidation(
                capabilityName,
                outcome: "accepted",
                fallbackUsed: false,
                incompatibilityReason: null,
                missingRequiredWarning: false,
                compositionElapsedMs: sw.Elapsed.TotalMilliseconds,
                modelCalls: 1);

            var withWarnings = GlobalCoachGroundingValidator.EnsureRequiredWarnings(
                sanitized,
                capabilityResult.GroundingContract);

            return GlobalCoachPersonality.SanitizeCoachAnswer(
                withWarnings,
                _persistenceOptions.MaxCoachResponseChars);
        }
    }
}
