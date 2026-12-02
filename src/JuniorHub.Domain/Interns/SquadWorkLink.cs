using JuniorHub.Domain.Common;
using JuniorHub.Domain.Enums;

namespace JuniorHub.Domain.Interns;

/// <summary>
/// A squad member's link to their work (decisions of 20 and 21 Oct 2026): any number of links of any kind (Figma, a
/// repository, the live site, the API, ...). A member is ready once they shared at least one.
/// </summary>
public sealed class SquadWorkLink : Entity
{
    public const int UrlMaxLength = 500;

    private SquadWorkLink() { }

    public SquadWorkLink(Guid squadId, Guid studentId, WorkLinkKind kind, string url, DateTime nowUtc)
    {
        SquadId = squadId;
        StudentId = studentId;
        Kind = kind;
        Change(url, nowUtc);
    }

    public Guid SquadId { get; private set; }
    public Guid StudentId { get; private set; }
    public WorkLinkKind Kind { get; private set; }
    public string Url { get; private set; } = "";
    public DateTime UpdatedUtc { get; private set; }

    /// <summary>The monitor's last check that the link opens (26 Oct 2026); a changed link is checked again.</summary>
    public LinkCheckStatus CheckStatus { get; private set; }
    public DateTime? CheckedUtc { get; private set; }

    public void Change(string url, DateTime nowUtc)
    {
        if (!IsValid(Kind, url)) throw new DomainException("INVALID_LINK", $"This is not a valid {Kind} link.");
        if (Url != url.Trim()) (CheckStatus, CheckedUtc) = (LinkCheckStatus.Unknown, null);
        Url = url.Trim();
        UpdatedUtc = nowUtc;
    }

    public void RecordCheck(LinkCheckStatus status, DateTime nowUtc) => (CheckStatus, CheckedUtc) = (status, nowUtc);

    public const int AccessNoteMaxLength = 300;

    /// <summary>The member's access to it (2 Dec 2026): a GitHub invite, or the Figma file shared by the admin.</summary>
    public LinkAccess Access { get; private set; }
    public string? AccessNote { get; private set; }
    public DateTime? AccessUpdatedUtc { get; private set; }

    public void SetAccess(LinkAccess access, string? note, DateTime nowUtc)
    {
        note = string.IsNullOrWhiteSpace(note) ? null : note.Trim();
        if (note is { Length: > AccessNoteMaxLength }) note = note[..AccessNoteMaxLength];
        if (Access == access && AccessNote == note) return;
        (Access, AccessNote, AccessUpdatedUtc) = (access, note, nowUtc);
    }

    public const int MaxPerMember = 10;

    /// <summary>The links each role usually shares, suggested first.</summary>
    public static IReadOnlyList<WorkLinkKind> For(SquadRole role) => role switch
    {
        SquadRole.UIUX => [WorkLinkKind.Figma],
        SquadRole.Frontend => [WorkLinkKind.GitHub, WorkLinkKind.LiveSite],
        SquadRole.Backend => [WorkLinkKind.GitHub, WorkLinkKind.Api],
        SquadRole.Testing => [WorkLinkKind.TestReport],
        _ => [WorkLinkKind.GitHub, WorkLinkKind.Demo],
    };

    /// <summary>An https link; Figma and GitHub links must be on figma.com and github.com.</summary>
    public static bool IsValid(WorkLinkKind kind, string? url)
    {
        if (string.IsNullOrWhiteSpace(url) || url.Trim().Length > UrlMaxLength) return false;
        if (!Uri.TryCreate(url.Trim(), UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps) return false;
        var host = uri.Host.ToLowerInvariant();
        return kind switch
        {
            WorkLinkKind.Figma => host == "figma.com" || host.EndsWith(".figma.com", StringComparison.Ordinal),
            WorkLinkKind.GitHub => host == "github.com" || host == "www.github.com",
            _ => true,
        };
    }
}
