using JuniorHub.Domain.Common;
using JuniorHub.Domain.Enums;

namespace JuniorHub.Domain.Tracks;

/// <summary>
/// A student who already learns a track asks to change to another one (26 Oct 2026): the admin approves it (the track
/// starts and goes in focus) or rejects it. One pending request per student; a new one replaces it.
/// </summary>
public sealed class TrackChangeRequest : Entity
{
    private TrackChangeRequest() { }

    /// <param name="level">The placement test's level when the request came from it; otherwise the student's usual level.</param>
    public TrackChangeRequest(Guid studentId, Guid? currentTrackId, Guid requestedTrackId, TrackLevel? level, DateTime createdUtc)
    {
        StudentId = studentId;
        CurrentTrackId = currentTrackId;
        RequestedTrackId = requestedTrackId;
        Level = level;
        CreatedUtc = createdUtc;
    }

    public Guid StudentId { get; private set; }
    /// <summary>The track in focus when the student asked.</summary>
    public Guid? CurrentTrackId { get; private set; }
    public Guid RequestedTrackId { get; private set; }
    public TrackLevel? Level { get; private set; }
    public RequestStatus Status { get; private set; } = RequestStatus.Pending;
    public DateTime CreatedUtc { get; private set; }
    public DateTime? DecidedUtc { get; private set; }
    /// <summary>The admin's reason when rejecting.</summary>
    public string? Reason { get; private set; }

    public bool IsPending => Status == RequestStatus.Pending;

    public void Approve(DateTime nowUtc) => Decide(RequestStatus.Approved, null, nowUtc);

    public void Reject(string? reason, DateTime nowUtc) => Decide(RequestStatus.Rejected, reason, nowUtc);

    /// <summary>The student asked for another track, or got this one another way.</summary>
    public void Replace(DateTime nowUtc) => Decide(RequestStatus.Rejected, "Replaced by a newer request", nowUtc);

    private void Decide(RequestStatus status, string? reason, DateTime nowUtc)
    {
        if (!IsPending) throw new DomainException("REQUEST_ALREADY_DECIDED", "This request was already decided.");
        Status = status;
        Reason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim();
        DecidedUtc = nowUtc;
    }
}
