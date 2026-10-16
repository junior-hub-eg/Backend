using JuniorHub.Domain.Common;
using JuniorHub.Domain.Enums;
using JuniorHub.Domain.Tracks;

namespace JuniorHub.Domain.Discovery;

/// <summary>One of the top 3 tracks of a completed interview.</summary>
public sealed class DiscoveryRecommendation : Entity
{
    private DiscoveryRecommendation() { }

    internal DiscoveryRecommendation(
        Guid interviewId, Guid trackId, int rank, int matchPercent, string reason, TrackLevel level, string levelReason)
    {
        InterviewId = interviewId;
        TrackId = trackId;
        Rank = rank;
        MatchPercent = matchPercent;
        Reason = reason.Trim();
        Level = level;
        LevelReason = levelReason.Trim();
    }

    public Guid InterviewId { get; private set; }
    public Guid TrackId { get; private set; }
    public Track Track { get; private set; } = null!;

    /// <summary>1 to 3, once each per interview (DR-06).</summary>
    public int Rank { get; private set; }
    public int MatchPercent { get; private set; }
    public string Reason { get; private set; } = "";

    /// <summary>The student's level in this track, judged from the interview.</summary>
    public TrackLevel Level { get; private set; }

    /// <summary>One line on why, for example "You have built small web pages before".</summary>
    public string LevelReason { get; private set; } = "";
}
