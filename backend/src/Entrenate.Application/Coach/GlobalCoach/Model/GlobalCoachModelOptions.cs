namespace Entrenate.Application.Coach.GlobalCoach.Model
{
    public sealed class GlobalCoachModelOptions
    {
        public const string SectionName = "GlobalCoachModel";

        public const int DefaultClassifierMaxOutputTokens = 320;
        public const int DefaultClassifierTimeoutSeconds = 12;
        public const int DefaultReplyMaxOutputTokens = 900;
        public const int DefaultReplyTimeoutSeconds = 25;
        public const int DefaultTotalTurnBudgetSeconds = 45;
        public const int DefaultMaxClassifierRetries = 1;
        public const int DefaultMaxReplyRetries = 1;

        public int ClassifierMaxOutputTokens { get; set; } = DefaultClassifierMaxOutputTokens;
        public int ClassifierTimeoutSeconds { get; set; } = DefaultClassifierTimeoutSeconds;
        public int ReplyMaxOutputTokens { get; set; } = DefaultReplyMaxOutputTokens;
        public int ReplyTimeoutSeconds { get; set; } = DefaultReplyTimeoutSeconds;

        /// <summary>
        /// End-to-end turn processing budget strictly lower than ProcessingLeaseSeconds (60s)
        /// so a valid in-flight turn does not lose its database lease while processing.
        /// </summary>
        public int TotalTurnBudgetSeconds { get; set; } = DefaultTotalTurnBudgetSeconds;

        public int MaxClassifierRetries { get; set; } = DefaultMaxClassifierRetries;
        public int MaxReplyRetries { get; set; } = DefaultMaxReplyRetries;

        public static IReadOnlyList<string> Validate(GlobalCoachModelOptions? options)
        {
            if (options is null)
                return ["GlobalCoachModel no puede ser nulo."];

            var errors = new List<string>();

            if (options.ClassifierMaxOutputTokens is < 64 or > 1024)
                errors.Add("GlobalCoachModel:ClassifierMaxOutputTokens debe estar entre 64 y 1024.");
            if (options.ClassifierTimeoutSeconds is < 3 or > 30)
                errors.Add("GlobalCoachModel:ClassifierTimeoutSeconds debe estar entre 3 y 30.");
            if (options.ReplyMaxOutputTokens is < 128 or > 2048)
                errors.Add("GlobalCoachModel:ReplyMaxOutputTokens debe estar entre 128 y 2048.");
            if (options.ReplyTimeoutSeconds is < 5 or > 45)
                errors.Add("GlobalCoachModel:ReplyTimeoutSeconds debe estar entre 5 y 45.");
            if (options.TotalTurnBudgetSeconds is < 10 or > 55)
                errors.Add("GlobalCoachModel:TotalTurnBudgetSeconds debe estar entre 10 y 55.");
            if (options.MaxClassifierRetries is < 0 or > 1)
                errors.Add("GlobalCoachModel:MaxClassifierRetries debe estar entre 0 y 1.");
            if (options.MaxReplyRetries is < 0 or > 1)
                errors.Add("GlobalCoachModel:MaxReplyRetries debe estar entre 0 y 1.");

            return errors;
        }
    }
}
