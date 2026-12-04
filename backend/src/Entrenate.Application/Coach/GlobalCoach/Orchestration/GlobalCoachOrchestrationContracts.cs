using System.Text.Json;
using System.Text.Json.Serialization;
using Entrenate.Application.Coach.GlobalCoach.Proposals;
using Entrenate.Domain.Enums;

namespace Entrenate.Application.Coach.GlobalCoach.Orchestration
{
    public sealed record GlobalCoachTurnResponseDto(
        Guid ConversationId,
        Guid TurnId,
        string ClientTurnId,
        int Sequence,
        EstadoTurnoConversacionalCoach Status,
        string? Answer,
        bool WasReplayed,
        GlobalCoachStructuredContentDto? StructuredContent = null,
        GlobalCoachClarificationDto? Clarification = null,
        GlobalCoachHandoffDto? Handoff = null,
        GlobalCoachProposalSummaryDto? Proposal = null,
        GlobalCoachRecoverableErrorDto? Error = null);

    public sealed record GlobalCoachStructuredContentDto(
        int SchemaVersion,
        string Kind,
        string Title,
        string? Subtitle = null,
        IReadOnlyList<GlobalCoachStructuredMetricDto>? Metrics = null,
        IReadOnlyList<string>? Highlights = null);

    public sealed record GlobalCoachStructuredMetricDto(
        string Label,
        string Value);

    public sealed record GlobalCoachClarificationDto(
        string Code,
        string Question,
        IReadOnlyList<string> Options);

    /// <summary>
    /// Strictly backend-constructed handoff pointing only to whitelisted in-app routes.
    /// The LLM can never supply arbitrary URLs or frontend components.
    /// </summary>
    public sealed record GlobalCoachHandoffDto(
        string Target,
        string Label,
        string Route,
        string? ContextNote = null);

    public sealed record GlobalCoachRecoverableErrorDto(
        string Code,
        string Message,
        bool Retryable);

    public sealed record GlobalCoachPersistedTurnPayload(
        int SchemaVersion,
        GlobalCoachStructuredContentDto? StructuredContent,
        GlobalCoachClarificationDto? Clarification,
        GlobalCoachHandoffDto? Handoff,
        GlobalCoachProposalSummaryDto? Proposal = null)
    {
        public const int CurrentSchemaVersion = 1;
        public const int MaxSerializedChars = 8000;

        private static readonly JsonSerializerOptions JsonOptions = new()
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
        };

        public static string? Serialize(GlobalCoachPersistedTurnPayload? payload)
        {
            if (payload is null ||
                (payload.StructuredContent is null &&
                 payload.Clarification is null &&
                 payload.Handoff is null))
            {
                return null;
            }

            var json = JsonSerializer.Serialize(payload, JsonOptions);
            return json.Length <= MaxSerializedChars ? json : null;
        }

        public static GlobalCoachPersistedTurnPayload? DeserializeSafe(string? json)
        {
            if (string.IsNullOrWhiteSpace(json))
                return null;

            try
            {
                return JsonSerializer.Deserialize<GlobalCoachPersistedTurnPayload>(
                    json,
                    JsonOptions);
            }
            catch (JsonException)
            {
                return null;
            }
        }
    }
}
