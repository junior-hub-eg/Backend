using JuniorHub.Domain.Common;
using JuniorHub.Domain.Enums;

namespace JuniorHub.Domain.Teaching;

/// <summary>Work a teacher gives a class with a due date (23 Oct 2026). Students answer in text; the teacher grades.</summary>
public sealed class Assignment : Entity
{
    private Assignment() { }

    public Assignment(Guid classId, Guid teacherId, SchoolSubject subject, string title, string? instructions,
        DateTime openUtc, DateTime dueUtc, int maxPoints, DateTime createdUtc)
    {
        if (string.IsNullOrWhiteSpace(title)) throw new ArgumentException("Title is required.", nameof(title));
        if (maxPoints < 1) throw new ArgumentOutOfRangeException(nameof(maxPoints));
        if (dueUtc <= openUtc) throw new DomainException("DUE_BEFORE_OPEN", "The due date must be after the open date.");
        ClassId = classId;
        TeacherId = teacherId;
        Subject = subject;
        Title = title.Trim();
        Instructions = string.IsNullOrWhiteSpace(instructions) ? null : instructions.Trim();
        OpenUtc = openUtc;
        DueUtc = dueUtc;
        MaxPoints = maxPoints;
        CreatedUtc = createdUtc;
    }

    public Guid ClassId { get; private set; }
    public Guid TeacherId { get; private set; }
    public SchoolSubject Subject { get; private set; }
    public string Title { get; private set; } = "";
    public string? Instructions { get; private set; }
    public DateTime OpenUtc { get; private set; }
    public DateTime DueUtc { get; private set; }
    public int MaxPoints { get; private set; }
    public DateTime CreatedUtc { get; private set; }

    public void ChangeDue(DateTime dueUtc)
    {
        if (dueUtc <= OpenUtc) throw new DomainException("DUE_BEFORE_OPEN", "The due date must be after the open date.");
        DueUtc = dueUtc;
    }
}
