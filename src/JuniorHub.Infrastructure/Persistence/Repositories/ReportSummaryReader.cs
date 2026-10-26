using JuniorHub.Application.Common;
using JuniorHub.Application.Reports;
using JuniorHub.Application.Teachers;
using JuniorHub.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace JuniorHub.Infrastructure.Persistence.Repositories;

/// <summary>
/// The numbers of the scheduled report emails (26 Oct 2026). Counts of things that happened are given for the period and
/// the one before; numbers that only exist now (reviews waiting, upcoming sessions, inactive students) have no previous value.
/// </summary>
internal sealed class ReportSummaryReader(JuniorHubDbContext db) : IReportSummaryReader
{
    private readonly ITeachingRepository _teaching = new TeachingRepository(db);

    public const int InactiveDays = 7;

    Task<IReadOnlyList<ReportMetric>> IReportSummaryReader.GetAsync(ReportRecipient recipient, ReportPeriod p, DateTime nowUtc, CancellationToken ct) =>
        recipient.Role switch
        {
            UserRole.Admin => AdminAsync(p.PreviousFromUtc, p.FromUtc, p.ToUtc, ct),
            UserRole.Mentor => MentorAsync(recipient.Id, p.PreviousFromUtc, p.FromUtc, p.ToUtc, nowUtc, ct),
            UserRole.Teacher => TeacherAsync(recipient.Id, p.PreviousFromUtc, p.FromUtc, p.ToUtc, ct),
            _ => Task.FromResult<IReadOnlyList<ReportMetric>>([]),
        };

    public async Task<IReadOnlyList<ReportMetric>> AdminAsync(DateTime previousFromUtc, DateTime fromUtc, DateTime toUtc, CancellationToken ct)
    {
        var p = new ReportPeriod(previousFromUtc, fromUtc, toUtc);
        Task<int> ActiveStudents(DateTime from, DateTime to) =>
            db.ActivityEvents.Where(e => e.CreatedUtc >= from && e.CreatedUtc < to).Select(e => e.StudentId).Distinct().CountAsync(ct);
        Task<int> NewStudents(DateTime from, DateTime to) =>
            db.Users.CountAsync(u => u.Role == UserRole.Student && u.CreatedUtc >= from && u.CreatedUtc < to, ct);
        Task<int> Lessons(DateTime from, DateTime to) =>
            db.LessonProgress.CountAsync(l => l.CompletedUtc >= from && l.CompletedUtc < to, ct);
        Task<int> Tasks(DateTime from, DateTime to) =>
            db.SquadTasks.CountAsync(t => t.Status == SquadTaskStatus.Done && t.CompletedUtc >= from && t.CompletedUtc < to, ct);
        Task<int> Submissions(DateTime from, DateTime to) =>
            db.SquadMembers.CountAsync(m => m.SubmittedUtc >= from && m.SubmittedUtc < to, ct);
        Task<int> Sessions(DateTime from, DateTime to) =>
            db.MentorSessions.CountAsync(s => s.CancelledUtc == null && !s.IsNoShow && s.StartsUtc >= from && s.StartsUtc < to, ct);
        Task<int> Certificates(DateTime from, DateTime to) =>
            db.TrackCertificates.CountAsync(c => c.IssuedUtc >= from && c.IssuedUtc < to, ct);

        // Requests waiting for the admin at a moment: mentor changes and mentor tracks asked before and not decided by then,
        // plus accounts waiting for approval (they have no decision time, so those are the ones still waiting).
        async Task<int> Pending(DateTime at) =>
            await db.MentorChangeRequests.CountAsync(r => r.CreatedUtc < at && (r.DecidedUtc == null || r.DecidedUtc >= at), ct)
            + await db.MentorTrackRequests.CountAsync(r => r.CreatedUtc < at && (r.DecidedUtc == null || r.DecidedUtc >= at), ct)
            + await db.Users.CountAsync(u => u.Status == UserStatus.PendingApproval && u.CreatedUtc < at, ct);

        return
        [
            await MetricAsync("activeStudents", ActiveStudents, p),
            await MetricAsync("newStudents", NewStudents, p),
            await MetricAsync("lessonsPassed", Lessons, p),
            await MetricAsync("squadTasksDone", Tasks, p),
            await MetricAsync("submissions", Submissions, p),
            await MetricAsync("mentorSessionsCompleted", Sessions, p),
            new ReportMetric("pendingRequests", await Pending(p.ToUtc), await Pending(p.FromUtc)),
            await MetricAsync("certificatesIssued", Certificates, p),
        ];
    }

    public async Task<IReadOnlyList<ReportMetric>> MentorAsync(
        Guid mentorId, DateTime previousFromUtc, DateTime fromUtc, DateTime toUtc, DateTime nowUtc, CancellationToken ct)
    {
        var p = new ReportPeriod(previousFromUtc, fromUtc, toUtc);
        var squadIds = await db.Squads.Where(s => s.MonitorId == mentorId).Select(s => s.Id).ToListAsync(ct);
        var memberIds = await db.SquadMembers.Where(m => squadIds.Contains(m.SquadId) && m.LeftUtc == null).Select(m => m.StudentId).Distinct()
            .ToListAsync(ct);
        var menteeIds = await db.MentorAssignments.Where(a => a.MentorId == mentorId && a.EndedUtc == null).Select(a => a.StudentId).Distinct()
            .ToListAsync(ct);
        var students = memberIds.Union(menteeIds).ToList();

        var tasks = db.SquadTasks.Where(t => t.Status == SquadTaskStatus.Done
            && db.Sprints.Any(s => s.Id == t.SprintId && squadIds.Contains(s.SquadId)));
        Task<int> TasksDone(DateTime from, DateTime to) => tasks.CountAsync(t => t.CompletedUtc >= from && t.CompletedUtc < to, ct);
        Task<int> Points(DateTime from, DateTime to) => tasks.Where(t => t.CompletedUtc >= from && t.CompletedUtc < to).SumAsync(t => t.StoryPoints, ct);
        Task<int> ActiveMembers(DateTime from, DateTime to) => db.ActivityEvents
            .Where(e => memberIds.Contains(e.StudentId) && e.CreatedUtc >= from && e.CreatedUtc < to).Select(e => e.StudentId).Distinct().CountAsync(ct);

        var reviewsWaiting = await db.Squads.CountAsync(s => s.MonitorId == mentorId && s.ProjectStatus == ProjectStatus.InReview, ct);
        var upcoming = await db.MentorSessions.CountAsync(s => s.MentorId == mentorId && s.CancelledUtc == null
            && s.StartsUtc >= nowUtc && s.StartsUtc < nowUtc.AddDays(7), ct);
        var (today, _) = SchoolCalendar.FromUtc(nowUtc);
        var activeSince = today.AddDays(-InactiveDays);
        var inactive = await db.Students.CountAsync(s => students.Contains(s.Id) && (s.LastActiveDate == null || s.LastActiveDate <= activeSince), ct);

        return
        [
            await MetricAsync("tasksDone", TasksDone, p),
            await MetricAsync("storyPoints", Points, p),
            await MetricAsync("activeMembers", ActiveMembers, p),
            new ReportMetric("reviewsWaiting", reviewsWaiting, null),
            new ReportMetric("upcomingSessions", upcoming, null),
            new ReportMetric("inactiveStudents", inactive, null),
        ];
    }

    public async Task<IReadOnlyList<ReportMetric>> TeacherAsync(Guid teacherId, DateTime previousFromUtc, DateTime fromUtc, DateTime toUtc, CancellationToken ct)
    {
        var p = new ReportPeriod(previousFromUtc, fromUtc, toUtc);
        var teacher = await _teaching.GetTeacherAsync(teacherId, ct);
        if (teacher is null) return [];
        var classes = await _teaching.GetClassesAsync(teacher.SchoolId, teacher.GradeList(), ct);
        var roster = await _teaching.GetRosterAsync(classes.Select(ClassKey.Of).ToList(), ct);
        var students = roster.Select(r => r.StudentId).Distinct().ToList();
        var classIds = classes.Select(c => c.Id).ToList();
        var subjects = teacher.SubjectList();
        // The class's assignments of the teacher's subjects (the other subjects belong to the class's other teachers).
        var assignments = (await db.Assignments.AsNoTracking().Where(a => classIds.Contains(a.ClassId)).ToListAsync(ct))
            .Where(a => subjects.Count == 0 || subjects.Contains(a.Subject)).ToDictionary(a => a.Id);
        var assignmentIds = assignments.Keys.ToList();
        var submissions = await db.AssignmentSubmissions.AsNoTracking().Where(s => assignmentIds.Contains(s.AssignmentId)).ToListAsync(ct);

        Task<int> Active(DateTime from, DateTime to) => db.ActivityEvents
            .Where(e => students.Contains(e.StudentId) && e.CreatedUtc >= from && e.CreatedUtc < to).Select(e => e.StudentId).Distinct().CountAsync(ct);
        Task<int> Lessons(DateTime from, DateTime to) =>
            db.LessonProgress.CountAsync(l => students.Contains(l.StudentId) && l.CompletedUtc >= from && l.CompletedUtc < to, ct);
        int Submitted(DateTime from, DateTime to) => submissions.Count(s => s.SubmittedUtc >= from && s.SubmittedUtc < to);
        // Waiting for a grade at a moment: handed in before it and not graded by then.
        int Waiting(DateTime at) => submissions.Count(s => s.SubmittedUtc < at && (s.GradedUtc == null || s.GradedUtc >= at));
        decimal? Average(DateTime from, DateTime to)
        {
            var scores = submissions.Where(s => s.Score != null && s.GradedUtc >= from && s.GradedUtc < to)
                .Select(s => assignments[s.AssignmentId].MaxPoints > 0 ? s.Score!.Value * 100m / assignments[s.AssignmentId].MaxPoints : s.Score!.Value)
                .ToList();
            return scores.Count == 0 ? null : Math.Round(scores.Average(), 1);
        }

        return
        [
            await MetricAsync("classActiveStudents", Active, p),
            await MetricAsync("classLessonsPassed", Lessons, p),
            new ReportMetric("assignmentsSubmitted", Submitted(p.FromUtc, p.ToUtc), Submitted(p.PreviousFromUtc, p.FromUtc)),
            new ReportMetric("waitingForGrade", Waiting(p.ToUtc), Waiting(p.FromUtc)),
            new ReportMetric("averageScore", Average(p.FromUtc, p.ToUtc), Average(p.PreviousFromUtc, p.FromUtc), IsPercent: true),
        ];
    }

    private static async Task<ReportMetric> MetricAsync(string key, Func<DateTime, DateTime, Task<int>> count, ReportPeriod p) =>
        new(key, await count(p.FromUtc, p.ToUtc), await count(p.PreviousFromUtc, p.FromUtc));
}
