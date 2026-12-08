using System.Text.Json;
using System.Text.Json.Serialization;

namespace Entrenate.Application.Coach.GlobalCoach.Persistence
{
    /// <summary>
    /// Minimal, typed, versioned conversational state persisted alongside a thread.
    /// Stored references are hints only — they never grant authorization or guarantee freshness.
    /// </summary>
    public sealed record GlobalCoachStructuredState(
        int SchemaVersion = GlobalCoachStructuredState.CurrentSchemaVersion,
        string? ActiveIntent = null,
        Guid? SelectedExerciseId = null,
        Guid? SelectedRoutineId = null,
        Guid? SelectedRoutineDayId = null,
        Guid? ReferencedSessionId = null,
        string? PendingClarificationCode = null,
        GlobalCoachStructuredConstraints? UserConstraints = null,
        Guid? ActiveProposalId = null,
        string? ActiveProposalType = null,
        IReadOnlyList<string>? PendingExerciseOptions = null,
        string? PendingMuscleFocus = null,
        string? PendingAdaptationReason = null,
        string? LastCompletedCapability = null,
        bool? SafetyAdvisoryActive = null)
    {
        public const int CurrentSchemaVersion = 1;
        public const int MaxCodeFieldChars = 64;

        private static readonly JsonSerializerOptions SerializerOptions = new()
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
        };

        public static string? SerializeAndValidate(
            GlobalCoachStructuredState? state,
            int maxChars)
        {
            if (state is null)
                return null;

            if (state.SchemaVersion != CurrentSchemaVersion)
                throw new ArgumentException(
                    $"SchemaVersion no soportado: {state.SchemaVersion}.",
                    nameof(state));

            ValidateCodeField(state.ActiveIntent, nameof(state.ActiveIntent));
            ValidateCodeField(state.PendingClarificationCode, nameof(state.PendingClarificationCode));
            ValidateCodeField(state.ActiveProposalType, nameof(state.ActiveProposalType));
            ValidateCodeField(state.PendingMuscleFocus, nameof(state.PendingMuscleFocus));
            ValidateCodeField(state.PendingAdaptationReason, nameof(state.PendingAdaptationReason));
            ValidateCodeField(state.LastCompletedCapability, nameof(state.LastCompletedCapability));

            if (state.UserConstraints is not null)
            {
                if (state.UserConstraints.AvailableMinutes is < 15 or > 240)
                    throw new ArgumentException(
                        "AvailableMinutes debe estar entre 15 y 240.",
                        nameof(state));

                ValidateCodeField(
                    state.UserConstraints.EffortPreference,
                    nameof(state.UserConstraints.EffortPreference));
            }

            var json = JsonSerializer.Serialize(state, SerializerOptions);
            if (json.Length > maxChars)
                throw new ArgumentException(
                    $"El estado conversacional estructurado excede el máximo de {maxChars} caracteres.",
                    nameof(state));

            return json;
        }

        public static GlobalCoachStructuredState? DeserializeSafe(string? json)
        {
            if (string.IsNullOrWhiteSpace(json))
                return null;

            try
            {
                return JsonSerializer.Deserialize<GlobalCoachStructuredState>(
                    json,
                    SerializerOptions);
            }
            catch (JsonException)
            {
                return null;
            }
        }

        private static void ValidateCodeField(string? value, string fieldName)
        {
            if (value is null)
                return;

            var trimmed = value.Trim();
            if (trimmed.Length == 0 || trimmed.Length > MaxCodeFieldChars)
                throw new ArgumentException(
                    $"{fieldName} debe tener entre 1 y {MaxCodeFieldChars} caracteres.",
                    fieldName);
        }
    }

    public sealed record GlobalCoachStructuredConstraints(
        int? AvailableMinutes = null,
        string? EffortPreference = null,
        bool? LimitedEquipmentMentioned = null,
        string? EquipmentMode = null,
        IReadOnlyList<string>? EquipmentNames = null,
        IReadOnlyList<string>? ExcludedExerciseNames = null);
}
