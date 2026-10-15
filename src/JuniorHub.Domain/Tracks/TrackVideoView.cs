using JuniorHub.Domain.Common;

namespace JuniorHub.Domain.Tracks;

/// <summary>How much of a track video a student watched. One per student and video.</summary>
public sealed class TrackVideoView : Entity
{
    private TrackVideoView() { }

    public TrackVideoView(Guid studentId, Guid trackVideoId)
    {
        StudentId = studentId;
        TrackVideoId = trackVideoId;
    }

    public Guid StudentId { get; private set; }
    public Guid TrackVideoId { get; private set; }
    public TrackVideo TrackVideo { get; private set; } = null!;

    /// <summary>Highest percentage reached, 0–100.</summary>
    public int WatchedPercent { get; private set; }
    public DateTime? CompletedUtc { get; private set; }

    public bool IsCompleted => CompletedUtc is not null;

    /// <summary>FR-TRK-03. Returns true only the first time the video reaches 90%.</summary>
    public bool RecordProgress(int percent, DateTime nowUtc)
    {
        if (percent is < 0 or > 100) throw new ArgumentOutOfRangeException(nameof(percent), "Percent must be 0 to 100.");
        WatchedPercent = Math.Max(WatchedPercent, percent);
        if (IsCompleted || WatchedPercent < BusinessRules.VideoCompletedPercent) return false;
        CompletedUtc = nowUtc;
        return true;
    }
}
