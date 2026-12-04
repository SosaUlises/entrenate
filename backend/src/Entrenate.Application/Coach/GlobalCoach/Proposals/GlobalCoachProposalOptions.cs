using System.ComponentModel.DataAnnotations;

namespace Entrenate.Application.Coach.GlobalCoach.Proposals
{
    public sealed class GlobalCoachProposalOptions
    {
        public const string SectionName = "GlobalCoachProposals";

        [Range(1, 1440)]
        public int ProposalExpirationMinutes { get; set; } = 30;

        [Range(10, 300)]
        public int ConfirmationLeaseSeconds { get; set; } = 60;

        [Range(512, 32000)]
        public int MaxRequestSnapshotChars { get; set; } = 8000;

        [Range(4096, 128000)]
        public int MaxProposalPayloadChars { get; set; } = 64000;

        [Range(256, 16000)]
        public int MaxExecutionResultChars { get; set; } = 4000;
    }
}
