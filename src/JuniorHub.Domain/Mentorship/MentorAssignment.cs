using JuniorHub.Domain.Common;

namespace JuniorHub.Domain.Mentorship;

/// <summary>
/// A period during which a mentor guides a student in one track. At most one open assignment per student and track
/// (decision of 21 Oct 2026, replacing BR-10 and DR-03: a student learning several tracks has a mentor in each);
/// ended ones are kept as history.
/// </summary>
public sealed class MentorAssignment : Entity
{
    private MentorAssignment() { }

    public MentorAssignment(Guid studentId, Guid mentorId, Guid trackId, DateTime startedUtc)
    {
        StudentId = studentId;
        MentorId = mentorId;
        TrackId = trackId;
        StartedUtc = startedUtc;
    }

    public Guid StudentId { get; private set; }
    public Guid MentorId { get; private set; }
    public Mentor Mentor { get; private set; } = null!;

    /// <summary>The mentor's track: the student has one mentor per track they learn.</summary>
    public Guid TrackId { get; private set; }
    public DateTime StartedUtc { get; private set; }
    public DateTime? EndedUtc { get; private set; }

    public bool IsCurrent => EndedUtc is null;

    public void End(DateTime nowUtc)
    {
        if (!IsCurrent) throw new DomainException("ASSIGNMENT_ENDED", "This mentor assignment has already ended.");
        EndedUtc = nowUtc;
    }
}
