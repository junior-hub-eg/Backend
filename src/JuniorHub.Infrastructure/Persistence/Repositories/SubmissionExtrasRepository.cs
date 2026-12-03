using JuniorHub.Application.Interns;
using JuniorHub.Domain.Enums;
using JuniorHub.Domain.Interns;
using JuniorHub.Domain.People;
using Microsoft.EntityFrameworkCore;

namespace JuniorHub.Infrastructure.Persistence.Repositories;

internal sealed class SubmissionExtrasRepository(JuniorHubDbContext db) : ISubmissionExtrasRepository
{
    public void AddPeerReview(PeerReview review) => db.PeerReviews.Add(review);

    public Task<PeerReview?> FindPeerReviewAsync(Guid squadId, Guid reviewerId, Guid revieweeId, CancellationToken cancellationToken) =>
        db.PeerReviews.SingleOrDefaultAsync(r => r.SquadId == squadId && r.ReviewerId == reviewerId && r.RevieweeId == revieweeId, cancellationToken);

    public async Task<IReadOnlyList<PeerReview>> GetPeerReviewsAsync(Guid squadId, CancellationToken cancellationToken) =>
        await db.PeerReviews.AsNoTracking().Where(r => r.SquadId == squadId).ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<SquadPerson>> GetSquadPeopleAsync(Guid squadId, CancellationToken cancellationToken)
    {
        var rows = await (
            from m in db.SquadMembers.AsNoTracking()
            where m.SquadId == squadId
            join sq in db.Squads on m.SquadId equals sq.Id
            // Only the squad's members: someone the admin moved out is not evaluated (3 Dec 2026). When the project is
            // approved every member "leaves" at that moment, so a finished squad keeps those who saw it through.
            where m.LeftUtc == null || (sq.CompletedUtc != null && m.LeftUtc >= sq.CompletedUtc)
            join st in db.Students on m.StudentId equals st.Id
            join u in db.Users on st.Id equals u.Id
            orderby m.JoinedUtc
            select new { m.StudentId, u.FullName, st.PhotoUrl, m.Role })
            .ToListAsync(cancellationToken);
        // A student who left and came back is listed once.
        return rows.DistinctBy(r => r.StudentId).Select(r => new SquadPerson(r.StudentId, r.FullName, r.PhotoUrl, r.Role)).ToList();
    }

    public Task<string?> GetStudentNameAsync(Guid studentId, CancellationToken cancellationToken) =>
        db.Users.AsNoTracking().Where(u => u.Id == studentId).Select(u => (string?)u.FullName).SingleOrDefaultAsync(cancellationToken);

    public Task<Student?> GetStudentAsync(Guid studentId, CancellationToken cancellationToken) =>
        db.Students.SingleOrDefaultAsync(s => s.Id == studentId, cancellationToken);

    public Task<PortfolioPerson?> GetPublicPortfolioAsync(string slug, CancellationToken cancellationToken) =>
        (from st in db.Students.AsNoTracking()
         where st.PortfolioPublic && st.PortfolioSlug == slug
         join u in db.Users on st.Id equals u.Id
         select new PortfolioPerson(st.Id, u.FullName, st.PhotoUrl, st.ActiveTrack != null ? st.ActiveTrack.Name : null, st.TotalXp))
        .SingleOrDefaultAsync(cancellationToken);

    public async Task<IReadOnlyList<PortfolioProjectDto>> GetPortfolioProjectsAsync(Guid studentId, CancellationToken cancellationToken)
    {
        var squads = await (
            from m in db.SquadMembers.AsNoTracking()
            where m.StudentId == studentId
            join s in db.Squads on m.SquadId equals s.Id
            where s.ProjectStatus == ProjectStatus.Completed
            orderby s.CompletedUtc descending
            select new { s.Id, s.ProjectTitle, s.ProjectDescription, s.TechStack, s.Level, s.Name, m.Role, s.CompletedUtc, s.DemoVideoUrl })
            .ToListAsync(cancellationToken);
        if (squads.Count == 0) return [];
        var ids = squads.Select(s => s.Id).Distinct().ToList();

        var repos = await db.SquadWorkLinks.AsNoTracking().Where(l => ids.Contains(l.SquadId) && l.Kind == WorkLinkKind.GitHub)
            .Select(l => new { l.SquadId, l.Url }).ToListAsync(cancellationToken);
        var done = await (
            from t in db.SquadTasks.AsNoTracking()
            join p in db.Sprints on t.SprintId equals p.Id
            where ids.Contains(p.SquadId) && t.AssigneeStudentId == studentId && t.Status == SquadTaskStatus.Done
            select new { p.SquadId, t.StoryPoints })
            .ToListAsync(cancellationToken);

        return squads.DistinctBy(s => s.Id).Select(s => new PortfolioProjectDto(
            s.ProjectTitle, s.ProjectDescription,
            s.TechStack.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries),
            s.Level.ToString(), s.Name, s.Role.ToString(), s.CompletedUtc, s.DemoVideoUrl,
            repos.FirstOrDefault(r => r.SquadId == s.Id)?.Url,
            done.Count(d => d.SquadId == s.Id), done.Where(d => d.SquadId == s.Id).Sum(d => d.StoryPoints))).ToList();
    }

    public async Task<IReadOnlyList<SquadReportRowDto>> GetSquadsReportAsync(DateTime nowUtc, CancellationToken cancellationToken)
    {
        var squads = await (
            from s in db.Squads.AsNoTracking()
            join mo in db.Mentors on s.MonitorId equals mo.Id into monitors
            from mo in monitors.DefaultIfEmpty()
            orderby s.Name
            select new
            {
                s.Id, s.Name, s.ProjectTitle, s.Level, s.ProjectStatus, Monitor = mo != null ? mo.FullName : null,
                s.AtRiskSinceUtc, s.RiskReasons, s.DemoVideoUrl, s.ProjectRevealedUtc, s.CompletedUtc,
            })
            .ToListAsync(cancellationToken);

        // Current members, or for a completed squad the members it had when it finished.
        var members = await db.SquadMembers.AsNoTracking()
            .Select(m => new { m.SquadId, m.StudentId, m.LeftUtc, m.SubmittedUtc })
            .ToListAsync(cancellationToken);
        var tasks = await (
            from t in db.SquadTasks.AsNoTracking()
            join p in db.Sprints on t.SprintId equals p.Id
            select new { p.SquadId, t.Status, t.DueUtc, t.BlockedUtc })
            .ToListAsync(cancellationToken);
        var reviews = await db.SquadReviews.AsNoTracking()
            .Select(r => new { r.SquadId, r.Round, r.Decision, r.AverageScore, r.CreatedUtc })
            .ToListAsync(cancellationToken);
        var reviewers = await db.PeerReviews.AsNoTracking()
            .Select(r => new { r.SquadId, r.ReviewerId }).Distinct()
            .ToListAsync(cancellationToken);

        var membersBy = members.ToLookup(m => m.SquadId);
        var tasksBy = tasks.ToLookup(t => t.SquadId);
        var reviewsBy = reviews.ToLookup(r => r.SquadId);
        var reviewersBy = reviewers.ToLookup(r => r.SquadId);

        return squads.Select(s =>
        {
            var completed = s.ProjectStatus == ProjectStatus.Completed;
            var team = membersBy[s.Id].Where(m => completed ? m.LeftUtc != null && s.CompletedUtc != null && m.LeftUtc >= s.CompletedUtc.Value.AddMinutes(-1) : m.LeftUtc == null)
                .DistinctBy(m => m.StudentId).ToList();
            var work = tasksBy[s.Id].ToList();
            var open = work.Where(t => t.Status is SquadTaskStatus.ToDo or SquadTaskStatus.InProgress).ToList();
            var done = work.Count(t => t.Status == SquadTaskStatus.Done);
            var last = reviewsBy[s.Id].OrderByDescending(r => r.CreatedUtc).FirstOrDefault();
            return new SquadReportRowDto(
                s.Id, s.Name, s.ProjectTitle, s.Level.ToString(), s.ProjectStatus.ToString(), s.Monitor, team.Count,
                team.Count(m => m.SubmittedUtc != null), done, work.Count, work.Count == 0 ? 0 : (int)Math.Round(100.0 * done / work.Count),
                open.Count(t => t.DueUtc is { } due && nowUtc > due), open.Count(t => t.BlockedUtc != null),
                s.AtRiskSinceUtc != null, SquadRisk.Parse(s.RiskReasons), s.DemoVideoUrl != null, reviewersBy[s.Id].Count(),
                reviewsBy[s.Id].Select(r => r.Round).DefaultIfEmpty(0).Max(), last?.Decision.ToString(),
                reviewsBy[s.Id].Where(r => r.AverageScore != null).OrderByDescending(r => r.CreatedUtc).Select(r => r.AverageScore).FirstOrDefault(),
                s.ProjectRevealedUtc, s.CompletedUtc);
        }).ToList();
    }
}
