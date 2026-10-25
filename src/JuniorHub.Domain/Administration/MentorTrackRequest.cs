using JuniorHub.Domain.Common;

namespace JuniorHub.Domain.Administration;

/// <summary>A mentor's request to add or switch to a track, pending admin review.</summary>
public sealed class MentorTrackRequest : Entity
{
    private MentorTrackRequest() { }
    public MentorTrackRequest(Guid mentorId, Guid trackId, string? reason, DateTime createdUtc)
    {
        MentorId = mentorId; TrackId = trackId; Reason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim(); CreatedUtc = createdUtc; Status = "Pending";
    }
    public Guid MentorId { get; private set; }
    public Guid TrackId { get; private set; }
    public string? Reason { get; private set; }
    public string Status { get; private set; } = "Pending";
    public DateTime CreatedUtc { get; private set; }
    public Guid? ReviewedBy { get; private set; }
    public DateTime? ReviewedUtc { get; private set; }
    public string? ReviewNote { get; private set; }
    public void Review(Guid adminId, bool approve, string? note, DateTime nowUtc)
    {
        if (Status != "Pending") throw new InvalidOperationException("This request has already been reviewed.");
        Status = approve ? "Approved" : "Rejected"; ReviewedBy = adminId; ReviewedUtc = nowUtc; ReviewNote = string.IsNullOrWhiteSpace(note) ? null : note.Trim();
    }
}
