using JuniorHub.Application.Mentorship;
using JuniorHub.Domain.Activity;
using JuniorHub.Domain.Mentorship;
using Microsoft.EntityFrameworkCore;

namespace JuniorHub.Infrastructure.Persistence.Repositories;

internal sealed class MentorshipRepository(JuniorHubDbContext db) : IMentorshipRepository
{
    public async Task<IReadOnlyList<MentorInfo>> GetMentorsAsync(Guid? trackId, CancellationToken cancellationToken) =>
        await Mentors().Where(m => m.IsActive && (trackId == null || m.TrackId == trackId))
            .OrderByDescending(m => m.Rating).ThenBy(m => m.FullName)
            .Select(ToInfo)
            .ToListAsync(cancellationToken);

    public Task<MentorInfo?> GetMentorAsync(Guid mentorId, CancellationToken cancellationToken) =>
        Mentors().Where(m => m.Id == mentorId).Select(ToInfo).SingleOrDefaultAsync(cancellationToken);

    public Task<int> CountCurrentStudentsAsync(Guid mentorId, CancellationToken cancellationToken) =>
        db.MentorAssignments.CountAsync(a => a.MentorId == mentorId && a.EndedUtc == null, cancellationToken);

    public async Task<IReadOnlyList<MentorAssignment>> GetAssignmentsAsync(Guid studentId, CancellationToken cancellationToken) =>
        await db.MentorAssignments.Where(a => a.StudentId == studentId).OrderByDescending(a => a.StartedUtc).ToListAsync(cancellationToken);

    public async Task<Guid?> GetTrackIdAsync(string code, CancellationToken cancellationToken)
    {
        var normalized = code.Trim().ToUpperInvariant();
        return await db.Tracks.AsNoTracking().Where(t => t.Code == normalized).Select(t => (Guid?)t.Id).SingleOrDefaultAsync(cancellationToken);
    }

    public void Add(MentorAssignment assignment) => db.MentorAssignments.Add(assignment);
    public void Add(ActivityEvent activity) => db.ActivityEvents.Add(activity);

    private IQueryable<Mentor> Mentors() => db.Mentors.AsNoTracking();

    private static readonly System.Linq.Expressions.Expression<Func<Mentor, MentorInfo>> ToInfo = m => new MentorInfo(
        m.Id, m.FullName, m.Title, m.Track.Code, m.PhotoUrl, m.YearsOfExperience, m.Rating, m.Languages, m.Availability, m.Bio, m.Skills);
}
