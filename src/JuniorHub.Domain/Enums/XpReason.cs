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
    LevelExamPassed,
    /// <summary>The Quick Check after a track video the teacher linked to their subject (25 Oct 2026).</summary>
    VideoLinkChecked,
    /// <summary>A grammar coach sentence parsed right (25 Oct 2026).</summary>
    GrammarSentenceRight,
    /// <summary>A grammar topic's Quick Check finished (25 Oct 2026).</summary>
    GrammarQuickCheck,

    /// <summary>The XP bonus of a badge the student earned (admin rewards, 26 Oct 2026). Points come from the badge.</summary>
    BadgeBonus,
}
