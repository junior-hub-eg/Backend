using JuniorHub.Domain.Common;

namespace JuniorHub.Domain.Teaching;

/// <summary>A question a student asks their class's teachers; the first teacher to answer closes it (23 Oct 2026).</summary>
public sealed class StudentQuestion : Entity
{
    private StudentQuestion() { }

    public StudentQuestion(Guid classId, Guid studentId, string text, DateTime nowUtc)
    {
        if (string.IsNullOrWhiteSpace(text)) throw new ArgumentException("The question is required.", nameof(text));
        ClassId = classId;
        StudentId = studentId;
        Text = text.Trim();
        CreatedUtc = nowUtc;
    }

    public Guid ClassId { get; private set; }
    public Guid StudentId { get; private set; }
    public string Text { get; private set; } = "";
    public DateTime CreatedUtc { get; private set; }
    public Guid? AnsweredById { get; private set; }
    public string? Answer { get; private set; }
    public DateTime? AnsweredUtc { get; private set; }

    public void AnswerWith(Guid teacherId, string answer, DateTime nowUtc)
    {
        AnsweredById = teacherId;
        Answer = answer.Trim();
        AnsweredUtc = nowUtc;
    }
}
