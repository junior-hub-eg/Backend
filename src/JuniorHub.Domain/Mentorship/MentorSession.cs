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

    public bool IsBooked => CancelledUtc is null;

    public void Cancel(DateTime nowUtc)
    {
        if (!IsBooked) throw new DomainException("SESSION_CANCELLED", "This session is already cancelled.");
        CancelledUtc = nowUtc;
    }
}
