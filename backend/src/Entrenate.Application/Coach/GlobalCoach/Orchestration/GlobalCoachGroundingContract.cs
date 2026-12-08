using Entrenate.Domain.Enums;

namespace Entrenate.Application.Coach.GlobalCoach.Orchestration
{
    public enum GlobalCoachFactSource
    {
        AuthorizedRecord = 0,
        DeterministicEngine = 1,
        ActiveProposalState = 2,
        UserProfile = 3,
        GeneralEducation = 4
    }

    public enum GlobalCoachDataAvailability
    {
        Available = 0,
        Partial = 1,
        Insufficient = 2,
        Unavailable = 3,
        NotApplicable = 4
    }

    public enum GlobalCoachWarningCategory
    {
        Safety = 0,
        UnmetConstraint = 1,
        Feasibility = 2,
        InsufficientData = 3,
        CapabilityLimitation = 4,
        Secondary = 5
    }

    public enum GlobalCoachResponseMode
    {
        DeterministicOnly = 0,
        GroundedComposition = 1,
        EducationalGeneralGuidance = 2
    }

    /// <summary>
    /// Minimal typed representation of a single authorized sports fact
    /// produced by repositories or deterministic engines (never by an LLM).
    /// </summary>
    public sealed record GlobalCoachGroundedFact(
        string FactId,
        string EntityName,
        GlobalCoachFactSource Source,
        string MetricKey,
        string? Value,
        string? Unit = null,
        DateTime? ObservedAtUtc = null,
        GlobalCoachDataAvailability Availability = GlobalCoachDataAvailability.Available,
        bool? IsComparable = null);

    public sealed record GlobalCoachRequiredWarning(
        string Code,
        GlobalCoachWarningCategory Category,
        string Text,
        bool RequiredInAnswer = true);

    /// <summary>
    /// Explicit internal grounding contract attached to a capability execution result.
    /// Separates authorized sports evidence, allowed/forbidden claims, and required warnings
    /// from response wording.
    /// </summary>
    public sealed record GlobalCoachGroundingContract(
        string Capability,
        GlobalCoachResponseMode ResponseMode,
        string? PrimaryEntityName,
        GlobalCoachDataAvailability DataAvailability,
        IReadOnlyList<GlobalCoachGroundedFact> Facts,
        IReadOnlyList<string> AllowedClaims,
        IReadOnlyList<string> ForbiddenClaims,
        IReadOnlyList<GlobalCoachRequiredWarning> Warnings,
        IReadOnlyList<decimal>? AuthorizedLoadsKg = null,
        IReadOnlyList<int>? AuthorizedReps = null,
        IReadOnlyList<int>? AuthorizedRirValues = null,
        IReadOnlyList<string>? KnownOtherEntityNames = null,
        string? ProposalStatus = null,
        decimal? LatestExposureLoadKg = null,
        IReadOnlyList<int>? LatestExposureReps = null,
        IReadOnlyList<int>? LatestExposureRirValues = null,
        IReadOnlyList<string>? AuthorizedDates = null,
        NivelExperiencia? UserExperienceLevel = null);

    public sealed record GlobalCoachGroundingValidationResult(
        bool IsValid,
        string? IncompatibilityReason = null,
        string? MissingWarningCode = null);
}
