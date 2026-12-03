namespace JuniorHub.Domain.Enums;

/// <summary>Where a squad's work activity came from (2 Dec 2026).</summary>
public enum WorkActivitySource
{
    GitHub,
    Figma,
}

/// <summary>What happened on the project's repository or design file (2 Dec 2026).</summary>
public enum WorkActivityKind
{
    Commit,
    PullRequestOpened,
    PullRequestMerged,
    FigmaVersion,
    FigmaComment,
}
