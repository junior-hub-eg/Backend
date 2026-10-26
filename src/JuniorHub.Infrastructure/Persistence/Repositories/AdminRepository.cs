using JuniorHub.Application.Admin;
using JuniorHub.Domain.Enums;
using JuniorHub.Domain.Interns;
using JuniorHub.Domain.Mentorship;
using JuniorHub.Domain.People;
using JuniorHub.Domain.Tracks;
using Microsoft.EntityFrameworkCore;

namespace JuniorHub.Infrastructure.Persistence.Repositories;

/// <summary>
/// Queries for the admin pages. The platform has a few hundred students at most, so each page loads plain rows with simple
/// queries and counts in memory: easy to translate to SQL and one round trip per table.
/// </summary>
internal sealed class AdminRepository(JuniorHubDbContext db) : IAdminRepository
{

    // ---------- Dashboard ----------

    public async Task<AdminOverviewDto> GetOverviewAsync(DateTime nowUtc, int days, CancellationToken cancellationToken)
    {
        var today = DateOnly.FromDateTime(nowUtc);
        var firstDay = today.AddDays(-(days - 1));
        var weekStart = firstDay.ToDateTime(TimeOnly.MinValue);
        var lastWeekStart = weekStart.AddDays(-days);

        var totalStudents = await db.Students.CountAsync(cancellationToken);

        var events = await db.ActivityEvents.AsNoTracking()
            .Where(e => e.CreatedUtc >= lastWeekStart)
            .Select(e => new { e.StudentId, e.Type, e.CreatedUtc })
            .ToListAsync(cancellationToken);
        var lessons = await db.LessonProgress.AsNoTracking()
            .Where(p => p.CompletedUtc >= lastWeekStart)
            .Select(p => new { p.StudentId, CompletedUtc = p.CompletedUtc!.Value })
            .ToListAsync(cancellationToken);

        var active = events.Where(e => e.CreatedUtc >= weekStart).Select(e => e.StudentId)
            .Concat(lessons.Where(l => l.CompletedUtc >= weekStart).Select(l => l.StudentId)).Distinct().Count();
        var lastWeek = events.Where(e => e.CreatedUtc < weekStart).Select(e => e.StudentId)
            .Concat(lessons.Where(l => l.CompletedUtc < weekStart).Select(l => l.StudentId)).Distinct().Count();

        var activity = Enumerable.Range(0, days).Select(i =>
        {
            var day = firstDay.AddDays(i);
            return new AdminActivityDayDto(
                day,
                lessons.Count(l => DateOnly.FromDateTime(l.CompletedUtc) == day),
                events.Count(e => e.Type == ActivityType.TaskDone && DateOnly.FromDateTime(e.CreatedUtc) == day));
        }).ToList();

        var squads = await db.Squads.AsNoTracking()
            .Select(s => new { s.ProjectStatus, s.MonitorId, Members = s.Members.Count(m => m.LeftUtc == null) })
            .ToListAsync(cancellationToken);
        var withMembers = squads.Where(s => s.Members > 0).ToList();

        var levels = await db.StudentTracks.AsNoTracking()
            .Where(t => t.Status == StudentTrackStatus.Active)
            .GroupBy(t => t.Level)
            .Select(g => new { Level = g.Key, Count = g.Count() })
            .ToListAsync(cancellationToken);
        int Level(TrackLevel level) => levels.SingleOrDefault(l => l.Level == level)?.Count ?? 0;

        var pendingApprovals = await db.Users.CountAsync(u => u.Status == UserStatus.PendingApproval, cancellationToken);

        return new AdminOverviewDto(
            totalStudents,
            active,
            lastWeek,
            AdminRules.ChangePercent(active, lastWeek),
            squads.Count(s => s.ProjectStatus == ProjectStatus.InReview),
            squads.Count,
            squads.Count(s => s.MonitorId == null),
            withMembers.Count == 0 ? 0 : Math.Round((decimal)withMembers.Average(s => s.Members), 1, MidpointRounding.AwayFromZero),
            activity,
            new AdminLevelsDto(Level(TrackLevel.Beginner), Level(TrackLevel.Intermediate), Level(TrackLevel.Advanced)),
            pendingApprovals);
    }

    // ---------- Reports ----------

    public async Task<AdminReportDto> GetReportAsync(ReportPeriod period, DateTime fromUtc, DateTime toUtc, CancellationToken cancellationToken)
    {
        var started = await db.LessonProgress.AsNoTracking()
            .Where(p => p.StartedUtc >= fromUtc && p.StartedUtc <= toUtc)
            .Select(p => new { p.StudentId, p.CompletedUtc })
            .ToListAsync(cancellationToken);
        var passed = await db.LessonProgress.AsNoTracking()
            .Where(p => p.CompletedUtc >= fromUtc && p.CompletedUtc <= toUtc)
            .Select(p => new { p.StudentId, CompletedUtc = p.CompletedUtc!.Value })
            .ToListAsync(cancellationToken);
        var events = await db.ActivityEvents.AsNoTracking()
            .Where(e => e.CreatedUtc >= fromUtc && e.CreatedUtc <= toUtc)
            .Select(e => new { e.StudentId, e.Type, e.CreatedUtc })
            .ToListAsync(cancellationToken);

        var totalStudents = await db.Students.CountAsync(cancellationToken);
        var active = events.Select(e => e.StudentId).Concat(passed.Select(p => p.StudentId)).Distinct().Count();

        // Scores out of 100: level exams, track quizzes and job simulations.
        var exams = await db.LevelExamAttempts.AsNoTracking()
            .Where(a => a.SubmittedUtc >= fromUtc && a.SubmittedUtc <= toUtc && a.Total > 0)
            .Select(a => new { a.Score, a.Total }).ToListAsync(cancellationToken);
        var quizzes = await db.TrackQuizAttempts.AsNoTracking()
            .Where(a => a.SubmittedUtc >= fromUtc && a.SubmittedUtc <= toUtc && a.Total > 0)
            .Select(a => new { a.Score, a.Total }).ToListAsync(cancellationToken);
        var simulations = await db.SimulationAttempts.AsNoTracking()
            .Where(a => a.CompletedUtc >= fromUtc && a.CompletedUtc <= toUtc)
            .Select(a => a.ScorePercent).ToListAsync(cancellationToken);
        var scores = exams.Concat(quizzes).Select(a => a.Score * 100m / a.Total).Concat(simulations.Select(s => (decimal)s)).ToList();

        var certificates = await db.SimulationCertificates.CountAsync(c => c.IssuedUtc >= fromUtc && c.IssuedUtc <= toUtc, cancellationToken);

        static decimal Percent(int part, int whole) =>
            whole == 0 ? 0 : Math.Round(part * 100m / whole, 1, MidpointRounding.AwayFromZero);

        var stats = new AdminReportStatsDto(
            Percent(started.Count(s => s.CompletedUtc != null), started.Count),
            Percent(active, totalStudents),
            scores.Count == 0 ? 0 : Math.Round(scores.Average(), 1, MidpointRounding.AwayFromZero),
            certificates);

        var step = (toUtc - fromUtc) / ReportBuckets;
        var performance = Enumerable.Range(0, ReportBuckets).Select(i =>
        {
            var from = fromUtc + step * i;
            var to = i == ReportBuckets - 1 ? toUtc : from + step;
            bool In(DateTime t) => t >= from && (i == ReportBuckets - 1 ? t <= to : t < to);
            return new AdminReportPointDto(from, to,
                passed.Count(p => In(p.CompletedUtc)),
                events.Count(e => e.Type == ActivityType.TaskDone && In(e.CreatedUtc)));
        }).ToList();

        var levels = await db.StudentTracks.AsNoTracking()
            .Where(t => t.Status == StudentTrackStatus.Active)
            .GroupBy(t => t.Level)
            .Select(g => new { Level = g.Key, Count = g.Count() })
            .ToListAsync(cancellationToken);
        int Level(TrackLevel level) => levels.SingleOrDefault(l => l.Level == level)?.Count ?? 0;

        return new AdminReportDto(period, fromUtc, toUtc, stats, performance,
            new AdminLevelsDto(Level(TrackLevel.Beginner), Level(TrackLevel.Intermediate), Level(TrackLevel.Advanced)));
    }

    private const int ReportBuckets = 7;

    // ---------- Students ----------

    private sealed record StudentRow(
        Guid Id, string FullName, string Email, string? PhotoUrl, Gender? Gender, UserStatus Status, DateTime CreatedUtc, DateTime? LastLoginUtc,
        DateOnly? LastActiveDate, int TotalXp, int StreakDays, Guid? ActiveTrackId, string? SchoolName, int? Grade, string? ClassName);

    private IQueryable<StudentRow> StudentRows(Guid? studentId = null) => db.Students.AsNoTracking()
        .Where(s => studentId == null || s.Id == studentId)
        .Select(s => new StudentRow(
        s.Id, s.User.FullName, s.User.Email, s.PhotoUrl, s.Gender, s.User.Status, s.User.CreatedUtc, s.User.LastLoginUtc,
        s.LastActiveDate, s.TotalXp, s.StreakDays, s.ActiveTrackId, s.School != null ? s.School.Name : null, s.Grade, s.ClassName));

    private async Task<Dictionary<Guid, DateTime>> LastActivityAsync(Guid? studentId, CancellationToken cancellationToken) =>
        (await db.ActivityEvents.AsNoTracking()
            .Where(e => studentId == null || e.StudentId == studentId)
            .GroupBy(e => e.StudentId)
            .Select(g => new { StudentId = g.Key, Last = g.Max(e => e.CreatedUtc) })
            .ToListAsync(cancellationToken))
        .ToDictionary(x => x.StudentId, x => x.Last);

    private async Task<Dictionary<Guid, string>> CurrentSquadNamesAsync(Guid? studentId, CancellationToken cancellationToken) =>
        (await db.SquadMembers.AsNoTracking()
            .Where(m => m.LeftUtc == null && (studentId == null || m.StudentId == studentId))
            .Select(m => new { m.StudentId, m.Squad.Name })
            .ToListAsync(cancellationToken))
        .GroupBy(m => m.StudentId)
        .ToDictionary(g => g.Key, g => g.First().Name);

    private static AdminStudentStatus Status(StudentRow s, IReadOnlyDictionary<Guid, DateTime> lastActivity, DateTime nowUtc)
    {
        DateTime?[] seen =
        [
            s.LastLoginUtc,
            lastActivity.TryGetValue(s.Id, out var last) ? last : null,
            s.LastActiveDate?.ToDateTime(TimeOnly.MinValue),
        ];
        return AdminRules.StudentStatus(s.Status, seen.Max(), s.CreatedUtc, nowUtc);
    }

    public async Task<IReadOnlyList<AdminStudentDto>> GetStudentsAsync(DateTime nowUtc, CancellationToken cancellationToken)
    {
        var students = await StudentRows().ToListAsync(cancellationToken);
        var lastActivity = await LastActivityAsync(null, cancellationToken);
        var squads = await CurrentSquadNamesAsync(null, cancellationToken);
        var tracks = await db.Tracks.AsNoTracking().ToDictionaryAsync(t => t.Id, t => new { t.Code, t.Name }, cancellationToken);
        var levels = (await db.StudentTracks.AsNoTracking().Where(t => t.Status == StudentTrackStatus.Active)
                .Select(t => new { t.StudentId, t.TrackId, t.Level }).ToListAsync(cancellationToken))
            .GroupBy(t => (t.StudentId, t.TrackId)).ToDictionary(g => g.Key, g => g.First().Level);
        var squadIds = (await db.SquadMembers.AsNoTracking().Where(m => m.LeftUtc == null)
                .Select(m => new { m.StudentId, m.SquadId }).ToListAsync(cancellationToken))
            .GroupBy(m => m.StudentId).ToDictionary(g => g.Key, g => g.First().SquadId);

        return students
            .OrderBy(s => s.FullName)
            .Select(s =>
            {
                var track = s.ActiveTrackId is { } id && tracks.TryGetValue(id, out var t) ? t : null;
                TrackLevel? level = s.ActiveTrackId is { } tid && levels.TryGetValue((s.Id, tid), out var l) ? l : null;
                return new AdminStudentDto(s.Id, s.FullName, s.PhotoUrl, s.Gender, track?.Code, track?.Name,
                    squads.GetValueOrDefault(s.Id), Status(s, lastActivity, nowUtc), s.TotalXp,
                    s.Email, s.Grade, s.SchoolName, level, s.CreatedUtc, squadIds.TryGetValue(s.Id, out var sq) ? sq : null);
            })
            .ToList();
    }

    public async Task<AdminStudentDetailDto?> GetStudentAsync(Guid studentId, DateTime nowUtc, CancellationToken cancellationToken)
    {
        var student = await StudentRows(studentId).SingleOrDefaultAsync(cancellationToken);
        if (student is null) return null;
        var lastActivity = await LastActivityAsync(studentId, cancellationToken);
        var squads = await CurrentSquadNamesAsync(studentId, cancellationToken);

        var tracks = await db.StudentTracks.AsNoTracking()
            .Where(t => t.StudentId == studentId && t.Status == StudentTrackStatus.Active)
            .OrderBy(t => t.Track.SortOrder)
            .Select(t => new { t.TrackId, t.Track.Code, t.Track.Name, t.Level })
            .ToListAsync(cancellationToken);
        var mentors = await db.MentorAssignments.AsNoTracking()
            .Where(a => a.StudentId == studentId && a.EndedUtc == null)
            .Select(a => new { a.TrackId, a.Mentor.Id, a.Mentor.FullName, a.Mentor.PhotoUrl })
            .ToListAsync(cancellationToken);
        var trackIds = tracks.Select(t => t.TrackId).ToList();
        var lessonTotals = await db.Lessons.AsNoTracking()
            .Join(db.Modules, l => l.ModuleId, m => m.Id, (l, m) => new { m.TrackId })
            .Where(x => trackIds.Contains(x.TrackId))
            .GroupBy(x => x.TrackId).Select(g => new { TrackId = g.Key, Count = g.Count() })
            .ToListAsync(cancellationToken);
        var lessonsDone = await db.LessonProgress.AsNoTracking()
            .Where(p => p.StudentId == studentId && p.CompletedUtc != null)
            .Join(db.Lessons, p => p.LessonId, l => l.Id, (p, l) => new { l.ModuleId })
            .Join(db.Modules, x => x.ModuleId, m => m.Id, (x, m) => new { m.TrackId })
            .GroupBy(x => x.TrackId).Select(g => new { TrackId = g.Key, Count = g.Count() })
            .ToListAsync(cancellationToken);
        var squadId = await db.SquadMembers.AsNoTracking().Where(m => m.StudentId == studentId && m.LeftUtc == null)
            .Select(m => (Guid?)m.SquadId).FirstOrDefaultAsync(cancellationToken);
        var recent = await db.ActivityEvents.AsNoTracking().Where(e => e.StudentId == studentId)
            .OrderByDescending(e => e.CreatedUtc).Take(10)
            .Select(e => new AdminStudentActivityDto(e.Type, e.Text, e.CreatedUtc))
            .ToListAsync(cancellationToken);

        return new AdminStudentDetailDto(
            student.Id, student.FullName, student.Email, student.PhotoUrl, student.Gender, student.SchoolName, student.Grade, student.ClassName,
            Status(student, lastActivity, nowUtc), student.TotalXp, student.StreakDays, student.LastActiveDate, student.LastLoginUtc,
            squads.GetValueOrDefault(studentId),
            tracks.Select(t =>
            {
                var mentor = mentors.FirstOrDefault(m => m.TrackId == t.TrackId);
                var total = lessonTotals.FirstOrDefault(x => x.TrackId == t.TrackId)?.Count ?? 0;
                var done = lessonsDone.FirstOrDefault(x => x.TrackId == t.TrackId)?.Count ?? 0;
                return new AdminStudentTrackDto(t.TrackId, t.Code, t.Name, t.Level,
                    mentor is null ? null : new AdminPersonDto(mentor.Id, mentor.FullName, mentor.PhotoUrl),
                    done, total, total == 0 ? 0 : Math.Round(Math.Min(done, total) * 100m / total, 1));
            }).ToList(),
            squadId,
            recent);
    }

    // ---------- Squads ----------

    public async Task<IReadOnlyList<AdminSquadDto>> GetSquadsAsync(Guid? squadId, CancellationToken cancellationToken)
    {
        var squads = await db.Squads.AsNoTracking()
            .Where(s => squadId == null || s.Id == squadId)
            .OrderBy(s => s.ProjectStatus).ThenBy(s => s.Name)
            .Select(s => new
            {
                s.Id, s.Name, s.ProjectTitle, s.Level, s.ProjectStatus, s.Seats, s.ProjectRevealedUtc, s.MonitorId, s.ProjectId,
                ProjectLogoUrl = db.Projects.Where(p => p.Id == s.ProjectId).Select(p => p.LogoUrl).FirstOrDefault(),
                Members = s.Members.Count(m => m.LeftUtc == null),
            })
            .ToListAsync(cancellationToken);
        var ids = squads.Select(s => s.Id).ToList();

        var tasks = await db.Sprints.AsNoTracking()
            .Where(p => ids.Contains(p.SquadId) && p.Status == SprintStatus.Active)
            .SelectMany(p => p.Tasks.Select(t => new { p.SquadId, t.Status }))
            .ToListAsync(cancellationToken);
        var monitorIds = squads.Where(s => s.MonitorId != null).Select(s => s.MonitorId!.Value).Distinct().ToList();
        var monitors = await db.Mentors.AsNoTracking()
            .Where(m => monitorIds.Contains(m.Id))
            .ToDictionaryAsync(m => m.Id, m => new AdminPersonDto(m.Id, m.FullName, m.PhotoUrl), cancellationToken);

        return squads.Select(s =>
        {
            var squadTasks = tasks.Where(t => t.SquadId == s.Id).ToList();
            var progress = s.ProjectStatus == ProjectStatus.Completed
                ? 100m
                : Sprint.CalculateProgressPercent(squadTasks.Count(t => t.Status == SquadTaskStatus.Done), squadTasks.Count);
            var seats = Squad.ParseSeats(s.Seats).Values.Sum();
            return new AdminSquadDto(
                s.Id, s.Name, s.ProjectTitle, s.Level,
                AdminRules.SquadStatus(s.ProjectStatus, seats > 0, s.ProjectRevealedUtc != null),
                s.MonitorId is { } monitorId ? monitors.GetValueOrDefault(monitorId) : null,
                progress, s.Members, Math.Max(seats, s.Members), s.ProjectId, s.ProjectLogoUrl);
        }).ToList();
    }
    public async Task<IReadOnlyList<AdminMentorStudentDto>>
    GetMentorStudentsAsync(
        Guid mentorId,
        CancellationToken cancellationToken)
    {
        return await (
            from assignment in db.MentorAssignments.AsNoTracking()
            join student in db.Students.AsNoTracking()
                on assignment.StudentId equals student.Id
            where assignment.MentorId == mentorId
                  && assignment.EndedUtc == null
            orderby student.User.FullName
            select new AdminMentorStudentDto(
                student.Id,
                student.User.FullName,
                student.User.Email,
                student.PhotoUrl,
                student.Gender,
                student.Grade,
                student.ClassName,
                student.TotalXp,
                student.StreakDays,
                student.LastActiveDate,
                student.User.LastLoginUtc,
                assignment.StartedUtc
            )
        ).ToListAsync(cancellationToken);
    }
    public async Task<IReadOnlyList<AdminAvailableMentorStudentDto>>
    GetAvailableMentorStudentsAsync(
        Guid trackId,
        CancellationToken cancellationToken)
    {
        return await db.Students
            .AsNoTracking()
            .Where(s =>
                s.User.Status == UserStatus.Active &&

                db.StudentTracks.Any(t =>
                    t.StudentId == s.Id &&
                    t.TrackId == trackId &&
                    t.Status == StudentTrackStatus.Active) &&

                !db.MentorAssignments.Any(a =>
                    a.StudentId == s.Id &&
                    a.TrackId == trackId &&
                    a.EndedUtc == null))
            .OrderBy(s => s.User.FullName)
            .Select(s => new AdminAvailableMentorStudentDto(
                s.Id,
                s.User.FullName,
                s.User.Email,
                s.PhotoUrl,
                s.Gender,
                s.Grade,
                s.ClassName,
                s.TotalXp,
                s.StreakDays,
                s.LastActiveDate,
                s.User.LastLoginUtc))
            .ToListAsync(cancellationToken);
    }
    public async Task<IReadOnlyList<AdminAvailableSquadStudentDto>>
    GetAvailableSquadStudentsAsync(
        Guid squadId,
        CancellationToken cancellationToken)
    {
        var schoolId = await db.Squads
            .AsNoTracking()
            .Where(s => s.Id == squadId)
            .Select(s => (Guid?)s.SchoolId)
            .SingleOrDefaultAsync(cancellationToken);

        if (schoolId is null)
            return [];

        var students = await db.Students
            .AsNoTracking()
            // Students of the squad's school, and independent students (no school), whom matchmaking also puts in any school's squads.
            .Where(s =>
                (s.SchoolId == schoolId.Value || s.SchoolId == null) &&
                s.User.Status == UserStatus.Active &&
                !db.SquadMembers.Any(m =>
                    m.StudentId == s.Id &&
                    m.LeftUtc == null))
            .OrderBy(s => s.User.FullName)
            .Select(s => new
            {
                s.Id,
                s.User.FullName,
                s.User.Email,
                s.PhotoUrl,
                s.Gender,
                s.Grade,
                s.ClassName,
                s.TotalXp,
                s.ActiveTrackId
            })
            .ToListAsync(cancellationToken);

        var trackIds = students
            .Where(s => s.ActiveTrackId.HasValue)
            .Select(s => s.ActiveTrackId!.Value)
            .Distinct()
            .ToList();

        var tracks = await db.Tracks
            .AsNoTracking()
            .Where(t => trackIds.Contains(t.Id))
            .ToDictionaryAsync(
                t => t.Id,
                t => new { t.Code, t.Name },
                cancellationToken);

        return students.Select(s =>
        {
            var track = s.ActiveTrackId is { } trackId
                ? tracks.GetValueOrDefault(trackId)
                : null;

            return new AdminAvailableSquadStudentDto(
                s.Id,
                s.FullName,
                s.Email,
                s.PhotoUrl,
                s.Gender,
                s.Grade,
                s.ClassName,
                s.TotalXp,
                track?.Code,
                track?.Name);
        }).ToList();
    }
    public async Task<bool> HasSquadHistoryAsync(
    Guid squadId,
    CancellationToken cancellationToken)
    {
        if (await db.SquadMembers.AnyAsync(
                m => m.SquadId == squadId,
                cancellationToken))
            return true;

        if (await db.Sprints.AnyAsync(
                s => s.SquadId == squadId,
                cancellationToken))
            return true;

        if (await db.SquadWorkLinks.AnyAsync(
                l => l.SquadId == squadId,
                cancellationToken))
            return true;

        if (await db.SquadReviews.AnyAsync(
                r => r.SquadId == squadId,
                cancellationToken))
            return true;

        if (await db.SquadChatMessages.AnyAsync(
                m => m.SquadId == squadId,
                cancellationToken))
            return true;

        if (await db.Conversations.Where(c => c.SquadId == squadId)
                .AnyAsync(c => db.ChatMessages.Any(m => m.ConversationId == c.Id), cancellationToken))
            return true;

        if (await db.SquadChatReads.AnyAsync(
                r => r.SquadId == squadId,
                cancellationToken))
            return true;

        return false;
    }
    public void Remove(object entity) => db.Remove(entity);
    public async Task<AdminSquadDetailDto?> GetSquadDetailAsync(
    Guid squadId,
    CancellationToken cancellationToken)
    {
        // Get the existing summary, including the monitor and squad progress.
        var squad = (await GetSquadsAsync(squadId, cancellationToken))
            .SingleOrDefault();

        if (squad is null)
            return null;

        // Use the active sprint; if there is none, show the most recent sprint.
        var sprint = await db.Sprints
            .AsNoTracking()
            .Where(s => s.SquadId == squadId && s.Status == SprintStatus.Active)
            .Select(s => new SquadSprintRow(
                s.Id, s.Name, s.StartDate, s.EndDate, s.Status))
            .SingleOrDefaultAsync(cancellationToken);

        sprint ??= await db.Sprints
            .AsNoTracking()
            .Where(s => s.SquadId == squadId)
            .OrderByDescending(s => s.EndDate)
            .Select(s => new SquadSprintRow(
                s.Id, s.Name, s.StartDate, s.EndDate, s.Status))
            .FirstOrDefaultAsync(cancellationToken);

        // Active squads show current members.
        // When no current members remain, show the previous members as history.
        var hasCurrentMembers = await db.SquadMembers
            .AnyAsync(
                m => m.SquadId == squadId && m.LeftUtc == null,
                cancellationToken);

        var membershipQuery = db.SquadMembers
            .AsNoTracking()
            .Where(m => m.SquadId == squadId);

        membershipQuery = hasCurrentMembers
            ? membershipQuery.Where(m => m.LeftUtc == null)
            : membershipQuery.Where(m => m.LeftUtc != null);

        var memberships = await membershipQuery
            .OrderBy(m => m.JoinedUtc)
            .Select(m => new SquadMembershipRow(
                m.StudentId, m.Role, m.JoinedUtc, m.LeftUtc))
            .ToListAsync(cancellationToken);

        var studentIds = memberships
            .Select(m => m.StudentId)
            .Distinct()
            .ToList();

        // Load student profiles.
        var students = await db.Students
            .AsNoTracking()
            .Where(s => studentIds.Contains(s.Id))
            .Select(s => new SquadStudentRow(
                s.Id,
                s.User.FullName,
                s.User.Email,
                s.PhotoUrl,
                s.Gender,
                s.Grade,
                s.ClassName,
                s.TotalXp,
                s.StreakDays,
                s.LastActiveDate,
                s.User.LastLoginUtc))
            .ToDictionaryAsync(s => s.Id, cancellationToken);

        // Load tasks from the selected sprint.
        var sprintTasks = sprint is null
            ? new List<SquadSprintTaskRow>()
            : await db.SquadTasks
                .AsNoTracking()
                .Where(t => t.SprintId == sprint.Id)
                .Select(t => new SquadSprintTaskRow(
                    t.AssigneeStudentId, t.Status))
                .ToListAsync(cancellationToken);

        // Load the students' active learning tracks.
        var tracks = await db.StudentTracks
            .AsNoTracking()
            .Where(t =>
                studentIds.Contains(t.StudentId) &&
                t.Status == StudentTrackStatus.Active)
            .OrderBy(t => t.Track.SortOrder)
            .Select(t => new SquadStudentTrackRow(
                t.StudentId,
                t.TrackId,
                t.Track.Code,
                t.Track.Name,
                t.Level))
            .ToListAsync(cancellationToken);

        // Load their current mentors.
        var mentors = await db.MentorAssignments
            .AsNoTracking()
            .Where(a =>
                studentIds.Contains(a.StudentId) &&
                a.EndedUtc == null)
            .Select(a => new SquadStudentMentorRow(
                a.StudentId,
                a.TrackId,
                a.Mentor.Id,
                a.Mentor.FullName,
                a.Mentor.PhotoUrl))
            .ToListAsync(cancellationToken);

        var members = new List<AdminSquadStudentDto>();

        foreach (var membership in memberships)
        {
            if (!students.TryGetValue(membership.StudentId, out var student))
                continue;

            var assignedTasks = sprintTasks
                .Where(t => t.AssigneeStudentId == membership.StudentId)
                .ToList();

            var tasksDone = assignedTasks.Count(
                t => t.Status == SquadTaskStatus.Done);

            var studentTracks = tracks
                .Where(t => t.StudentId == membership.StudentId)
                .Select(t =>
                {
                    var mentor = mentors.FirstOrDefault(
                        m => m.StudentId == student.Id &&
                             m.TrackId == t.TrackId);

                    return new AdminStudentTrackDto(
                        t.TrackId,
                        t.Code,
                        t.Name,
                        t.Level,
                        mentor is null
                            ? null
                            : new AdminPersonDto(
                                mentor.Id,
                                mentor.FullName,
                                mentor.PhotoUrl));
                })
                .ToList();

            members.Add(new AdminSquadStudentDto(
                student.Id,
                student.FullName,
                student.Email,
                student.PhotoUrl,
                student.Gender,
                student.Grade,
                student.ClassName,
                student.TotalXp,
                student.StreakDays,
                student.LastActiveDate,
                student.LastLoginUtc,
                membership.Role.ToString(),
                membership.JoinedUtc,
                membership.LeftUtc,
                tasksDone,
                assignedTasks.Count,
                Sprint.CalculateProgressPercent(
                    tasksDone, assignedTasks.Count),
                studentTracks));
        }

        AdminSquadSprintDto? sprintDto = null;

        if (sprint is not null)
        {
            var tasksDone = sprintTasks.Count(
                t => t.Status == SquadTaskStatus.Done);

            sprintDto = new AdminSquadSprintDto(
                sprint.Id,
                sprint.Name,
                sprint.StartDate,
                sprint.EndDate,
                sprint.Status,
                tasksDone,
                sprintTasks.Count,
                Sprint.CalculateProgressPercent(
                    tasksDone, sprintTasks.Count));
        }

        return new AdminSquadDetailDto(squad, sprintDto, members);
    }

    private sealed record SquadSprintRow(
        Guid Id,
        string Name,
        DateOnly StartDate,
        DateOnly EndDate,
        SprintStatus Status);

    private sealed record SquadMembershipRow(
        Guid StudentId,
        SquadRole Role,
        DateTime JoinedUtc,
        DateTime? LeftUtc);

    private sealed record SquadStudentRow(
        Guid Id,
        string FullName,
        string Email,
        string? PhotoUrl,
        Gender? Gender,
        int? Grade,
        string? ClassName,
        int TotalXp,
        int StreakDays,
        DateOnly? LastActiveDate,
        DateTime? LastLoginUtc);

    private sealed record SquadSprintTaskRow(
        Guid? AssigneeStudentId,
        SquadTaskStatus Status);

    private sealed record SquadStudentTrackRow(
        Guid StudentId,
        Guid TrackId,
        string Code,
        string Name,
        TrackLevel Level);

    private sealed record SquadStudentMentorRow(
        Guid StudentId,
        Guid TrackId,
        Guid Id,
        string FullName,
        string? PhotoUrl);
    // ---------- Mentors ----------

    public async Task<AdminMentorsPageDto> GetMentorsAsync(Guid? mentorId, DateTime nowUtc, CancellationToken cancellationToken)
    {
        // A mentor who signed up is listed only once the admin approved the account (on the Approvals page until then).
        var mentors = await db.Mentors.AsNoTracking()
            .Where(m => mentorId == null || m.Id == mentorId)
            .Where(m => !db.Users.Any(u => u.Id == m.Id && (u.Status == UserStatus.PendingEmailConfirmation
                || u.Status == UserStatus.PendingApproval || u.Status == UserStatus.Rejected)))
            .OrderBy(m => m.Track.SortOrder).ThenBy(m => m.FullName)
            .Select(m => new { m.Id, m.FullName, m.Title, m.PhotoUrl, m.Track.Code, TrackName = m.Track.Name, m.Rating, m.YearsOfExperience, m.IsActive })
            .ToListAsync(cancellationToken);
        var ids = mentors.Select(m => m.Id).ToList();

        var students = (await db.MentorAssignments.AsNoTracking()
                .Where(a => a.EndedUtc == null && ids.Contains(a.MentorId))
                .GroupBy(a => a.MentorId)
                .Select(g => new { MentorId = g.Key, Count = g.Count() })
                .ToListAsync(cancellationToken))
            .ToDictionary(x => x.MentorId, x => x.Count);
        var squads = (await db.Squads.AsNoTracking()
                .Where(s => s.MonitorId != null && ids.Contains(s.MonitorId.Value) && s.ProjectStatus != ProjectStatus.Completed)
                .Select(s => new { MonitorId = s.MonitorId!.Value, s.Name })
                .ToListAsync(cancellationToken))
            .ToLookup(s => s.MonitorId, s => s.Name);
        var emails = (await db.Users.AsNoTracking()
                .Where(u => u.Role == UserRole.Mentor && ids.Contains(u.Id))
                .Select(u => new { u.Id, u.Email })
                .ToListAsync(cancellationToken))
            .ToDictionary(u => u.Id, u => u.Email);
        var upcoming = await db.MentorSessions.CountAsync(
            s => s.CancelledUtc == null && s.StartsUtc >= nowUtc && (mentorId == null || s.MentorId == mentorId), cancellationToken);

        var list = mentors.Select(m => new AdminMentorDto(
            m.Id, m.FullName, m.Title, m.PhotoUrl, emails.GetValueOrDefault(m.Id), m.Code, m.TrackName,
            students.GetValueOrDefault(m.Id), squads[m.Id].Count(), squads[m.Id].Order().ToList(), m.Rating, m.YearsOfExperience, m.IsActive)).ToList();

        var stats = new AdminMentorStatsDto(
            list.Count,
            list.Count(m => m.IsActive),
            upcoming,
            list.Count == 0 ? 0 : Math.Round(list.Average(m => m.Rating), 1, MidpointRounding.AwayFromZero));
        return new AdminMentorsPageDto(stats, list);
    }

    // ---------- Tracks ----------

    public async Task<AdminTracksPageDto> GetTracksAsync(CancellationToken cancellationToken)
    {
        var tracks = await db.Tracks.AsNoTracking().OrderBy(t => t.SortOrder)
            .Select(t => new { t.Id, t.Code, t.Name })
            .ToListAsync(cancellationToken);
        var learners = await db.StudentTracks.AsNoTracking()
            .Where(t => t.Status == StudentTrackStatus.Active)
            .Select(t => new { t.TrackId, t.StudentId })
            .ToListAsync(cancellationToken);
        var lessons = await db.Lessons.AsNoTracking()
            .Select(l => new { l.Id, l.Module.TrackId })
            .ToListAsync(cancellationToken);
        var passed = await db.LessonProgress.AsNoTracking()
            .Where(p => p.CompletedUtc != null)
            .Select(p => new { p.StudentId, p.LessonId })
            .ToListAsync(cancellationToken);
        var roles = await db.SquadMembers.AsNoTracking()
            .Where(m => m.LeftUtc == null)
            .Select(m => new { m.SquadId, m.Role })
            .ToListAsync(cancellationToken);
        var activeSprints = await db.Sprints.CountAsync(s => s.Status == SprintStatus.Active, cancellationToken);

        var lessonTrack = lessons.ToDictionary(l => l.Id, l => l.TrackId);
        var passedByStudentTrack = passed
            .Where(p => lessonTrack.ContainsKey(p.LessonId))
            .GroupBy(p => (p.StudentId, TrackId: lessonTrack[p.LessonId]))
            .ToDictionary(g => g.Key, g => g.Count());

        var list = tracks.Select(t =>
        {
            var students = learners.Where(l => l.TrackId == t.Id).Select(l => l.StudentId).Distinct().ToList();
            var lessonCount = lessons.Count(l => l.TrackId == t.Id);
            var progress = students.Count == 0 || lessonCount == 0
                ? 0m
                : Math.Round(students.Average(s => Math.Min(passedByStudentTrack.GetValueOrDefault((s, t.Id)), lessonCount) * 100m / lessonCount),
                    1, MidpointRounding.AwayFromZero);
            var squads = Enum.TryParse<SquadRole>(t.Code, ignoreCase: true, out var role)
                ? roles.Where(r => r.Role == role).Select(r => r.SquadId).Distinct().Count()
                : 0;
            return new AdminTrackDto(t.Id, t.Code, t.Name, students.Count, squads, progress);
        }).ToList();

        var withStudents = list.Where(t => t.Students > 0).ToList();
        var stats = new AdminTrackStatsDto(
            list.Count,
            activeSprints,
            withStudents.Count == 0 ? 0 : Math.Round(withStudents.Average(t => t.Progress), 1, MidpointRounding.AwayFromZero),
            withStudents.Count == 0 ? null : list.OrderByDescending(t => t.Students).First().Name);
        return new AdminTracksPageDto(stats, list);
    }

    // ---------- Writes ----------

    public Task<Student?> FindStudentAsync(Guid studentId, CancellationToken cancellationToken) =>
        db.Students.SingleOrDefaultAsync(s => s.Id == studentId, cancellationToken);

    public Task<Squad?> FindSquadAsync(Guid squadId, CancellationToken cancellationToken) =>
        db.Squads.SingleOrDefaultAsync(s => s.Id == squadId, cancellationToken);

    public Task<Mentor?> FindMentorAsync(Guid mentorId, CancellationToken cancellationToken) =>
        db.Mentors.SingleOrDefaultAsync(m => m.Id == mentorId, cancellationToken);

    public Task<Track?> FindTrackAsync(string code, CancellationToken cancellationToken) =>
        db.Tracks.SingleOrDefaultAsync(t => t.Code == code, cancellationToken);

    public Task<bool> EmailExistsAsync(string normalizedEmail, CancellationToken cancellationToken) =>
        db.Users.AnyAsync(u => u.Email == normalizedEmail, cancellationToken);

    public async Task<IReadOnlyList<User>> GetAdminsAsync(CancellationToken cancellationToken) =>
        await db.Users.AsNoTracking().Where(u => u.Role == UserRole.Admin).ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<AdminApprovalDto>> GetApprovalsAsync(CancellationToken cancellationToken)
    {
        var users = await db.Users.AsNoTracking()
            .Where(u => u.Status == UserStatus.PendingApproval)
            .OrderBy(u => u.CreatedUtc)
            .Select(u => new { u.Id, u.Role, u.FullName, u.Email, u.Phone, u.CreatedUtc })
            .ToListAsync(cancellationToken);
        var ids = users.Select(u => u.Id).ToList();
        var mentors = await db.Mentors.AsNoTracking()
            .Where(m => ids.Contains(m.Id))
            .Select(m => new { m.Id, m.Track.Code, TrackName = m.Track.Name, m.Title, m.YearsOfExperience })
            .ToDictionaryAsync(m => m.Id, cancellationToken);
        var teachers = (await db.Teachers.AsNoTracking()
                .Where(t => ids.Contains(t.Id))
                .Include(t => t.School)
                .ToListAsync(cancellationToken))
            .ToDictionary(t => t.Id);

        return users.Select(u =>
        {
            var m = mentors.GetValueOrDefault(u.Id);
            var t = teachers.GetValueOrDefault(u.Id);
            return new AdminApprovalDto(u.Id, u.Role, u.FullName, u.Email, u.Phone, u.CreatedUtc,
                m?.Code, m?.TrackName, m?.Title, m?.YearsOfExperience,
                t?.SchoolId, t?.School.Name, t?.SubjectList() ?? [], t?.GradeList() ?? []);
        }).ToList();
    }

    public Task<User?> FindUserAsync(Guid userId, CancellationToken cancellationToken) =>
        db.Users.SingleOrDefaultAsync(u => u.Id == userId, cancellationToken);

    public async Task<IReadOnlyList<Guid>> GetMentorTrackIdsAsync(Guid mentorId, CancellationToken cancellationToken)
    {
        var own = await db.Mentors.Where(m => m.Id == mentorId).Select(m => m.TrackId).ToListAsync(cancellationToken);
        var added = await db.MentorTracks.Where(t => t.MentorId == mentorId).OrderBy(t => t.AddedUtc).Select(t => t.TrackId).ToListAsync(cancellationToken);
        return own.Concat(added).Distinct().ToList();
    }

    public Task<bool> IsLearningTrackAsync(Guid studentId, Guid trackId, CancellationToken cancellationToken) =>
        db.StudentTracks.AnyAsync(t => t.StudentId == studentId && t.TrackId == trackId && t.Status == StudentTrackStatus.Active, cancellationToken);

    public Task<MentorAssignment?> FindOpenAssignmentAsync(Guid studentId, Guid trackId, CancellationToken cancellationToken) =>
        db.MentorAssignments.SingleOrDefaultAsync(a => a.StudentId == studentId && a.TrackId == trackId && a.EndedUtc == null, cancellationToken);

    public void Add(object entity) => db.Add(entity);
    /**/
    public Task<Track?> FindTrackByIdAsync(
    Guid trackId,
    CancellationToken cancellationToken) =>
    db.Tracks.SingleOrDefaultAsync(
        t => t.Id == trackId,
        cancellationToken);

    public Task<bool> TrackHasLessonsAsync(
        Guid trackId,
        CancellationToken cancellationToken) =>
        db.Lessons.AnyAsync(
            l => l.Module.TrackId == trackId,
            cancellationToken);

    public async Task<bool> HasTrackReferencesAsync(
        Guid trackId,
        CancellationToken cancellationToken)
    {
        if (await db.Students.AnyAsync(
                s => s.ActiveTrackId == trackId,
                cancellationToken))
            return true;

        if (await db.StudentTracks.AnyAsync(
                s => s.TrackId == trackId,
                cancellationToken))
            return true;

        if (await db.Mentors.AnyAsync(
                m => m.TrackId == trackId,
                cancellationToken))
            return true;

        if (await db.TrackVideos.AnyAsync(
                v => v.TrackId == trackId,
                cancellationToken))
            return true;

        if (await db.TrackQuizQuestions.AnyAsync(
                q => q.TrackId == trackId,
                cancellationToken))
            return true;

        if (await db.TrackQuizAttempts.AnyAsync(
                a => a.TrackId == trackId,
                cancellationToken))
            return true;

        if (await db.Modules.AnyAsync(
                m => m.TrackId == trackId,
                cancellationToken))
            return true;

        if (await db.JobPostings.AnyAsync(
                j => j.TrackId == trackId,
                cancellationToken))
            return true;

        if (await db.DiscoveryRecommendations.AnyAsync(
                r => r.TrackId == trackId,
                cancellationToken))
            return true;

        return false;
    }

}
