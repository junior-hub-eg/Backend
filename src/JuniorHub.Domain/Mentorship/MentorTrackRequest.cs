using JuniorHub.Domain.Common;
using JuniorHub.Domain.Enums;

namespace JuniorHub.Domain.Mentorship;

/// <summary>A mentor asks to teach another track (review notes of 25 Oct 2026); the admin approves or rejects it.</summary>
public sealed class MentorTrackRequest : Entity
{
    private MentorTrackRequest() { }

    public MentorTrackRequest(Guid mentorId, Guid trackId, string? note, DateTime createdUtc)
    {
        MentorId = mentorId;
        TrackId = trackId;
        Note = string.IsNullOrWhiteSpace(note) ? null : note.Trim();
        CreatedUtc = createdUtc;
    }

    public Guid MentorId { get; private set; }
    public Guid TrackId { get; private set; }
    /// <summary>Why the mentor can teach it, for example their experience.</summary>
    public string? Note { get; private set; }
    public RequestStatus Status { get; private set; } = RequestStatus.Pending;
    public DateTime CreatedUtc { get; private set; }
    public DateTime? DecidedUtc { get; private set; }
    public string? Reason { get; private set; }

    public bool IsPending => Status == RequestStatus.Pending;

    public void Approve(DateTime nowUtc) => Decide(RequestStatus.Approved, null, nowUtc);

    public void Reject(string? reason, DateTime nowUtc) => Decide(RequestStatus.Rejected, reason, nowUtc);

    private void Decide(RequestStatus status, string? reason, DateTime nowUtc)
    {
        if (!IsPending) throw new DomainException("REQUEST_ALREADY_DECIDED", "This request was already decided.");
        Status = status;
        Reason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim();
        DecidedUtc = nowUtc;
    }
}
