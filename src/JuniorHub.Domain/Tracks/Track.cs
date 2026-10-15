using JuniorHub.Domain.Common;

namespace JuniorHub.Domain.Tracks;

/// <summary>One of the eight tracks. Seeded.</summary>
public sealed class Track : Entity
{
    /// <summary>MOBILE, FRONTEND, BACKEND, UIUX, AI, TESTING, DATA or GAMING.</summary>
    public required string Code { get; set; }
    public required string Name { get; set; }
    public required string ShortDescription { get; set; }

    /// <summary>What people in this track do and enjoy. Sent to the AI service to match interests.</summary>
    public required string DiscoveryProfile { get; set; }
    public required string IconKey { get; set; }
    public int SortOrder { get; set; }

    /// <summary>True only for Frontend in the demo.</summary>
    public bool HasLessons { get; set; }

    public ICollection<TrackVideo> Videos { get; } = new List<TrackVideo>();
    public ICollection<TrackQuizQuestion> QuizQuestions { get; } = new List<TrackQuizQuestion>();
}
