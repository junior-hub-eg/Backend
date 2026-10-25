using JuniorHub.Application.Mentorship;
using JuniorHub.Domain.Activity;
using JuniorHub.Domain.Enums;
using JuniorHub.Domain.Mentorship;
using Microsoft.EntityFrameworkCore;

namespace JuniorHub.Infrastructure.Persistence.Repositories;

internal sealed class MentorshipRepository(JuniorHubDbContext db) : IMentorshipRepository
{
    public async Task<IReadOnlyList<MentorInfo>> GetMentorsAsync(IReadOnlyCollection<Guid>? trackIds, CancellationToken cancellationToken) =>
        await Mentors().Where(m => m.IsActive && (trackIds == null || trackIds.Contains(m.TrackId)))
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

    public async Task<IReadOnlyList<MentorSession>> GetMentorSessionsAsync(Guid mentorId, DateTime fromUtc, DateTime toUtc, CancellationToken cancellationToken) =>
        await db.MentorSessions.AsNoTracking()
            .Where(s => s.MentorId == mentorId && s.CancelledUtc == null && s.StartsUtc >= fromUtc && s.StartsUtc < toUtc)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<MentorSession>> GetStudentSessionsAsync(Guid studentId, DateTime fromUtc, CancellationToken cancellationToken) =>
        await db.MentorSessions.AsNoTracking().Include(s => s.Mentor).ThenInclude(m => m.Track)
            .Where(s => s.StudentId == studentId && s.CancelledUtc == null && s.StartsUtc >= fromUtc)
            .OrderBy(s => s.StartsUtc)
            .ToListAsync(cancellationToken);

    public Task<MentorSession?> GetStudentSessionAsync(Guid sessionId, Guid studentId, CancellationToken cancellationToken) =>
        db.MentorSessions.Include(s => s.Mentor).ThenInclude(m => m.Track).SingleOrDefaultAsync(s => s.Id == sessionId && s.StudentId == studentId, cancellationToken);

    public async Task<IReadOnlyList<MentorChangeRequest>> GetPendingChangeRequestsAsync(Guid? studentId, CancellationToken cancellationToken) =>
        await db.MentorChangeRequests.AsNoTracking()
            .Where(r => r.Status == RequestStatus.Pending && (studentId == null || r.StudentId == studentId))
            .OrderBy(r => r.CreatedUtc)
            .ToListAsync(cancellationToken);

    public Task<MentorChangeRequest?> FindChangeRequestAsync(Guid requestId, CancellationToken cancellationToken) =>
        db.MentorChangeRequests.SingleOrDefaultAsync(r => r.Id == requestId, cancellationToken);

    public void Add(MentorChangeRequest request) => db.MentorChangeRequests.Add(request);
    public void Add(MentorAssignment assignment) => db.MentorAssignments.Add(assignment);
    public void Add(MentorSession session) => db.MentorSessions.Add(session);
    public void Add(ActivityEvent activity) => db.ActivityEvents.Add(activity);

    private IQueryable<Mentor> Mentors() => db.Mentors.AsNoTracking();

    private static readonly System.Linq.Expressions.Expression<Func<Mentor, MentorInfo>> ToInfo = m => new MentorInfo(
        m.Id, m.FullName, m.Title, m.TrackId, m.Track.Code, m.PhotoUrl, m.YearsOfExperience, m.Rating, m.Languages, m.Availability, m.Bio, m.Skills);
}
