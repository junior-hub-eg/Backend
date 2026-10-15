using JuniorHub.Domain.Common;
using JuniorHub.Domain.Enums;
using JuniorHub.Domain.People;

namespace JuniorHub.Domain.Activity;

/// <summary>Something a student did, shown in the parent and school views and pushed live.</summary>
public sealed class ActivityEvent : Entity
{
    private ActivityEvent() { }

    public ActivityEvent(Guid studentId, Guid? schoolId, ActivityType type, string text, Guid? relatedId, DateTime createdUtc)
    {
        if (string.IsNullOrWhiteSpace(text)) throw new ArgumentException("Display text is required.", nameof(text));

        StudentId = studentId;
        SchoolId = schoolId;
        Type = type;
        Text = text;
        RelatedId = relatedId;
        CreatedUtc = createdUtc;
    }

    public Guid StudentId { get; private set; }
    public Student Student { get; private set; } = null!;

    /// <summary>Copy of the student's school, for fast school queries. Empty for independent students.</summary>
    public Guid? SchoolId { get; private set; }
    public ActivityType Type { get; private set; }

    /// <summary>Display line, for example "Passed the lesson Functions".</summary>
    public string Text { get; private set; } = "";
    public Guid? RelatedId { get; private set; }
    public DateTime CreatedUtc { get; private set; }
}
