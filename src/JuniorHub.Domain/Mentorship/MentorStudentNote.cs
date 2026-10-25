using JuniorHub.Domain.Common;

namespace JuniorHub.Domain.Mentorship;

/// <summary>
/// The mentor's note on a student, outside a sprint review (design M5 "Notes" and "Write review", 26 Oct 2026); shared
/// ones are sent to the student.
/// </summary>
public sealed class MentorStudentNote : Entity
{
    public const int TextMaxLength = 2000;

    private MentorStudentNote() { }

    public MentorStudentNote(Guid mentorId, Guid studentId, string text, bool isShared, DateTime createdUtc)
    {
        text = text?.Trim() ?? "";
        if (text.Length is 0 or > TextMaxLength) throw new DomainException("TEXT_REQUIRED", $"Write a note of 1 to {TextMaxLength} characters.");
        MentorId = mentorId;
        StudentId = studentId;
        Text = text;
        IsShared = isShared;
        CreatedUtc = createdUtc;
    }

    public Guid MentorId { get; private set; }
    public Guid StudentId { get; private set; }
    public string Text { get; private set; } = "";
    public bool IsShared { get; private set; }
    public DateTime CreatedUtc { get; private set; }
}
