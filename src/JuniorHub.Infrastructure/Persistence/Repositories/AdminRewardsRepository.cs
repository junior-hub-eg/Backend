using JuniorHub.Application.Admin;
using JuniorHub.Domain.Enums;
using JuniorHub.Domain.Learning;
using JuniorHub.Domain.People;
using Microsoft.EntityFrameworkCore;

namespace JuniorHub.Infrastructure.Persistence.Repositories;

/// <summary>Rewards & gamification for the admin (26 Oct 2026): badges, XP rules, leaderboards and the XP ledger.</summary>
internal sealed class AdminRewardsRepository(JuniorHubDbContext db) : IAdminRewardsRepository
{
    public async Task<RewardsOverviewDto> GetOverviewAsync(DateTime nowUtc, CancellationToken cancellationToken)
    {
        var ct = cancellationToken;
        var week = nowUtc.AddDays(-7);
        var students = await db.Students.CountAsync(ct);
        return new RewardsOverviewDto(
            await db.XpTransactions.SumAsync(t => (long)t.Points, ct),
            await db.XpTransactions.Where(t => t.CreatedUtc >= week).SumAsync(t => (long)t.Points, ct),
            await db.StudentBadges.CountAsync(ct),
            await db.Badges.CountAsync(b => b.IsActive, ct),
            await db.Badges.CountAsync(ct),
            await db.Students.CountAsync(s => s.TotalXp > 0, ct),
            students == 0 ? 0 : Math.Round((decimal)await db.Students.AverageAsync(s => (double)s.TotalXp, ct), 1));
    }

    public async Task<IReadOnlyList<StudentLeaderDto>> GetStudentLeadersAsync(string? trackCode, int top, CancellationToken cancellationToken)
    {
        var query = db.Students.AsNoTracking();
        if (trackCode is not null)
            query = query.Where(s => db.StudentTracks.Any(t => t.StudentId == s.Id && t.Status == StudentTrackStatus.Active && t.Track.Code == trackCode));

        var rows = await query
            .OrderByDescending(s => s.TotalXp).ThenBy(s => s.User.FullName)
            .Take(top)
            .Select(s => new
            {
                s.Id,
                s.User.FullName,
                s.PhotoUrl,
                s.TotalXp,
                School = s.School == null ? null : s.School.Name,
                Badges = db.StudentBadges.Count(b => b.StudentId == s.Id),
            })
            .ToListAsync(cancellationToken);

        var ids = rows.Select(r => r.Id).ToList();
        var tracks = await db.StudentTracks.AsNoTracking()
            .Where(t => ids.Contains(t.StudentId) && t.Status == StudentTrackStatus.Active)
            .Select(t => new { t.StudentId, t.Track.Name })
            .ToListAsync(cancellationToken);

        return rows.Select((r, i) => new StudentLeaderDto(i + 1, r.Id, r.FullName, r.PhotoUrl, r.TotalXp, r.Badges, r.School,
            tracks.Where(t => t.StudentId == r.Id).Select(t => t.Name).Distinct().ToList())).ToList();
    }

    public async Task<IReadOnlyList<SquadLeaderDto>> GetSquadLeadersAsync(int top, CancellationToken cancellationToken)
    {
        // Sum in memory: a few hundred squads at most, and it keeps the query simple for every provider.
        var members = await db.SquadMembers.AsNoTracking()
            .Where(m => m.LeftUtc == null)
            .Select(m => new { m.SquadId, m.Student.TotalXp })
            .ToListAsync(cancellationToken);
        var squads = await db.Squads.AsNoTracking().Select(s => new { s.Id, s.Name, s.ProjectTitle }).ToListAsync(cancellationToken);

        return squads
            .Select(s =>
            {
                var own = members.Where(m => m.SquadId == s.Id).ToList();
                return new { s.Id, s.Name, s.ProjectTitle, Members = own.Count, Xp = own.Sum(m => m.TotalXp) };
            })
            .Where(s => s.Members > 0)
            .OrderByDescending(s => s.Xp).ThenBy(s => s.Name)
            .Take(top)
            .Select((s, i) => new SquadLeaderDto(i + 1, s.Id, s.Name, s.ProjectTitle, s.Members, s.Xp))
            .ToList();
    }

    public async Task<XpLedgerPageDto> GetLedgerAsync(int page, int pageSize, Guid? studentId, XpReason? reason, CancellationToken cancellationToken)
    {
        var query = db.XpTransactions.AsNoTracking();
        if (studentId is { } sid) query = query.Where(t => t.StudentId == sid);
        if (reason is { } r) query = query.Where(t => t.Reason == r);

        var total = await query.CountAsync(cancellationToken);
        var items = await query
            .OrderByDescending(t => t.CreatedUtc).ThenBy(t => t.Id)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .Join(db.Users, t => t.StudentId, u => u.Id, (t, u) => new XpLedgerEntryDto(t.Id, t.StudentId, u.FullName, t.Reason, t.Points, t.SourceId, t.CreatedUtc))
            .ToListAsync(cancellationToken);
        return new XpLedgerPageDto(items, page, pageSize, total);
    }

    public async Task<IReadOnlyList<AdminBadgeDto>> GetBadgesAsync(Guid? onlyId, CancellationToken cancellationToken)
    {
        var query = db.Badges.AsNoTracking();
        if (onlyId is { } id) query = query.Where(b => b.Id == id);
        return await query
            .OrderByDescending(b => b.IsActive).ThenBy(b => b.Name)
            .Select(b => new AdminBadgeDto(b.Id, b.Code, b.Name, b.Description, b.Type, b.Rarity, b.IconKey, b.XpBonus, b.IsActive, b.CreatedUtc,
                db.StudentBadges.Count(s => s.BadgeId == b.Id)))
            .ToListAsync(cancellationToken);
    }

    public Task<Badge?> FindBadgeAsync(Guid id, CancellationToken cancellationToken) =>
        db.Badges.SingleOrDefaultAsync(b => b.Id == id, cancellationToken);

    public Task<bool> BadgeCodeTakenAsync(string code, Guid? exceptId, CancellationToken cancellationToken) =>
        db.Badges.AnyAsync(b => b.Code == code && b.Id != exceptId, cancellationToken);

    public async Task<bool> BadgeInUseAsync(Guid badgeId, CancellationToken cancellationToken) =>
        await db.StudentBadges.AnyAsync(b => b.BadgeId == badgeId, cancellationToken)
        || await db.LessonLinks.AnyAsync(l => l.BadgeId == badgeId, cancellationToken);

    public Task<Student?> FindStudentAsync(Guid id, CancellationToken cancellationToken) =>
        db.Students.SingleOrDefaultAsync(s => s.Id == id, cancellationToken);

    public Task<bool> HasBadgeAsync(Guid studentId, Guid badgeId, CancellationToken cancellationToken) =>
        db.StudentBadges.AnyAsync(b => b.StudentId == studentId && b.BadgeId == badgeId, cancellationToken);

    public Task<bool> HasXpAsync(Guid studentId, XpReason reason, Guid sourceId, CancellationToken cancellationToken) =>
        db.XpTransactions.AnyAsync(t => t.StudentId == studentId && t.Reason == reason && t.SourceId == sourceId, cancellationToken);

    public async Task<IReadOnlyList<XpRule>> GetXpRulesAsync(CancellationToken cancellationToken) =>
        await db.XpRules.ToListAsync(cancellationToken);

    public void Add(object entity) => db.Add(entity);

    public void Remove(object entity) => db.Remove(entity);
}
