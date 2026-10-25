using JuniorHub.Domain.Common;
using JuniorHub.Domain.Enums;

namespace JuniorHub.Domain.Mentorship;

/// <summary>
/// A student asks to change their mentor in one track (review notes of 25 Oct 2026): the admin approves or rejects it.
/// One pending request per student and track; a new one replaces it.
/// </summary>
public sealed class MentorChangeRequest : Entity
{
    private MentorChangeRequest() { }

    public MentorChangeRequest(Guid studentId, Guid trackId, Guid? currentMentorId, Guid requestedMentorId, DateTime createdUtc)
    {
        StudentId = studentId;
        TrackId = trackId;
        CurrentMentorId = currentMentorId;
        RequestedMentorId = requestedMentorId;
        CreatedUtc = createdUtc;
    }

    public Guid StudentId { get; private set; }
    public Guid TrackId { get; private set; }
    /// <summary>The mentor when the request was sent.</summary>
    public Guid? CurrentMentorId { get; private set; }
    public Guid RequestedMentorId { get; private set; }
    public RequestStatus Status { get; private set; } = RequestStatus.Pending;
    public DateTime CreatedUtc { get; private set; }
    public DateTime? DecidedUtc { get; private set; }
    /// <summary>The admin's reason when rejecting.</summary>
    public string? Reason { get; private set; }

    public bool IsPending => Status == RequestStatus.Pending;

    public void Approve(DateTime nowUtc) => Decide(RequestStatus.Approved, null, nowUtc);

    public void Reject(string? reason, DateTime nowUtc) => Decide(RequestStatus.Rejected, reason, nowUtc);

    /// <summary>The student sent a new request for the same track.</summary>
    public void Replace(DateTime nowUtc) => Decide(RequestStatus.Rejected, "Replaced by a newer request", nowUtc);

    private void Decide(RequestStatus status, string? reason, DateTime nowUtc)
    {
        if (!IsPending) throw new DomainException("REQUEST_ALREADY_DECIDED", "This request was already decided.");
        Status = status;
        Reason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim();
        DecidedUtc = nowUtc;
    }
}
