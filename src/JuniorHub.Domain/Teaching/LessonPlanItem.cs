using JuniorHub.Domain.Common;
using JuniorHub.Domain.Enums;

namespace JuniorHub.Domain.Teaching;

/// <summary>A lesson in a class's weekly plan: which lesson in which week (23 Oct 2026).</summary>
public sealed class LessonPlanItem : Entity
{
    private LessonPlanItem() { }

    public LessonPlanItem(Guid classId, Guid teacherId, SchoolSubject subject, DateOnly weekStart, string title, string? notes)
    {
        if (string.IsNullOrWhiteSpace(title)) throw new ArgumentException("Title is required.", nameof(title));
        ClassId = classId;
        TeacherId = teacherId;
        Subject = subject;
        WeekStart = weekStart;
        Title = title.Trim();
        Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim();
    }

    public Guid ClassId { get; private set; }
    public Guid TeacherId { get; private set; }
    public SchoolSubject Subject { get; private set; }

    /// <summary>The first day of the week the lesson is planned for.</summary>
    public DateOnly WeekStart { get; private set; }
    public string Title { get; private set; } = "";
    public string? Notes { get; private set; }
}
