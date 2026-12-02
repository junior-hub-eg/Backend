using JuniorHub.Domain.Common;
using JuniorHub.Domain.Enums;

namespace JuniorHub.Domain.Interns;

/// <summary>
/// One thing GitHub or Figma told the platform about a squad's project (phase C, 2 Dec 2026): a commit, a pull request,
/// a saved Figma version or a comment. Unique on (SquadId, Source, ExternalId) so a delivery sent again counts once.
/// The student is null when the GitHub login or Figma handle matches no member.
/// </summary>
public sealed class ProjectActivity : Entity
{
    public const int ExternalIdMaxLength = 100;
    public const int TitleMaxLength = 300;
    public const int UrlMaxLength = 500;
    public const int ActorMaxLength = 100;

    private ProjectActivity() { }

    public ProjectActivity(
        Guid squadId, Guid? studentId, WorkActivitySource source, WorkActivityKind kind, string externalId, string title,
        string? url, string? actor, DateTime occurredUtc, DateTime createdUtc)
    {
        if (string.IsNullOrWhiteSpace(externalId)) throw new ArgumentException("The external id is required.", nameof(externalId));
        SquadId = squadId;
        StudentId = studentId;
        Source = source;
        Kind = kind;
        ExternalId = Cut(externalId.Trim(), ExternalIdMaxLength)!;
        Title = Cut(string.IsNullOrWhiteSpace(title) ? kind.ToString() : title.Trim(), TitleMaxLength)!;
        Url = Cut(url?.Trim(), UrlMaxLength);
        Actor = Cut(actor?.Trim(), ActorMaxLength);
        OccurredUtc = occurredUtc;
        CreatedUtc = createdUtc;
    }

    public Guid SquadId { get; private set; }
    public Guid? StudentId { get; private set; }
    public WorkActivitySource Source { get; private set; }
    public WorkActivityKind Kind { get; private set; }

    /// <summary>The commit SHA, pull request number, Figma version or comment id.</summary>
    public string ExternalId { get; private set; } = "";
    public string Title { get; private set; } = "";
    public string? Url { get; private set; }

    /// <summary>The GitHub login or Figma handle that did it.</summary>
    public string? Actor { get; private set; }
    public DateTime OccurredUtc { get; private set; }
    public DateTime CreatedUtc { get; private set; }
    public int XpAwarded { get; private set; }

    public void RecordXp(int points) => XpAwarded = Math.Max(points, 0);

    private static string? Cut(string? text, int max) =>
        string.IsNullOrEmpty(text) ? null : text.Length > max ? text[..max] : text;
}
