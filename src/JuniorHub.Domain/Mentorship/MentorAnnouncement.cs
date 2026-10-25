using JuniorHub.Domain.Common;

namespace JuniorHub.Domain.Mentorship;

/// <summary>
/// A mentor writes to some of their squads and to their mentees (design M7, 26 Oct 2026): sent now, scheduled, or kept as
/// a draft. Each recipient gets a notification when it is sent; the read share comes from those notifications.
/// </summary>
public sealed class MentorAnnouncement : Entity
{
    public const int TitleMaxLength = 120;
    public const int BodyMaxLength = 1000;
    public const int LinkMaxLength = 500;

    private MentorAnnouncement() { }

    public MentorAnnouncement(Guid mentorId, DateTime createdUtc)
    {
        MentorId = mentorId;
        CreatedUtc = createdUtc;
        UpdatedUtc = createdUtc;
    }

    public Guid MentorId { get; private set; }
    public string Title { get; private set; } = "";
    public string Body { get; private set; } = "";
    public string? Link { get; private set; }
    /// <summary>en or ar: the language the mentor wrote in.</summary>
    public string Language { get; private set; } = "en";
    /// <summary>Comma separated squad ids.</summary>
    public string SquadIds { get; private set; } = "";
    public bool IncludeMentees { get; private set; }
    public DateTime? SendAtUtc { get; private set; }
    public DateTime? SentUtc { get; private set; }
    public int RecipientCount { get; private set; }
    public DateTime CreatedUtc { get; private set; }
    public DateTime UpdatedUtc { get; private set; }

    public bool IsSent => SentUtc is not null;
    public bool IsDraft => SentUtc is null && SendAtUtc is null;

    public IReadOnlyList<Guid> Squads => SquadIds.Split(',', StringSplitOptions.RemoveEmptyEntries).Select(Guid.Parse).ToList();

    /// <summary>Saves the text and audience; <paramref name="sendAtUtc"/> schedules it, null keeps it a draft.</summary>
    public void Edit(string title, string body, string? link, string language, IEnumerable<Guid> squads, bool includeMentees, DateTime? sendAtUtc, DateTime nowUtc)
    {
        if (IsSent) throw new DomainException("ANNOUNCEMENT_SENT", "This announcement was already sent.");
        title = title?.Trim() ?? "";
        body = body?.Trim() ?? "";
        link = string.IsNullOrWhiteSpace(link) ? null : link.Trim();
        if (title.Length is 0 or > TitleMaxLength) throw new DomainException("TITLE_REQUIRED", $"Give it a title of 1 to {TitleMaxLength} characters.");
        if (body.Length is 0 or > BodyMaxLength) throw new DomainException("MESSAGE_REQUIRED", $"Write a message of 1 to {BodyMaxLength} characters.");
        if (link is not null && (link.Length > LinkMaxLength || !Uri.TryCreate(link, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps))
            throw new DomainException("INVALID_LINK", "The link must start with https://.");
        Title = title;
        Body = body;
        Link = link;
        Language = language == "ar" ? "ar" : "en";
        SquadIds = string.Join(',', squads.Distinct());
        IncludeMentees = includeMentees;
        SendAtUtc = sendAtUtc;
        UpdatedUtc = nowUtc;
    }

    public void MarkSent(int recipients, DateTime nowUtc)
    {
        SentUtc ??= nowUtc;
        RecipientCount = recipients;
    }
}
