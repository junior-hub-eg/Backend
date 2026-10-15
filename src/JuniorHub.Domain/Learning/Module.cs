using JuniorHub.Domain.Common;
using JuniorHub.Domain.Tracks;

namespace JuniorHub.Domain.Learning;

/// <summary>A group of lessons in a track.</summary>
public sealed class Module : Entity
{
    public Guid TrackId { get; set; }
    public Track Track { get; private set; } = null!;
    public required string Title { get; set; }
    public int SortOrder { get; set; }
    public ICollection<Lesson> Lessons { get; } = new List<Lesson>();
}
