using JuniorHub.Application.Discovery;
using JuniorHub.Domain.Activity;
using JuniorHub.Domain.Discovery;
using JuniorHub.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace JuniorHub.Infrastructure.Persistence.Repositories;

internal sealed class DiscoveryRepository(JuniorHubDbContext db) : IDiscoveryRepository
{
    public Task<DiscoveryInterview?> GetAsync(Guid interviewId, Guid studentId, CancellationToken cancellationToken) =>
        WithChildren().SingleOrDefaultAsync(i => i.Id == interviewId && i.StudentId == studentId, cancellationToken);

    public Task<DiscoveryInterview?> GetInProgressAsync(Guid studentId, CancellationToken cancellationToken) =>
        WithChildren()
            .Where(i => i.StudentId == studentId && i.Status == InterviewStatus.InProgress)
            .OrderByDescending(i => i.StartedUtc)
            .FirstOrDefaultAsync(cancellationToken);

    public Task<DiscoveryInterview?> GetLatestCompletedAsync(Guid studentId, CancellationToken cancellationToken) =>
        WithChildren()
            .Where(i => i.StudentId == studentId && i.Status == InterviewStatus.Completed)
            .OrderByDescending(i => i.CompletedUtc)
            .FirstOrDefaultAsync(cancellationToken);

    public void Add(DiscoveryInterview interview) => db.DiscoveryInterviews.Add(interview);

    public void AddActivity(ActivityEvent activity) => db.ActivityEvents.Add(activity);

    public async Task<IReadOnlyList<TrackInfo>> GetTracksAsync(CancellationToken cancellationToken) =>
        await db.Tracks.AsNoTracking().OrderBy(t => t.SortOrder)
            .Select(t => new TrackInfo(t.Id, t.Code, t.Name, t.DiscoveryProfile))
            .ToListAsync(cancellationToken);

    private IQueryable<DiscoveryInterview> WithChildren() =>
        db.DiscoveryInterviews.Include(i => i.Answers).Include(i => i.Recommendations).AsSplitQuery();
}
