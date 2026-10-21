namespace JuniorHub.Domain.Enums;

/// <summary>Why XP was awarded (BR-14).</summary>
public enum XpReason
{
    VideoWatched,
    TrackQuizPassed,
    LessonPassed,
    TaskDone,
    SimulationCompleted,
    ProjectCompleted,

    /// <summary>A course level's exam passed for the first time.</summary>
    LevelExamPassed
}
