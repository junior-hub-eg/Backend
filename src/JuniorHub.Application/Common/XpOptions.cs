namespace JuniorHub.Application.Common;

/// <summary>XP awarded per action (BR-14). Configurable in the "Xp" section; final values are OQ-03.</summary>
public sealed class XpOptions
{
    public const string SectionName = "Xp";

    public int VideoWatched { get; init; } = 5;
    public int TrackQuizPassed { get; init; } = 10;
    public int LessonPassed { get; init; } = 40;
    public int TaskDone { get; init; } = 20;
    public int SimulationCompleted { get; init; } = 30;

    /// <summary>The monitor approved the squad's project (decision of 21 Oct 2026).</summary>
    public int ProjectCompleted { get; init; } = 100;

    /// <summary>A course level's exam passed (decision of 21 Oct 2026).</summary>
    public int LevelExamPassed { get; init; } = 25;

    /// <summary>Per right answer of the Quick Check under a linked track video (25 Oct 2026).</summary>
    public int VideoLinkAnswer { get; init; } = 5;

    /// <summary>A grammar coach sentence parsed right (25 Oct 2026).</summary>
    public int GrammarSentence { get; init; } = 10;

    /// <summary>Per right answer of a grammar topic's Quick Check (25 Oct 2026).</summary>
    public int GrammarQuickCheckAnswer { get; init; } = 4;

    /// <summary>A commit pushed to the squad's repository (2 Dec 2026); at most <see cref="CommitPushedDailyLimit"/> a day.</summary>
    public int CommitPushed { get; init; } = 3;
    public int CommitPushedDailyLimit { get; init; } = 10;

    /// <summary>A pull request merged (2 Dec 2026).</summary>
    public int PullRequestMerged { get; init; } = 15;
    public int PullRequestMergedDailyLimit { get; init; } = 3;

    /// <summary>A version saved in the squad's Figma file (2 Dec 2026).</summary>
    public int FigmaVersionSaved { get; init; } = 5;
    public int FigmaVersionSavedDailyLimit { get; init; } = 4;
}
