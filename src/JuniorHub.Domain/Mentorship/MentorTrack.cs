using JuniorHub.Domain.Common;
using JuniorHub.Domain.Tracks;

namespace JuniorHub.Domain.Mentorship;

/// <summary>
/// Another track a mentor teaches besides their own (review notes of 25 Oct 2026): added when the admin approves the
/// mentor's request. The mentor is listed, matched and booked in it like in their own track.
/// </summary>
public sealed class MentorTrack : Entity
{
    private MentorTrack() { }

    public MentorTrack(Guid mentorId, Guid trackId, DateTime addedUtc)
    {
        MentorId = mentorId;
        TrackId = trackId;
        AddedUtc = addedUtc;
    }

    public Guid MentorId { get; private set; }
    public Guid TrackId { get; private set; }
    public Track Track { get; private set; } = null!;
    public DateTime AddedUtc { get; private set; }
}
