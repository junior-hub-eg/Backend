using JuniorHub.Application.Teachers;
using JuniorHub.Domain.Teaching;
using Microsoft.EntityFrameworkCore;

namespace JuniorHub.Infrastructure.Persistence.Repositories;

internal sealed class TeacherWorkspaceRepository(JuniorHubDbContext db) : ITeacherWorkspaceRepository
{
    public async Task<IReadOnlyList<ClassChannelMessage>> GetChannelMessagesAsync(IReadOnlyCollection<Guid> classIds, int take, CancellationToken cancellationToken) =>
        await db.ClassChannelMessages.AsNoTracking().Where(m => classIds.Contains(m.ClassId))
            .OrderByDescending(m => m.CreatedUtc).Take(take).ToListAsync(cancellationToken);

    public async Task<IReadOnlyDictionary<Guid, string>> GetUserNamesAsync(IReadOnlyCollection<Guid> userIds, CancellationToken cancellationToken) =>
        await db.Users.AsNoTracking().Where(u => userIds.Contains(u.Id)).ToDictionaryAsync(u => u.Id, u => u.FullName, cancellationToken);

    public async Task<IReadOnlyList<TeacherEvent>> GetEventsAsync(Guid teacherId, DateTime fromUtc, DateTime toUtc, CancellationToken cancellationToken) =>
        await db.TeacherEvents.AsNoTracking().Where(e => e.TeacherId == teacherId && e.StartUtc < toUtc && e.EndUtc > fromUtc)
            .OrderBy(e => e.StartUtc).ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<TeacherEvent>> GetStudentEventsAsync(
        IReadOnlyCollection<Guid> classIds, Guid studentId, DateTime fromUtc, DateTime toUtc, CancellationToken cancellationToken) =>
        await db.TeacherEvents.AsNoTracking()
            .Where(e => ((e.ClassId != null && classIds.Contains(e.ClassId.Value)) || e.StudentId == studentId) && e.StartUtc < toUtc && e.EndUtc > fromUtc)
            .OrderBy(e => e.StartUtc).ToListAsync(cancellationToken);

    public Task<TeacherEvent?> FindEventAsync(Guid eventId, CancellationToken cancellationToken) =>
        db.TeacherEvents.SingleOrDefaultAsync(e => e.Id == eventId, cancellationToken);

    public Task<TeacherSettings?> FindSettingsAsync(Guid teacherId, CancellationToken cancellationToken) =>
        db.TeacherSettings.SingleOrDefaultAsync(s => s.Id == teacherId, cancellationToken);

    public Task<TeacherSettings?> FindSettingsBySlugAsync(string slug, CancellationToken cancellationToken) =>
        db.TeacherSettings.AsNoTracking().SingleOrDefaultAsync(s => s.BookingSlug == slug, cancellationToken);

    public Task<bool> SlugTakenAsync(string slug, Guid teacherId, CancellationToken cancellationToken) =>
        db.TeacherSettings.AnyAsync(s => s.BookingSlug == slug && s.Id != teacherId, cancellationToken);

    public async Task<IReadOnlyList<StudentNudge>> GetNudgesAsync(Guid teacherId, DateTime sinceUtc, CancellationToken cancellationToken) =>
        await db.StudentNudges.AsNoTracking().Where(n => n.TeacherId == teacherId && n.CreatedUtc >= sinceUtc)
            .OrderByDescending(n => n.CreatedUtc).ToListAsync(cancellationToken);

    public async Task<IReadOnlyDictionary<Guid, string>> GetParentNamesAsync(IReadOnlyCollection<Guid> studentIds, CancellationToken cancellationToken) =>
        (await db.Parents.AsNoTracking().Where(p => studentIds.Contains(p.StudentId)).Select(p => new { p.StudentId, p.FullName }).ToListAsync(cancellationToken))
            .GroupBy(p => p.StudentId).ToDictionary(g => g.Key, g => g.First().FullName);

    public async Task<IReadOnlyList<GrammarProgress>> GetGrammarProgressAsync(IReadOnlyCollection<Guid> studentIds, CancellationToken cancellationToken) =>
        await db.GrammarProgress.AsNoTracking().Where(p => studentIds.Contains(p.StudentId)).ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<Guid>> GetTeacherIdsAsync(Guid schoolId, int grade, CancellationToken cancellationToken) =>
        (await db.Teachers.AsNoTracking().Where(t => t.SchoolId == schoolId).ToListAsync(cancellationToken))
            .Where(t => t.GradeList().Contains(grade)).Select(t => t.Id).ToList();

    public Task<bool> IsTeacherAsync(Guid userId, CancellationToken cancellationToken) => db.Teachers.AnyAsync(t => t.Id == userId, cancellationToken);

    public void Add(object entity) => db.Add(entity);

    public void Remove(object entity) => db.Remove(entity);
}
