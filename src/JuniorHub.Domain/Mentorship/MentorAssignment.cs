using JuniorHub.Domain.Common;

namespace JuniorHub.Domain.Mentorship;

/// <summary>
/// A period during which a mentor guides a student. At most one open assignment per student
/// (BR-10, DR-03); ended ones are kept as history.
/// </summary>
public sealed class MentorAssignment : Entity
{
    private MentorAssignment() { }

    public MentorAssignment(Guid studentId, Guid mentorId, DateTime startedUtc)
    {
        StudentId = studentId;
        MentorId = mentorId;
        StartedUtc = startedUtc;
    }

    public Guid StudentId { get; private set; }
    public Guid MentorId { get; private set; }
    public Mentor Mentor { get; private set; } = null!;
    public DateTime StartedUtc { get; private set; }
    public DateTime? EndedUtc { get; private set; }

    public bool IsCurrent => EndedUtc is null;

    public void End(DateTime nowUtc)
    {
        if (!IsCurrent) throw new DomainException("ASSIGNMENT_ENDED", "This mentor assignment has already ended.");
        EndedUtc = nowUtc;
    }
}
