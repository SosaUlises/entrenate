namespace Entrenate.Application.Coach.GlobalCoach.Orchestration
{
    public enum GlobalCoachIntent
    {
        GeneralGuidance = 1,
        TrainingProfileQuery = 2,
        ActiveRoutineQuery = 3,
        TrainingScheduleQuery = 4,
        TrainingHistoryQuery = 5,
        ProgressQuery = 6,
        PostSessionReview = 7,
        ActiveSessionQuery = 8,
        ActiveSessionHandoff = 9,
        RoutinePlanning = 10,
        SessionAdaptation = 11,
        ClarificationNeeded = 12,
        OutOfScope = 13
    }
}
