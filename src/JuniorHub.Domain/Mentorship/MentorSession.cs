using JuniorHub.Domain.Common;
using JuniorHub.Domain.Enums;

namespace JuniorHub.Domain.Mentorship;

/// <summary>
/// A session a student booked with a mentor at one of the mentor's weekly times (decision of 21 Oct 2026). A 1:1 session
/// takes the whole time; a group session shares it with up to <see cref="GroupCapacity"/> students.
/// </summary>
public sealed class MentorSession : Entity
{
    public const int GroupCapacity = 5;
    public const int DurationMinutes = 45;

    private MentorSession() { }

    public MentorSession(Guid mentorId, Guid studentId, MentorSessionType type, DateTime startsUtc, DateTime createdUtc)
    {
        MentorId = mentorId;
        StudentId = studentId;
        Type = type;
        StartsUtc = startsUtc;
        CreatedUtc = createdUtc;
    }

    public Guid MentorId { get; private set; }
    public Mentor Mentor { get; private set; } = null!;
    public Guid StudentId { get; private set; }
    public MentorSessionType Type { get; private set; }
    public DateTime StartsUtc { get; private set; }
    public DateTime CreatedUtc { get; private set; }
    public DateTime? CancelledUtc { get; private set; }

    // Mentor-authored session details (mentor-dashboard, 24 Oct 2026)
    public string? Topic { get; private set; }
    public string? Agenda { get; private set; }
    public string? MeetingLink { get; private set; }
    public string? MentorNotes { get; private set; }
    public string? FollowUpPoints { get; private set; }
    public string? LearningGoals { get; private set; }

    /// <summary>Mentor explicitly marked the student as a no-show after the session time passed.</summary>
    public bool IsNoShow { get; private set; }

    public bool IsBooked => CancelledUtc is null;

    /// <summary>Computed status from timestamps and cancellation flag.</summary>
    public MentorSessionStatus GetStatus(DateTime nowUtc)
    {
        if (CancelledUtc is not null) return MentorSessionStatus.Cancelled;
        if (nowUtc < StartsUtc) return MentorSessionStatus.Upcoming;
        if (IsNoShow) return MentorSessionStatus.NoShow;
        return MentorSessionStatus.Completed;
    }

    /// <summary>The mentor moves an upcoming session to another time (design M6 "Move session", 26 Oct 2026).</summary>
    public void Reschedule(DateTime startsUtc, DateTime nowUtc)
    {
        if (!IsBooked) throw new DomainException("SESSION_CANCELLED", "This session is cancelled.");
        if (nowUtc >= StartsUtc) throw new DomainException("SESSION_STARTED", "Only a session that has not started can move.");
        if (startsUtc <= nowUtc) throw new DomainException("TIME_IN_PAST", "Pick a time in the future.");
        StartsUtc = startsUtc;
    }

    public void Cancel(DateTime nowUtc)
    {
        if (!IsBooked) throw new DomainException("SESSION_CANCELLED", "This session is already cancelled.");
        CancelledUtc = nowUtc;
    }

    /// <summary>The mentor updates session details: agenda, notes and links.</summary>
    public void UpdateDetails(string? topic, string? agenda, string? meetingLink, string? mentorNotes, string? followUpPoints, string? learningGoals)
    {
        Topic = topic?.Trim();
        Agenda = agenda?.Trim();
        MeetingLink = meetingLink?.Trim();
        MentorNotes = mentorNotes?.Trim();
        FollowUpPoints = followUpPoints?.Trim();
        LearningGoals = learningGoals?.Trim();
    }

    /// <summary>Marks the student as a no-show. Only valid after the session has passed.</summary>
    public void MarkNoShow(DateTime nowUtc)
    {
        if (!IsBooked) throw new DomainException("SESSION_CANCELLED", "This session is cancelled.");
        if (nowUtc < StartsUtc) throw new DomainException("SESSION_NOT_STARTED", "The session has not started yet.");
        IsNoShow = true;
    }

    /// <summary>Undoes a no-show: the past session counts as completed again (the mentor's "Mark Completed").</summary>
    public void ClearNoShow() => IsNoShow = false;
}
