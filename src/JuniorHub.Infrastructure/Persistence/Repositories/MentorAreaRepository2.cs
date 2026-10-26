using JuniorHub.Application.MentorArea;
using JuniorHub.Domain.Enums;
using JuniorHub.Domain.Mentorship;
using Microsoft.EntityFrameworkCore;

namespace JuniorHub.Infrastructure.Persistence.Repositories;

/// <summary>The mentor area, phase 2 (26 Oct 2026): students, calendar, announcements, reports and settings.</summary>
internal sealed class MentorAreaRepository2(JuniorHubDbContext db) : IMentorAreaRepository2
{
    public async Task<IReadOnlyList<MenteeRowDto>> GetMenteeRowsAsync(Guid mentorId, DateTime nowUtc, CancellationToken cancellationToken)
    {
        var rows = await (from a in db.MentorAssignments.AsNoTracking()
                          where a.MentorId == mentorId && a.EndedUtc == null
                          join s in db.Students on a.StudentId equals s.Id
                          join t in db.Tracks on a.TrackId equals t.Id
                          select new
                          {
                              a.StudentId, s.User.FullName, s.PhotoUrl, s.User.LastLoginUtc, t.Code, t.Name,
                              Level = db.StudentTracks.Where(x => x.StudentId == a.StudentId && x.TrackId == a.TrackId).Select(x => (TrackLevel?)x.Level).FirstOrDefault(),
                          })
            .ToListAsync(cancellationToken);
        var ids = rows.Select(r => r.StudentId).ToList();
        var sessions = await db.MentorSessions.AsNoTracking()
            .Where(s => s.MentorId == mentorId && ids.Contains(s.StudentId) && s.CancelledUtc == null)
            .Select(s => new { s.StudentId, s.StartsUtc, s.IsNoShow }).ToListAsync(cancellationToken);
        return rows.Select(r => new MenteeRowDto(r.StudentId, r.FullName, r.PhotoUrl, r.Code, r.Name, (r.Level ?? TrackLevel.Beginner).ToString(),
                sessions.Count(s => s.StudentId == r.StudentId && s.StartsUtc < nowUtc && !s.IsNoShow),
                sessions.Where(s => s.StudentId == r.StudentId && s.StartsUtc >= nowUtc).Min(s => (DateTime?)s.StartsUtc), r.LastLoginUtc))
            .OrderBy(r => r.FullName).ToList();
    }

    public async Task<bool> IsMyStudentAsync(Guid mentorId, Guid studentId, CancellationToken cancellationToken) =>
        await db.SquadMembers.AnyAsync(m => m.StudentId == studentId && db.Squads.Any(s => s.Id == m.SquadId && s.MonitorId == mentorId), cancellationToken)
        || await db.MentorAssignments.AnyAsync(a => a.MentorId == mentorId && a.StudentId == studentId && a.EndedUtc == null, cancellationToken);

    public Task<StudentProfileSnapshot?> GetStudentAsync(Guid studentId, CancellationToken cancellationToken) =>
        db.Students.AsNoTracking().Where(s => s.Id == studentId)
            .Select(s => new StudentProfileSnapshot(s.Id, s.User.FullName, s.PhotoUrl, s.TotalXp, s.ActiveTrackId,
                s.ActiveTrack != null ? s.ActiveTrack.Code : null, s.ActiveTrack != null ? s.ActiveTrack.Name : null,
                db.StudentTracks.Where(t => t.StudentId == s.Id && t.TrackId == s.ActiveTrackId).Select(t => (TrackLevel?)t.Level).FirstOrDefault(),
                s.User.LastLoginUtc))
            .SingleOrDefaultAsync(cancellationToken);

    public async Task<IReadOnlyList<TrackModuleProgressDto>> GetTrackProgressAsync(Guid studentId, Guid trackId, CancellationToken cancellationToken)
    {
        var modules = await db.Modules.AsNoTracking().Where(m => m.TrackId == trackId).OrderBy(m => m.SortOrder)
            .Select(m => new { m.Title, Lessons = m.Lessons.Select(l => l.Id).ToList() }).ToListAsync(cancellationToken);
        var done = (await db.LessonProgress.AsNoTracking().Where(p => p.StudentId == studentId && p.CompletedUtc != null)
            .Select(p => p.LessonId).ToListAsync(cancellationToken)).ToHashSet();
        return modules.Where(m => m.Lessons.Count > 0).Select(m =>
        {
            var finished = m.Lessons.Count(done.Contains);
            return new TrackModuleProgressDto(m.Title, m.Lessons.Count, finished, (int)Math.Round(100.0 * finished / m.Lessons.Count));
        }).ToList();
    }

    public async Task<IReadOnlyList<StudentSquadHistoryDto>> GetSquadHistoryAsync(Guid studentId, CancellationToken cancellationToken) =>
        await db.SquadMembers.AsNoTracking().Where(m => m.StudentId == studentId).OrderByDescending(m => m.JoinedUtc)
            .Select(m => new StudentSquadHistoryDto(m.SquadId, m.Squad.Name, m.Squad.ProjectTitle, m.Role.ToString(), m.JoinedUtc, m.LeftUtc,
                m.LeftUtc == null ? "Current" : "Completed", m.Squad.MonitorId))
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<StudentReviewHistoryDto>> GetStudentReviewHistoryAsync(Guid studentId, CancellationToken cancellationToken)
    {
        var reviews = await db.StudentReviews.AsNoTracking().Where(r => r.StudentId == studentId).ToListAsync(cancellationToken);
        var ids = reviews.Select(r => r.SquadId).Distinct().ToList();
        var names = await db.Squads.AsNoTracking().Where(s => ids.Contains(s.Id)).ToDictionaryAsync(s => s.Id, s => s.Name, cancellationToken);
        return reviews.OrderBy(r => r.SubmittedUtc ?? r.UpdatedUtc).Select(r => new StudentReviewHistoryDto(r.SquadId, names.GetValueOrDefault(r.SquadId, ""),
            r.Round, r.MentorId, r.Overall, r.Strengths, r.ToImprove, r.ShareWithStudent, r.SubmittedUtc, r.UpdatedUtc)).ToList();
    }

    public async Task<IReadOnlyList<MentorStudentNote>> GetNotesAsync(Guid mentorId, Guid studentId, CancellationToken cancellationToken) =>
        await db.MentorStudentNotes.AsNoTracking().Where(n => n.MentorId == mentorId && n.StudentId == studentId).ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<StudentSessionDto>> GetSessionsWithAsync(Guid mentorId, Guid studentId, DateTime nowUtc, CancellationToken cancellationToken) =>
        (await db.MentorSessions.AsNoTracking().Where(s => s.MentorId == mentorId && s.StudentId == studentId).OrderByDescending(s => s.StartsUtc)
            .ToListAsync(cancellationToken))
        .Select(s => new StudentSessionDto(s.Id, s.Type.ToString(), s.StartsUtc, MentorSession.DurationMinutes, s.GetStatus(nowUtc).ToString(), s.Topic)).ToList();

    public Task<MentorSession?> GetSessionAsync(Guid sessionId, CancellationToken cancellationToken) =>
        db.MentorSessions.SingleOrDefaultAsync(s => s.Id == sessionId, cancellationToken);

    public async Task<IReadOnlyList<MentorSession>> GetGroupSessionsAsync(Guid mentorId, DateTime startsUtc, CancellationToken cancellationToken) =>
        await db.MentorSessions.Where(s => s.MentorId == mentorId && s.Type == MentorSessionType.Group && s.StartsUtc == startsUtc && s.CancelledUtc == null)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<MentorSlot>> GetSlotsAsync(Guid mentorId, CancellationToken cancellationToken) =>
        await db.MentorSlots.AsNoTracking().Where(s => s.MentorId == mentorId).ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<MentorTimeOff>> GetTimeOffAsync(Guid mentorId, CancellationToken cancellationToken) =>
        await db.MentorTimeOffs.AsNoTracking().Where(t => t.MentorId == mentorId && t.RemovedUtc == null).OrderBy(t => t.StartDate).ToListAsync(cancellationToken);

    public Task<MentorTimeOff?> FindTimeOffAsync(Guid id, CancellationToken cancellationToken) =>
        db.MentorTimeOffs.SingleOrDefaultAsync(t => t.Id == id, cancellationToken);

    public async Task<IReadOnlyList<CalendarSessionDto>> GetCalendarSessionsAsync(Guid mentorId, DateTime fromUtc, DateTime toUtc, CancellationToken cancellationToken)
    {
        var rows = await db.MentorSessions.AsNoTracking()
            .Where(s => s.MentorId == mentorId && s.CancelledUtc == null && s.StartsUtc >= fromUtc && s.StartsUtc < toUtc)
            .OrderBy(s => s.StartsUtc)
            .Join(db.Students, s => s.StudentId, st => st.Id, (s, st) => new { s.Id, s.Type, s.StartsUtc, s.Topic, s.StudentId, st.User.FullName, st.PhotoUrl })
            .ToListAsync(cancellationToken);
        var students = rows.Select(r => r.StudentId).Distinct().ToList();
        var squads = await db.SquadMembers.AsNoTracking()
            .Where(m => students.Contains(m.StudentId) && m.LeftUtc == null && m.Squad.MonitorId == mentorId)
            .Select(m => new { m.StudentId, m.SquadId, m.Squad.Name }).ToListAsync(cancellationToken);

        // A group session is one booking per student at the same time: one event with every student.
        var events = rows.GroupBy(r => r.Type == MentorSessionType.Group ? $"g{r.StartsUtc:O}" : r.Id.ToString()).Select(g =>
        {
            var first = g.First();
            var squad = squads.FirstOrDefault(s => g.Any(r => r.StudentId == s.StudentId));
            return new CalendarSessionDto(first.Id, first.Type.ToString(), first.StartsUtc, MentorSession.DurationMinutes, first.Topic,
                g.Select(r => new CalendarStudentDto(r.StudentId, r.FullName, r.PhotoUrl)).ToList(), squad?.Name, squad?.SquadId, false);
        }).OrderBy(e => e.StartsUtc).ToList();
        return events.Select((e, i) => e with
        {
            Overlaps = events.Where((o, j) => j != i).Any(o => o.StartsUtc < e.StartsUtc.AddMinutes(e.DurationMinutes) && e.StartsUtc < o.StartsUtc.AddMinutes(o.DurationMinutes)),
        }).ToList();
    }

    public Task<MentorAnnouncement?> FindAnnouncementAsync(Guid id, CancellationToken cancellationToken) =>
        db.MentorAnnouncements.SingleOrDefaultAsync(a => a.Id == id, cancellationToken);

    public async Task<IReadOnlyList<MentorAnnouncement>> GetAnnouncementsAsync(Guid mentorId, CancellationToken cancellationToken) =>
        await db.MentorAnnouncements.AsNoTracking().Where(a => a.MentorId == mentorId).ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<MentorAnnouncement>> GetDueAnnouncementsAsync(DateTime nowUtc, CancellationToken cancellationToken) =>
        await db.MentorAnnouncements.Where(a => a.SentUtc == null && a.SendAtUtc != null && a.SendAtUtc <= nowUtc).ToListAsync(cancellationToken);

    public async Task<IReadOnlyDictionary<Guid, (int Recipients, int Read)>> GetReadCountsAsync(IReadOnlyCollection<Guid> announcementIds, CancellationToken cancellationToken)
    {
        if (announcementIds.Count == 0) return new Dictionary<Guid, (int, int)>();
        var ids = announcementIds.ToList();
        var rows = await db.MentorAnnouncementRecipients.AsNoTracking().Where(r => ids.Contains(r.AnnouncementId))
            .Select(r => new { r.AnnouncementId, Read = db.Notifications.Any(n => n.Id == r.NotificationId && n.ReadUtc != null) })
            .ToListAsync(cancellationToken);
        return rows.GroupBy(r => r.AnnouncementId).ToDictionary(g => g.Key, g => (g.Count(), g.Count(r => r.Read)));
    }

    public async Task<IReadOnlyList<Guid>> GetMenteeIdsAsync(Guid mentorId, CancellationToken cancellationToken) =>
        await db.MentorAssignments.AsNoTracking().Where(a => a.MentorId == mentorId && a.EndedUtc == null).Select(a => a.StudentId).Distinct()
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyDictionary<Guid, string>> GetSquadNamesAsync(IReadOnlyCollection<Guid> squadIds, CancellationToken cancellationToken)
    {
        var ids = squadIds.ToList();
        return await db.Squads.AsNoTracking().Where(s => ids.Contains(s.Id)).ToDictionaryAsync(s => s.Id, s => s.Name, cancellationToken);
    }

    public Task<int> CountExportsAsync(Guid mentorId, Guid? squadId, Guid? studentId, CancellationToken cancellationToken) =>
        db.ReportExports.CountAsync(e => e.MentorId == mentorId && (squadId == null || e.SquadId == squadId) && (studentId == null || e.StudentId == studentId),
            cancellationToken);

    public Task<MentorNotificationSettings?> GetNotificationSettingsAsync(Guid mentorId, CancellationToken cancellationToken) =>
        db.MentorNotificationSettings.SingleOrDefaultAsync(s => s.MentorId == mentorId, cancellationToken);

    public Task<Mentor?> FindMentorAsync(Guid mentorId, CancellationToken cancellationToken) =>
        db.Mentors.SingleOrDefaultAsync(m => m.Id == mentorId, cancellationToken);

    public Task<DateTime?> GetPasswordChangedAsync(Guid userId, CancellationToken cancellationToken) =>
        db.Users.AsNoTracking().Where(u => u.Id == userId).Select(u => u.PasswordChangedUtc).SingleOrDefaultAsync(cancellationToken);

    public async Task<IReadOnlyList<PendingTrackRequestDto>> GetTrackRequestsAsync(Guid mentorId, CancellationToken cancellationToken) =>
        await db.MentorTrackRequests.AsNoTracking().Where(r => r.MentorId == mentorId).OrderByDescending(r => r.CreatedUtc)
            .Join(db.Tracks, r => r.TrackId, t => t.Id, (r, t) => new PendingTrackRequestDto(r.Id, t.Code, t.Name, r.Status.ToString(), r.CreatedUtc))
            .ToListAsync(cancellationToken);
}
