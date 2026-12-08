namespace Entrenate.Application.Coach.GlobalCoach.Persistence
{
    /// <summary>
    /// Actively enforced, startup-validated limits for Global Coach conversation persistence.
    /// Character limits are explicitly distinct from bytes and provider tokens.
    /// </summary>
    public sealed class GlobalCoachPersistenceOptions
    {
        public const string SectionName = "GlobalCoachPersistence";

        public const int DefaultMaxUserMessageChars = 500;
        public const int DefaultMaxCoachResponseChars = 8000;
        public const int DefaultMaxStructuredStateChars = 4000;
        public const int DefaultMaxRecentTurnsInPrompt = 6;
        public const int DefaultMaxHistoryPageSize = 50;
        public const int DefaultProcessingLeaseSeconds = 60;
        public const int DefaultRetentionDays = 90;
        public const int DefaultRetentionPurgeIntervalMinutes = 60;
        public const int DefaultRetentionPurgeBatchSize = 100;

        public int MaxUserMessageChars { get; set; } = DefaultMaxUserMessageChars;

        public int MaxCoachResponseChars { get; set; } = DefaultMaxCoachResponseChars;

        public int MaxStructuredStateChars { get; set; } = DefaultMaxStructuredStateChars;

        public int MaxRecentTurnsInPrompt { get; set; } = DefaultMaxRecentTurnsInPrompt;

        public int MaxHistoryPageSize { get; set; } = DefaultMaxHistoryPageSize;

        public int ProcessingLeaseSeconds { get; set; } = DefaultProcessingLeaseSeconds;

        public int RetentionDays { get; set; } = DefaultRetentionDays;

        public int RetentionPurgeIntervalMinutes { get; set; } = DefaultRetentionPurgeIntervalMinutes;

        public int RetentionPurgeBatchSize { get; set; } = DefaultRetentionPurgeBatchSize;

        public bool EnableScheduledRetentionPurge { get; set; } = true;

        public static IReadOnlyList<string> Validate(GlobalCoachPersistenceOptions? options)
        {
            if (options is null)
                return ["GlobalCoachPersistence no puede ser nulo."];

            var errors = new List<string>();

            if (options.MaxUserMessageChars is < 1 or > 500)
                errors.Add("GlobalCoachPersistence:MaxUserMessageChars debe estar entre 1 y 500.");

            if (options.MaxCoachResponseChars is < 200 or > 8000)
                errors.Add("GlobalCoachPersistence:MaxCoachResponseChars debe estar entre 200 y 8000.");

            if (options.MaxStructuredStateChars is < 256 or > 4000)
                errors.Add("GlobalCoachPersistence:MaxStructuredStateChars debe estar entre 256 y 4000.");

            if (options.MaxRecentTurnsInPrompt is < 1 or > 20)
                errors.Add("GlobalCoachPersistence:MaxRecentTurnsInPrompt debe estar entre 1 y 20.");

            if (options.MaxHistoryPageSize is < 1 or > 100)
                errors.Add("GlobalCoachPersistence:MaxHistoryPageSize debe estar entre 1 y 100.");

            if (options.ProcessingLeaseSeconds is < 5 or > 300)
                errors.Add("GlobalCoachPersistence:ProcessingLeaseSeconds debe estar entre 5 y 300.");

            if (options.RetentionDays is < 1 or > 365)
                errors.Add("GlobalCoachPersistence:RetentionDays debe estar entre 1 y 365.");

            if (options.RetentionPurgeIntervalMinutes is < 1 or > 1440)
                errors.Add("GlobalCoachPersistence:RetentionPurgeIntervalMinutes debe estar entre 1 y 1440.");

            if (options.RetentionPurgeBatchSize is < 1 or > 1000)
                errors.Add("GlobalCoachPersistence:RetentionPurgeBatchSize debe estar entre 1 y 1000.");

            return errors;
        }
    }
}
