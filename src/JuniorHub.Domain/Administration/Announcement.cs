using JuniorHub.Domain.Common;

namespace JuniorHub.Domain.Administration;

/// <summary>An admin-authored announcement visible to signed-in users.</summary>
public sealed class Announcement : Entity
{
    private Announcement() { }

    public Announcement(Guid createdBy, string title, string body, DateTime createdUtc, DateTime? publishFromUtc = null, DateTime? publishUntilUtc = null)
    {
        if (string.IsNullOrWhiteSpace(title)) throw new ArgumentException("Title is required.", nameof(title));
        if (string.IsNullOrWhiteSpace(body)) throw new ArgumentException("Body is required.", nameof(body));
        if (title.Trim().Length > 200) throw new ArgumentOutOfRangeException(nameof(title), "Title cannot exceed 200 characters.");
        if (body.Trim().Length > 10000) throw new ArgumentOutOfRangeException(nameof(body), "Body cannot exceed 10000 characters.");
        if (publishUntilUtc is not null && publishFromUtc is not null && publishUntilUtc <= publishFromUtc)
            throw new ArgumentException("Publish-until must be later than publish-from.");
        CreatedBy = createdBy;
        Title = title.Trim();
        Body = body.Trim();
        CreatedUtc = createdUtc;
        PublishFromUtc = publishFromUtc;
        PublishUntilUtc = publishUntilUtc;
        IsPublished = true;
    }

    public Guid CreatedBy { get; private set; }
    public string Title { get; private set; } = "";
    public string Body { get; private set; } = "";
    public DateTime CreatedUtc { get; private set; }
    public DateTime? PublishFromUtc { get; private set; }
    public DateTime? PublishUntilUtc { get; private set; }
    public bool IsPublished { get; private set; }

    public bool IsVisibleAt(DateTime utcNow) => IsPublished && (PublishFromUtc is null || PublishFromUtc <= utcNow) && (PublishUntilUtc is null || PublishUntilUtc > utcNow);
    public void Update(string title, string body, bool isPublished, DateTime? publishFromUtc, DateTime? publishUntilUtc)
    {
        if (string.IsNullOrWhiteSpace(title) || title.Trim().Length > 200) throw new ArgumentException("Title is required and must be at most 200 characters.", nameof(title));
        if (string.IsNullOrWhiteSpace(body) || body.Trim().Length > 10000) throw new ArgumentException("Body is required and must be at most 10000 characters.", nameof(body));
        if (publishUntilUtc is not null && publishFromUtc is not null && publishUntilUtc <= publishFromUtc) throw new ArgumentException("Publish-until must be later than publish-from.");
        Title = title.Trim(); Body = body.Trim(); IsPublished = isPublished; PublishFromUtc = publishFromUtc; PublishUntilUtc = publishUntilUtc;
    }
}
