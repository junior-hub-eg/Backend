using JuniorHub.Domain.Activity;
using JuniorHub.Domain.Discovery;

namespace JuniorHub.Application.Discovery;

public interface IDiscoveryRepository
{
    /// <summary>The student's interview with its answers and recommendations, or null (also when it is someone else's).</summary>
    Task<DiscoveryInterview?> GetAsync(Guid interviewId, Guid studentId, CancellationToken cancellationToken);

    Task<DiscoveryInterview?> GetInProgressAsync(Guid studentId, CancellationToken cancellationToken);

    Task<DiscoveryInterview?> GetLatestCompletedAsync(Guid studentId, CancellationToken cancellationToken);

    void Add(DiscoveryInterview interview);

    void AddActivity(ActivityEvent activity);

    /// <summary>The 8 tracks in display order, with the profile the AI service matches interests against.</summary>
    Task<IReadOnlyList<TrackInfo>> GetTracksAsync(CancellationToken cancellationToken);
}

public sealed record TrackInfo(Guid Id, string Code, string Name, string Profile);
