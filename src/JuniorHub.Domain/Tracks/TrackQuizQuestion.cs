using JuniorHub.Domain.Common;

namespace JuniorHub.Domain.Tracks;

/// <summary>A question of a track quiz (3 per track).</summary>
public sealed class TrackQuizQuestion : Entity
{
    public Guid TrackId { get; set; }
    public required string Prompt { get; set; }

    /// <summary>2 to 4 options.</summary>
    public required List<string> Options { get; set; }

    /// <summary>Never sent to the browser before submission (DR-11).</summary>
    public int CorrectOptionIndex { get; set; }
    public required string Explanation { get; set; }
    public int SortOrder { get; set; }
}
