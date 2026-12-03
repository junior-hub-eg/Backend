using JuniorHub.Domain.Enums;

namespace JuniorHub.Application.Common;

/// <summary>
/// The admin's XP rulebook (26 Oct 2026). Every XP award asks it how many points to give: 0 when the rule is inactive or
/// the student reached the rule's daily limit, otherwise the rule's points (per right answer for the Quick Checks).
/// </summary>
public interface IXpRules
{
    Task<int> PointsAsync(Guid studentId, XpReason reason, CancellationToken cancellationToken);

    /// <summary>The rule's points without a student's daily limit, to show what an action is worth (0 when inactive).</summary>
    Task<int> RulePointsAsync(XpReason reason, CancellationToken cancellationToken);

    /// <summary>The rule's points and daily limit (0 points when inactive), to show a student's daily cap.</summary>
    Task<(int Points, int? DailyLimit)> RuleAsync(XpReason reason, CancellationToken cancellationToken);
}

/// <summary>The built-in amounts (the Xp settings): the seed of the rulebook and the fallback when a rule row is missing.</summary>
public static class XpDefaults
{
    /// <summary>The reasons the rulebook manages. A badge's bonus comes from the badge itself.</summary>
    public static IReadOnlyList<XpReason> RuledReasons { get; } =
        Enum.GetValues<XpReason>().Where(r => r != XpReason.BadgeBonus).ToArray();

    public static int For(XpOptions options, XpReason reason) => reason switch
    {
        XpReason.VideoWatched => options.VideoWatched,
        XpReason.TrackQuizPassed => options.TrackQuizPassed,
        XpReason.LessonPassed => options.LessonPassed,
        XpReason.TaskDone => options.TaskDone,
        XpReason.SimulationCompleted => options.SimulationCompleted,
        XpReason.ProjectCompleted => options.ProjectCompleted,
        XpReason.LevelExamPassed => options.LevelExamPassed,
        XpReason.VideoLinkChecked => options.VideoLinkAnswer,
        XpReason.GrammarSentenceRight => options.GrammarSentence,
        XpReason.GrammarQuickCheck => options.GrammarQuickCheckAnswer,
        XpReason.CommitPushed => options.CommitPushed,
        XpReason.PullRequestMerged => options.PullRequestMerged,
        XpReason.FigmaVersionSaved => options.FigmaVersionSaved,
        _ => 0,
    };

    /// <summary>
    /// The built-in daily limit (2 Dec 2026): the code and design activity from the webhooks is capped per day so XP
    /// cannot be farmed with tiny commits. Null means no limit.
    /// </summary>
    public static int? DailyLimitFor(XpOptions options, XpReason reason) => reason switch
    {
        XpReason.CommitPushed => options.CommitPushedDailyLimit,
        XpReason.PullRequestMerged => options.PullRequestMergedDailyLimit,
        XpReason.FigmaVersionSaved => options.FigmaVersionSavedDailyLimit,
        _ => null,
    };
}
