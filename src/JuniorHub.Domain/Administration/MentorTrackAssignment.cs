using JuniorHub.Domain.Common;

namespace JuniorHub.Domain.Administration;

/// <summary>Additional track assigned to a mentor after admin approval. Mentor.TrackId remains the legacy primary track.</summary>
public sealed class MentorTrackAssignment : Entity
{
    private MentorTrackAssignment() { }
    public MentorTrackAssignment(Guid mentorId, Guid trackId, DateTime assignedUtc)
    { MentorId = mentorId; TrackId = trackId; AssignedUtc = assignedUtc; }
    public Guid MentorId { get; private set; }
    public Guid TrackId { get; private set; }
    public DateTime AssignedUtc { get; private set; }
}
