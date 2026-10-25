using JuniorHub.Application.Admin;
using JuniorHub.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace JuniorHub.Infrastructure.Persistence.Repositories;

/// <summary>Counts for the system report; one query per number keeps each simple and translatable.</summary>
internal sealed class SystemReportReader(JuniorHubDbContext db) : ISystemReportReader
{
    public async Task<SystemReportDto> GetAsync(DateTime nowUtc, CancellationToken cancellationToken)
    {
        var ct = cancellationToken;
        var week = nowUtc.AddDays(-7);
        var month = nowUtc.AddDays(-30);
        var weekDay = DateOnly.FromDateTime(week);
        var monthDay = DateOnly.FromDateTime(month);

        static List<CountDto> Counts<T>(IEnumerable<(T Key, int Count)> rows) =>
            rows.Select(r => new CountDto(r.Key?.ToString() ?? "None", r.Count)).OrderByDescending(r => r.Count).ToList();

        // Users
        var byRole = await db.Users.AsNoTracking().GroupBy(u => u.Role).Select(g => new { g.Key, Count = g.Count() }).ToListAsync(ct);
        var byStatus = await db.Users.AsNoTracking().GroupBy(u => u.Status).Select(g => new { g.Key, Count = g.Count() }).ToListAsync(ct);
        var users = new UsersReportDto(
            byRole.Sum(r => r.Count),
            Counts(byRole.Select(r => (r.Key, r.Count))),
            Counts(byStatus.Select(r => (r.Key, r.Count))),
            await db.Users.CountAsync(u => u.CreatedUtc >= month, ct),
            await db.Users.CountAsync(u => u.LastLoginUtc != null && u.LastLoginUtc >= week, ct));

        // Students
        var studentTracks = db.StudentTracks.AsNoTracking().Where(t => t.Status == StudentTrackStatus.Active);
        var byTrack = await studentTracks.GroupBy(t => t.Track.Name).Select(g => new { g.Key, Count = g.Count() }).ToListAsync(ct);
        var byLevel = await studentTracks.GroupBy(t => t.Level).Select(g => new { g.Key, Count = g.Count() }).ToListAsync(ct);
        var byGender = await db.Students.AsNoTracking().GroupBy(s => s.Gender).Select(g => new { g.Key, Count = g.Count() }).ToListAsync(ct);
        var studentCount = await db.Students.CountAsync(ct);
        var students = new StudentsReportDto(
            studentCount,
            await db.Students.CountAsync(s => s.SchoolId == null, ct),
            await db.Students.CountAsync(s => s.SchoolId != null, ct),
            await db.Students.CountAsync(s => !db.StudentTracks.Any(t => t.StudentId == s.Id && t.Status == StudentTrackStatus.Active), ct),
            await db.Students.CountAsync(s => s.LastActiveDate != null && s.LastActiveDate >= weekDay, ct),
            await db.Students.CountAsync(s => s.LastActiveDate != null && s.LastActiveDate >= monthDay, ct),
            studentCount == 0 ? 0 : Math.Round((decimal)await db.Students.AverageAsync(s => (double)s.TotalXp, ct), 1),
            studentCount == 0 ? 0 : await db.Students.MaxAsync(s => s.StreakDays, ct),
            Counts(byTrack.Select(r => (r.Key, r.Count))),
            Counts(byLevel.Select(r => (r.Key, r.Count))),
            Counts(byGender.Select(r => (r.Key, r.Count))));

        // Learning
        var learning = new LearningReportDto(
            await db.Tracks.CountAsync(ct),
            await db.Lessons.CountAsync(ct),
            await db.LessonProgress.CountAsync(p => p.CompletedUtc != null, ct),
            await db.LessonProgress.CountAsync(p => p.CompletedUtc != null && p.CompletedUtc >= month, ct),
            await db.LevelExamAttempts.CountAsync(ct),
            await db.TrackQuizAttempts.CountAsync(ct),
            await db.StudentBadges.CountAsync(ct),
            await db.XpTransactions.SumAsync(x => (long)x.Points, ct));

        // Mentorship
        var mentorCount = await db.Mentors.CountAsync(ct);
        var withMentor = await db.MentorAssignments.Where(a => a.EndedUtc == null).Select(a => a.StudentId).Distinct().CountAsync(ct);
        var withoutMentor = await db.StudentTracks.CountAsync(t => t.Status == StudentTrackStatus.Active
            && !db.MentorAssignments.Any(a => a.StudentId == t.StudentId && a.TrackId == t.TrackId && a.EndedUtc == null), ct);
        var mentorship = new MentorshipReportDto(
            mentorCount,
            await db.Mentors.CountAsync(m => m.IsActive, ct),
            mentorCount == 0 ? 0 : Math.Round(await db.Mentors.AverageAsync(m => m.Rating, ct), 1),
            withMentor,
            withoutMentor,
            await db.MentorChangeRequests.CountAsync(r => r.Status == RequestStatus.Pending, ct),
            await db.MentorSessions.CountAsync(s => s.CancelledUtc == null && s.StartsUtc > nowUtc, ct),
            await db.MentorSessions.CountAsync(s => s.CancelledUtc == null && s.StartsUtc <= nowUtc && !s.IsNoShow, ct),
            await db.MentorSessions.CountAsync(s => s.CancelledUtc == null && s.IsNoShow, ct),
            await db.MentorSessions.CountAsync(s => s.CancelledUtc != null, ct),
            await db.SessionFeedbacks.CountAsync(ct),
            await db.DirectMessages.CountAsync(ct));

        // Squads
        var squadStatus = await db.Squads.AsNoTracking().GroupBy(s => s.ProjectStatus).Select(g => new { g.Key, Count = g.Count() }).ToListAsync(ct);
        var currentMembers = await db.SquadMembers.CountAsync(m => m.LeftUtc == null, ct);
        var squadsWithMembers = await db.SquadMembers.Where(m => m.LeftUtc == null).Select(m => m.SquadId).Distinct().CountAsync(ct);
        var squads = new SquadsReportDto(
            squadStatus.Sum(s => s.Count),
            Counts(squadStatus.Select(r => (r.Key, r.Count))),
            currentMembers,
            squadsWithMembers == 0 ? 0 : Math.Round((decimal)currentMembers / squadsWithMembers, 1),
            await db.Squads.CountAsync(s => s.MonitorId == null, ct),
            await db.ProjectUseCases.CountAsync(ct),
            await db.SquadTasks.CountAsync(ct),
            await db.SquadTasks.CountAsync(t => t.Status == SquadTaskStatus.Done, ct));

        // Teaching
        var teaching = new TeachingReportDto(
            await db.Schools.CountAsync(ct),
            await db.Teachers.CountAsync(ct),
            await db.SchoolClasses.CountAsync(ct),
            await db.Assignments.CountAsync(ct),
            await db.AssignmentSubmissions.CountAsync(ct),
            await db.AssignmentSubmissions.CountAsync(s => s.GradedUtc != null, ct),
            await db.AssignmentSubmissions.CountAsync(s => s.GradedUtc == null, ct),
            await db.StudentQuestions.CountAsync(ct),
            await db.StudentQuestions.CountAsync(q => q.AnsweredUtc == null, ct));

        // Recruitment
        var applications = await db.JobApplications.AsNoTracking().GroupBy(a => a.Status).Select(g => new { g.Key, Count = g.Count() }).ToListAsync(ct);
        var recruitment = new RecruitmentReportDto(
            await db.JobPostings.CountAsync(ct),
            applications.Sum(a => a.Count),
            Counts(applications.Select(r => (r.Key, r.Count))),
            await db.SimulationCertificates.CountAsync(ct));

        // Platform
        var platform = new PlatformReportDto(
            await db.Notifications.CountAsync(ct),
            await db.Notifications.CountAsync(n => n.ReadUtc == null, ct),
            await db.Announcements.CountAsync(a => a.ExpiresUtc == null || a.ExpiresUtc > nowUtc, ct),
            await db.Users.CountAsync(u => u.Status == UserStatus.PendingApproval, ct),
            await db.AssistantConversations.CountAsync(ct));

        return new SystemReportDto(nowUtc, users, students, learning, mentorship, squads, teaching, recruitment, platform);
    }

    public async Task<IReadOnlyList<PlatformActivityDto>> GetRecentActivityAsync(int limit, CancellationToken cancellationToken)
    {
        var rows = await (
            from e in db.ActivityEvents.AsNoTracking()
            join st in db.Students on e.StudentId equals st.Id
            join u in db.Users on st.Id equals u.Id
            orderby e.CreatedUtc descending
            select new { e.StudentId, u.FullName, st.PhotoUrl, e.Type, e.Text, e.CreatedUtc })
            .Take(limit).ToListAsync(cancellationToken);

        // The track each student learns now, for the line under the event.
        var ids = rows.Select(r => r.StudentId).Distinct().ToList();
        var tracks = await db.StudentTracks.AsNoTracking()
            .Where(t => ids.Contains(t.StudentId) && t.Status == StudentTrackStatus.Active)
            .Select(t => new { t.StudentId, t.Track.Name })
            .ToListAsync(cancellationToken);
        var trackOf = tracks.GroupBy(t => t.StudentId).ToDictionary(g => g.Key, g => g.First().Name);

        return rows.Select(r => new PlatformActivityDto(r.StudentId, r.FullName, r.PhotoUrl, r.Type, r.Text,
            trackOf.GetValueOrDefault(r.StudentId), r.CreatedUtc)).ToList();
    }
}
