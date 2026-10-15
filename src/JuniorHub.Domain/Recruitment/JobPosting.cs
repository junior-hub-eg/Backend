using JuniorHub.Domain.Common;
using JuniorHub.Domain.Enums;
using JuniorHub.Domain.Tracks;

namespace JuniorHub.Domain.Recruitment;

/// <summary>A practice job listing with a fictional company. Always a simulation (BR-12).</summary>
public sealed class JobPosting : Entity
{
    public required string CompanyName { get; set; }
    public required string Role { get; set; }
    public Guid TrackId { get; set; }
    public Track Track { get; private set; } = null!;
    public JobLevel Level { get; set; }
    public required string Skills { get; set; }
    public required string Description { get; set; }

    /// <summary>Always true (BR-12). Has no setter so it cannot be changed.</summary>
    public bool IsSimulation { get; private set; } = true;
    public int SortOrder { get; set; }

    public ICollection<RecruitmentQuestion> Questions { get; } = new List<RecruitmentQuestion>();
}
