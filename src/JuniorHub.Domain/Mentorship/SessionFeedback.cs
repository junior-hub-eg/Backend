using JuniorHub.Domain.Common;

namespace JuniorHub.Domain.Mentorship;

/// <summary>
/// A student's rating and review for a completed mentorship session (mentor-dashboard, 24 Oct 2026).
/// </summary>
public sealed class SessionFeedback : Entity
{
    private SessionFeedback() { }

    public SessionFeedback(Guid sessionId, Guid studentId, Guid mentorId, int rating, string? comment, DateTime createdUtc)
    {
        if (rating is < 1 or > 5) throw new ArgumentOutOfRangeException(nameof(rating), "Rating must be between 1 and 5.");
        SessionId = sessionId;
        StudentId = studentId;
        MentorId = mentorId;
        Rating = rating;
        Comment = comment?.Trim() ?? "";
        CreatedUtc = createdUtc;
    }

    public Guid SessionId { get; private set; }
    public Guid StudentId { get; private set; }
    public Guid MentorId { get; private set; }
    public int Rating { get; private set; }
    public string Comment { get; private set; } = "";
    public DateTime CreatedUtc { get; private set; }
}
