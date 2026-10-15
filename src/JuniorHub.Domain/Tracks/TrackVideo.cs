using JuniorHub.Domain.Common;

namespace JuniorHub.Domain.Tracks;

/// <summary>A short vertical video introducing a track (1–2 per track).</summary>
public sealed class TrackVideo : Entity
{
    public Guid TrackId { get; set; }
    public Track Track { get; private set; } = null!;
    public required string Title { get; set; }
    public required string FileUrl { get; set; }
    public string? PosterUrl { get; set; }
    public int DurationSeconds { get; set; }
    public int SortOrder { get; set; }
}
