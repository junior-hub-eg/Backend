using JuniorHub.Domain.Common;
using JuniorHub.Domain.Enums;

namespace JuniorHub.Domain.Tracks;

/// <summary>
/// A track a student is learning or has learned. Rows are never deleted, so they form the history.
/// A student may learn several tracks at the same time (decision of 16 Oct 2026, replacing BR-08 and DR-02):
/// each track is Active at most once per student. <see cref="People.Student.ActiveTrackId"/> is the one in focus.
/// </summary>
public sealed class StudentTrack : Entity
{
    private StudentTrack() { }

    /// <param name="level">From the latest interview's recommendation for this track; Beginner when chosen without one.</param>
    public StudentTrack(Guid studentId, Guid trackId, TrackChoiceSource source, TrackLevel level, DateTime selectedUtc)
    {
        StudentId = studentId;
        TrackId = trackId;
        Source = source;
        Level = level;
        Status = StudentTrackStatus.Active;
        SelectedUtc = selectedUtc;
    }

    public Guid StudentId { get; private set; }
    public Guid TrackId { get; private set; }
    public Track Track { get; private set; } = null!;
    public StudentTrackStatus Status { get; private set; }
    public TrackChoiceSource Source { get; private set; }

    /// <summary>Where the student starts in this track's lessons (see <see cref="Learning.LessonPath"/>).</summary>
    public TrackLevel Level { get; private set; }
    public DateTime SelectedUtc { get; private set; }
    public DateTime? EndedUtc { get; private set; }

    /// <summary>The placement test found the student's level in this track.</summary>
    public void SetPlacementLevel(TrackLevel level)
    {
        Level = level;
        Source = TrackChoiceSource.PlacementTest;
    }

    /// <summary>The next level after a completed project (decision of 21 Oct 2026); Advanced stays Advanced.</summary>
    public TrackLevel LevelUp()
    {
        if (Level < TrackLevel.Advanced) Level++;
        return Level;
    }

    public void End(DateTime nowUtc)
    {
        if (Status == StudentTrackStatus.Inactive) throw new DomainException("TRACK_NOT_ACTIVE", "This track is not the active one.");
        Status = StudentTrackStatus.Inactive;
        EndedUtc = nowUtc;
    }
}
