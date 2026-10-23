using JuniorHub.Domain.Common;
using JuniorHub.Domain.Enums;

namespace JuniorHub.Domain.Teaching;

/// <summary>
/// A student's place in a class, other than by their school record: a join request with the code (Pending, then Active),
/// or a removal (Removed), which also takes a school student out of their class.
/// </summary>
public sealed class ClassMembership : Entity
{
    private ClassMembership() { }

    public ClassMembership(Guid classId, Guid studentId, ClassMembershipStatus status, DateTime nowUtc)
    {
        ClassId = classId;
        StudentId = studentId;
        Status = status;
        RequestedUtc = nowUtc;
        if (status != ClassMembershipStatus.Pending) DecidedUtc = nowUtc;
    }

    public Guid ClassId { get; private set; }
    public Guid StudentId { get; private set; }
    public ClassMembershipStatus Status { get; private set; }
    public DateTime RequestedUtc { get; private set; }
    public DateTime? DecidedUtc { get; private set; }

    public void Accept(DateTime nowUtc)
    {
        if (Status != ClassMembershipStatus.Pending) throw new DomainException("NOT_A_REQUEST", "This student is not asking to join.");
        Status = ClassMembershipStatus.Active;
        DecidedUtc = nowUtc;
    }

    public void Remove(DateTime nowUtc)
    {
        Status = ClassMembershipStatus.Removed;
        DecidedUtc = nowUtc;
    }

    /// <summary>A student who was removed or declined asks again.</summary>
    public void AskAgain(bool autoAccept, DateTime nowUtc)
    {
        Status = autoAccept ? ClassMembershipStatus.Active : ClassMembershipStatus.Pending;
        RequestedUtc = nowUtc;
        DecidedUtc = autoAccept ? nowUtc : null;
    }
}
