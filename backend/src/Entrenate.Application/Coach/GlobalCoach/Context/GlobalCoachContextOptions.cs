namespace Entrenate.Application.Coach.GlobalCoach.Context
{
    /// <summary>
    /// Configurable, actively enforced bounds for Global Coach context retrieval
    /// and model-safe projection. Character limits are explicitly distinct from
    /// provider token counts.
    /// </summary>
    public sealed class GlobalCoachContextOptions
    {
        public const string SectionName = "GlobalCoachContext";

        public const int DefaultMaxHistorySessionsOnDemand = 5;
        public const int DefaultMaxActiveRoutineDaysInBaseContext = 7;
        public const int DefaultMaxRoutineExercisesOnDemand = 20;
        public const int DefaultMaxEquipmentItemsOnDemand = 30;
        public const int DefaultMaxEntityNameChars = 80;
        public const int DefaultMaxInputContextChars = 10_000;

        /// <summary>Maximum number of completed sessions loaded on demand from SQL.</summary>
        public int MaxHistorySessionsOnDemand { get; set; } = DefaultMaxHistorySessionsOnDemand;

        /// <summary>Maximum number of active routine days included in the base snapshot.</summary>
        public int MaxActiveRoutineDaysInBaseContext { get; set; } = DefaultMaxActiveRoutineDaysInBaseContext;

        /// <summary>Maximum number of exercises projected per routine day on demand.</summary>
        public int MaxRoutineExercisesOnDemand { get; set; } = DefaultMaxRoutineExercisesOnDemand;

        /// <summary>Maximum number of user equipment items projected on demand.</summary>
        public int MaxEquipmentItemsOnDemand { get; set; } = DefaultMaxEquipmentItemsOnDemand;

        /// <summary>Maximum characters kept per user-authored name in model-facing context.</summary>
        public int MaxEntityNameChars { get; set; } = DefaultMaxEntityNameChars;

        /// <summary>
        /// Maximum character budget for the serialized model-facing context projection.
        /// This bounds characters (not tokens) to prevent oversized prompts deterministically.
        /// </summary>
        public int MaxInputContextChars { get; set; } = DefaultMaxInputContextChars;

        public static IReadOnlyList<string> Validate(GlobalCoachContextOptions? options)
        {
            if (options is null)
                return ["GlobalCoachContext no puede ser nulo."];

            var errors = new List<string>();

            if (options.MaxHistorySessionsOnDemand is < 1 or > 20)
                errors.Add("GlobalCoachContext:MaxHistorySessionsOnDemand debe estar entre 1 y 20.");

            if (options.MaxActiveRoutineDaysInBaseContext is < 1 or > 14)
                errors.Add("GlobalCoachContext:MaxActiveRoutineDaysInBaseContext debe estar entre 1 y 14.");

            if (options.MaxRoutineExercisesOnDemand is < 1 or > 50)
                errors.Add("GlobalCoachContext:MaxRoutineExercisesOnDemand debe estar entre 1 y 50.");

            if (options.MaxEquipmentItemsOnDemand is < 1 or > 100)
                errors.Add("GlobalCoachContext:MaxEquipmentItemsOnDemand debe estar entre 1 y 100.");

            if (options.MaxEntityNameChars is < 20 or > 200)
                errors.Add("GlobalCoachContext:MaxEntityNameChars debe estar entre 20 y 200.");

            if (options.MaxInputContextChars is < 1_000 or > 50_000)
                errors.Add("GlobalCoachContext:MaxInputContextChars debe estar entre 1000 y 50000.");

            return errors;
        }
    }
}
