using JuniorHub.Domain.Common;
using JuniorHub.Domain.Tracks;

namespace JuniorHub.Domain.Learning;

/// <summary>
/// A course of a track, for example HTML or React (decision of 21 Oct 2026). Its lessons are in 3 levels, and the
/// courses of a track open in order (<see cref="CourseUnlock"/>).
/// </summary>
public sealed class Module : Entity
{
    public Guid TrackId { get; set; }
    public Track Track { get; private set; } = null!;
    public required string Title { get; set; }

    /// <summary>One sentence about the course.</summary>
    public string Summary { get; set; } = "";

    /// <summary>Icon name the frontend draws, for example "html".</summary>
    public string IconKey { get; set; } = "";
    public int SortOrder { get; set; }
    public ICollection<Lesson> Lessons { get; } = new List<Lesson>();
}
