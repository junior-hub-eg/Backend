using System.Reflection;
using System.Text.RegularExpressions;
using JuniorHub.Application.Abstractions;
using JuniorHub.Application.Admin;
using JuniorHub.Application.Common;
using JuniorHub.Application.Common.Xlsx;
using JuniorHub.Application.MentorArea;
using JuniorHub.Application.Teachers;

namespace JuniorHub.Application.Reports;

public static class ReportErrors
{
    public static readonly Error NotYourClass = new("NOT_YOUR_CLASS", "You do not teach this class.", ErrorType.Forbidden);

    public static Error UnknownTrack => Error.Validation(new Dictionary<string, string[]> { ["trackCode"] = ["There is no such track."] });
}

// ---------- Admin ----------

/// <summary>The admin's trends: the whole platform, or the students of one track.</summary>
public sealed class GetAdminTrendsHandler(IReportsReader reader, TimeProvider clock)
{
    public async Task<Result<TrendsDto>> HandleAsync(DateOnly? from, DateOnly? to, string? trackCode, CancellationToken cancellationToken)
    {
        var loaded = await LoadAsync(reader, clock, from, to, trackCode, cancellationToken);
        return loaded.IsSuccess ? loaded.Value!.Trends : loaded.Error!;
    }

    internal static async Task<Result<(ReportWindow Window, TrendsDto Trends, Guid? TrackId)>> LoadAsync(
        IReportsReader reader, TimeProvider clock, DateOnly? from, DateOnly? to, string? trackCode, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        var window = ReportWindow.Parse(from, to, DateOnly.FromDateTime(now));
        if (!window.IsSuccess) return window.Error!;
        Guid? trackId = null;
        if (!string.IsNullOrWhiteSpace(trackCode))
        {
            trackId = await reader.FindTrackIdAsync(trackCode.Trim(), cancellationToken);
            if (trackId is null) return ReportErrors.UnknownTrack;
        }
        var w = window.Value!;
        var events = await reader.GetAdminEventsAsync(w.PreviousFromUtc, w.ToUtc, trackId, now, cancellationToken);
        return (w, ReportMetrics.Build(ReportMetrics.Admin, w, events), trackId);
    }
}

/// <summary>The admin's Excel report: Summary, Trends, Tracks, Squads, Mentors and System.</summary>
public sealed class ExportAdminReportHandler(IReportsReader reader, IAdminRepository admin, ISystemReportReader system, TimeProvider clock)
{
    public async Task<Result<ReportFile>> HandleAsync(DateOnly? from, DateOnly? to, string? trackCode, string? lang, CancellationToken cancellationToken)
    {
        var language = ReportLanguage.IsArabic(lang);
        if (!language.IsSuccess) return language.Error!;
        var ar = language.Value;
        var loaded = await GetAdminTrendsHandler.LoadAsync(reader, clock, from, to, trackCode, cancellationToken);
        if (!loaded.IsSuccess) return loaded.Error!;
        var (_, trends, trackId) = loaded.Value;
        var now = clock.GetUtcNow().UtcDateTime;
        string T(string en, string a) => ReportLanguage.T(ar, en, a);

        var tracksPage = await admin.GetTracksAsync(cancellationToken);
        var tracks = tracksPage.Tracks.Where(t => trackId is null || t.Id == trackId).ToList();
        var tracksSheet = new XlsxSheet(T("Tracks", "المسارات"),
        [
            new(T("Track", "المسار")), new(T("Code", "الرمز")), new(T("Students", "الطلاب"), XlsxFormat.Integer),
            new(T("Squads", "الفرق"), XlsxFormat.Integer), new(T("Progress", "التقدّم"), XlsxFormat.Percent),
        ]);
        foreach (var t in tracks.OrderByDescending(t => t.Students)) tracksSheet.Add(t.Name, t.Code, t.Students, t.Squads, t.Progress / 100m);

        var squadsSheet = new XlsxSheet(T("Squads", "الفرق"),
        [
            new(T("Squad", "الفريق")), new(T("Project", "المشروع")), new(T("Level", "المستوى")), new(T("Status", "الحالة")),
            new(T("Monitor", "المشرف")), new(T("Students", "الطلاب"), XlsxFormat.Integer), new(T("Capacity", "السعة"), XlsxFormat.Integer),
            new(T("Progress", "التقدّم"), XlsxFormat.Percent),
        ]);
        foreach (var s in (await admin.GetSquadsAsync(null, cancellationToken)).OrderBy(s => s.Name))
            squadsSheet.Add(s.Name, s.ProjectTitle, ReportWords.Of(ar, s.Level.ToString()), ReportWords.Of(ar, s.Status.ToString()),
                s.Monitor?.FullName ?? "", s.Students, s.Capacity, s.Progress / 100m);

        var mentorsPage = await admin.GetMentorsAsync(null, now, cancellationToken);
        var trackCodes = tracks.Select(t => t.Code).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var mentorsSheet = new XlsxSheet(T("Mentors", "المرشدون"),
        [
            new(T("Mentor", "المرشد")), new(T("Track", "المسار")), new(T("Students", "الطلاب"), XlsxFormat.Integer),
            new(T("Squads", "الفرق"), XlsxFormat.Integer), new(T("Rating", "التقييم"), XlsxFormat.Decimal), new(T("Active", "نشط")),
        ]);
        foreach (var m in mentorsPage.Mentors.Where(m => trackId is null || trackCodes.Contains(m.TrackCode)).OrderBy(m => m.FullName))
            mentorsSheet.Add(m.FullName, m.TrackName, m.Students, m.MonitoredSquads, m.Rating, m.IsActive ? T("Yes", "نعم") : T("No", "لا"));

        var sheets = new List<XlsxSheet>
        {
            ReportSheets.Summary(ar, ReportMetrics.Admin, trends),
            ReportSheets.Trends(ar, ReportMetrics.Admin, trends),
            tracksSheet, squadsSheet, mentorsSheet,
            SystemSheet.Build(ar, await system.GetAsync(now, cancellationToken)),
        };
        return ReportSheets.File("junior-hub-report", DateOnly.FromDateTime(now), sheets, ar);
    }
}

/// <summary>Every number of the system report, one row each: section, metric, value.</summary>
internal static partial class SystemSheet
{
    private static readonly Dictionary<string, string> Arabic = new()
    {
        ["Users"] = "المستخدمون", ["Students"] = "الطلاب", ["Learning"] = "التعلّم", ["Mentorship"] = "الإرشاد", ["Squads"] = "الفرق",
        ["Teaching"] = "التدريس", ["Recruitment"] = "التوظيف", ["Platform"] = "المنصة",
        ["Total"] = "الإجمالي", ["ByRole"] = "حسب الدور", ["ByStatus"] = "حسب الحالة", ["NewLast30Days"] = "الجدد خلال 30 يومًا",
        ["ActiveLast7Days"] = "النشطون خلال 7 أيام", ["ActiveLast30Days"] = "النشطون خلال 30 يومًا", ["Independent"] = "مستقلون",
        ["InSchools"] = "في المدارس", ["WithoutTrack"] = "بلا مسار", ["AverageXp"] = "متوسط نقاط الخبرة", ["LongestStreak"] = "أطول سلسلة أيام",
        ["ByTrack"] = "حسب المسار", ["ByLevel"] = "حسب المستوى", ["ByGender"] = "حسب الجنس", ["Tracks"] = "المسارات", ["Lessons"] = "الدروس",
        ["LessonsCompleted"] = "الدروس المكتملة", ["LessonsCompletedLast30Days"] = "الدروس المكتملة خلال 30 يومًا", ["LevelExams"] = "اختبارات المستوى",
        ["TrackQuizzes"] = "اختبارات المسار", ["BadgesEarned"] = "الشارات المكتسبة", ["XpAwarded"] = "نقاط الخبرة الممنوحة", ["Mentors"] = "المرشدون",
        ["ActiveMentors"] = "المرشدون النشطون", ["AverageRating"] = "متوسط التقييم", ["StudentsWithMentor"] = "طلاب لديهم مرشد",
        ["StudentsWithoutMentor"] = "طلاب بلا مرشد", ["PendingChangeRequests"] = "طلبات تغيير معلّقة", ["SessionsUpcoming"] = "الجلسات القادمة",
        ["SessionsCompleted"] = "الجلسات المكتملة", ["SessionsNoShow"] = "جلسات لم يحضرها الطالب", ["SessionsCancelled"] = "الجلسات الملغاة",
        ["Feedbacks"] = "الآراء", ["Messages"] = "الرسائل", ["CurrentMembers"] = "الأعضاء الحاليون", ["AverageSize"] = "متوسط حجم الفريق",
        ["WithoutMonitor"] = "بلا مشرف", ["UseCases"] = "حالات الاستخدام", ["TasksTotal"] = "إجمالي المهام", ["TasksDone"] = "المهام المنجزة",
        ["Schools"] = "المدارس", ["Teachers"] = "المعلمون", ["Classes"] = "الصفوف", ["Assignments"] = "الواجبات", ["Submissions"] = "التسليمات",
        ["Graded"] = "المصحّحة", ["WaitingForGrade"] = "بانتظار التصحيح", ["Questions"] = "الأسئلة", ["QuestionsOpen"] = "الأسئلة المفتوحة",
        ["Jobs"] = "الوظائف", ["Applications"] = "الطلبات", ["ApplicationsByStatus"] = "الطلبات حسب الحالة", ["Certificates"] = "الشهادات",
        ["Notifications"] = "الإشعارات", ["UnreadNotifications"] = "الإشعارات غير المقروءة", ["Announcements"] = "الإعلانات",
        ["PendingApprovals"] = "الموافقات المعلّقة", ["AssistantConversations"] = "محادثات المساعد",
    };

    public static XlsxSheet Build(bool ar, SystemReportDto report)
    {
        string Name(string key)
        {
            if (ar && Arabic.TryGetValue(key, out var a)) return a;
            var en = Words().Replace(key, " $1").Trim();
            return en.Length == 0 ? key : char.ToUpperInvariant(en[0]) + en[1..].ToLowerInvariant();
        }

        var sheet = new XlsxSheet(ReportLanguage.T(ar, "System", "النظام"),
            [new(ReportLanguage.T(ar, "Section", "القسم")), new(ReportLanguage.T(ar, "Metric", "المؤشر")), new(ReportLanguage.T(ar, "Value", "القيمة"))]);
        foreach (var section in typeof(SystemReportDto).GetProperties(BindingFlags.Public | BindingFlags.Instance))
        {
            var part = section.GetValue(report);
            if (part is null || section.PropertyType == typeof(DateTime)) continue;
            foreach (var prop in section.PropertyType.GetProperties(BindingFlags.Public | BindingFlags.Instance))
            {
                var value = prop.GetValue(part);
                switch (value)
                {
                    case IEnumerable<CountDto> counts:
                        foreach (var count in counts)
                            sheet.Add(Name(section.Name), $"{Name(prop.Name)}: {ReportWords.Of(ar, count.Key)}", new XlsxCell(count.Count, XlsxFormat.Integer));
                        break;
                    case int or long:
                        sheet.Add(Name(section.Name), Name(prop.Name), new XlsxCell(value, XlsxFormat.Integer));
                        break;
                    case decimal or double:
                        sheet.Add(Name(section.Name), Name(prop.Name), new XlsxCell(value, XlsxFormat.Decimal));
                        break;
                }
            }
        }
        return sheet;
    }

    [GeneratedRegex("(?<!^)([A-Z]|(?<![0-9])[0-9]+)")]
    private static partial Regex Words();
}

/// <summary>Arabic for the status and level words that appear in the sheets' cells.</summary>
internal static class ReportWords
{
    private static readonly Dictionary<string, string> Arabic = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Beginner"] = "مبتدئ", ["Intermediate"] = "متوسط", ["Advanced"] = "متقدّم",
        ["Waiting"] = "بانتظار الأعضاء", ["Active"] = "نشط", ["InReview"] = "قيد المراجعة", ["Completed"] = "مكتمل",
        ["Planned"] = "مخطط", ["Closed"] = "مغلق", ["InProgress"] = "قيد التنفيذ",
        ["Student"] = "طالب", ["Mentor"] = "مرشد", ["Teacher"] = "معلم", ["Admin"] = "مسؤول", ["Parent"] = "ولي أمر",
        ["Male"] = "ذكر", ["Female"] = "أنثى", ["None"] = "غير محدد",
    };

    public static string Of(bool ar, string word) => ar && Arabic.TryGetValue(word, out var a) ? a : word;
}

// ---------- Monitor ----------

internal static class MonitorReport
{
    public static async Task<Result<(ReportWindow Window, TrendsDto Trends, IReadOnlyList<Guid> Squads)>> LoadAsync(
        IReportsReader reader, ICurrentMentor mentor, TimeProvider clock, Guid? squadId, DateOnly? from, DateOnly? to, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        var window = ReportWindow.Parse(from, to, DateOnly.FromDateTime(now));
        if (!window.IsSuccess) return window.Error!;
        IReadOnlyList<Guid> squads;
        if (squadId is { } id)
        {
            var (exists, monitor) = await reader.GetSquadMonitorAsync(id, cancellationToken);
            if (!exists) return MentorAreaErrors.SquadNotFound;
            if (monitor != mentor.Id) return MentorAreaErrors.NotYourSquad;
            squads = [id];
        }
        else squads = await reader.GetMonitoredSquadIdsAsync(mentor.Id, cancellationToken);

        var w = window.Value!;
        var events = await reader.GetMentorEventsAsync(mentor.Id, squads, squadId is null, w.PreviousFromUtc, w.ToUtc, now, cancellationToken);
        return (w, ReportMetrics.Build(ReportMetrics.Mentor, w, events), squads);
    }
}

/// <summary>The monitor's trends: one squad of theirs, or all of them.</summary>
public sealed class GetMonitorTrendsHandler(IReportsReader reader, ICurrentMentor mentor, TimeProvider clock)
{
    public async Task<Result<TrendsDto>> HandleAsync(Guid? squadId, DateOnly? from, DateOnly? to, CancellationToken cancellationToken)
    {
        var loaded = await MonitorReport.LoadAsync(reader, mentor, clock, squadId, from, to, cancellationToken);
        return loaded.IsSuccess ? loaded.Value!.Trends : loaded.Error!;
    }
}

/// <summary>The monitor's Excel report: Summary, Trends, Members and Sprints.</summary>
public sealed class ExportMonitorReportHandler(IReportsReader reader, ICurrentMentor mentor, TimeProvider clock)
{
    public async Task<Result<ReportFile>> HandleAsync(Guid? squadId, DateOnly? from, DateOnly? to, string? lang, CancellationToken cancellationToken)
    {
        var language = ReportLanguage.IsArabic(lang);
        if (!language.IsSuccess) return language.Error!;
        var ar = language.Value;
        var loaded = await MonitorReport.LoadAsync(reader, mentor, clock, squadId, from, to, cancellationToken);
        if (!loaded.IsSuccess) return loaded.Error!;
        var (window, trends, squads) = loaded.Value;
        string T(string en, string a) => ReportLanguage.T(ar, en, a);

        var members = new XlsxSheet(T("Members", "الأعضاء"),
        [
            new(T("Student", "الطالب")), new(T("Squad", "الفريق")), new(T("Role", "الدور")),
            new(T("Tasks done", "المهام المنجزة"), XlsxFormat.Integer), new(T("Story points", "نقاط القصة"), XlsxFormat.Integer),
            new(T("XP", "نقاط الخبرة"), XlsxFormat.Integer), new(T("Last active", "آخر نشاط"), XlsxFormat.Date),
            new(T("Average review score", "متوسط درجة التقييم"), XlsxFormat.Decimal), new(T("Reviews submitted", "التقييمات المرسلة"), XlsxFormat.Integer),
        ]);
        foreach (var m in await reader.GetMonitorMembersAsync(squads, window.FromUtc, window.ToUtc, cancellationToken))
            members.Add(m.FullName, m.SquadName, m.Role, m.TasksDone, m.StoryPoints, m.TotalXp, m.LastActiveDate, m.AverageReviewScore, m.ReviewsSubmitted);

        var sprints = new XlsxSheet(T("Sprints", "السباقات"),
        [
            new(T("Squad", "الفريق")), new(T("Sprint", "السباق")), new(T("Start", "البداية"), XlsxFormat.Date), new(T("End", "النهاية"), XlsxFormat.Date),
            new(T("Status", "الحالة")), new(T("Tasks done", "المهام المنجزة"), XlsxFormat.Integer), new(T("Tasks", "المهام"), XlsxFormat.Integer),
            new(T("Points done", "النقاط المنجزة"), XlsxFormat.Integer), new(T("Points", "النقاط"), XlsxFormat.Integer),
            new(T("Progress", "التقدّم"), XlsxFormat.Percent),
        ]);
        foreach (var s in await reader.GetMonitorSprintsAsync(squads, window.From, window.To, cancellationToken))
            sprints.Add(s.SquadName, s.SprintName, s.StartDate, s.EndDate, ReportWords.Of(ar, s.Status), s.TasksDone, s.TasksTotal, s.PointsDone, s.PointsTotal,
                s.TasksTotal == 0 ? 0m : Math.Round((decimal)s.TasksDone / s.TasksTotal, 4));

        var sheets = new List<XlsxSheet>
        {
            ReportSheets.Summary(ar, ReportMetrics.Mentor, trends), ReportSheets.Trends(ar, ReportMetrics.Mentor, trends), members, sprints,
        };
        return ReportSheets.File("junior-hub-squad-report", DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime), sheets, ar);
    }
}

// ---------- Teacher ----------

internal sealed record TeacherReportData(ReportWindow Window, TrendsDto Trends, ClassFacts Facts, IReadOnlyList<MetricEvent> Events);

internal static class TeacherReport
{
    public static async Task<Result<TeacherReportData>> LoadAsync(
        TeacherScopeLoader scopes, ITeachingRepository teaching, IReportsReader reader, TimeProvider clock,
        Guid? classId, DateOnly? from, DateOnly? to, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        var window = ReportWindow.Parse(from, to, DateOnly.FromDateTime(now));
        if (!window.IsSuccess) return window.Error!;
        var scope = await scopes.LoadAsync(cancellationToken);
        if (!scope.IsSuccess) return scope.Error!;
        var classes = scope.Value!.Classes.Where(c => classId == null || c.Id == classId).ToList();
        if (classId is not null && classes.Count == 0) return ReportErrors.NotYourClass;

        var w = window.Value!;
        var facts = await ClassFacts.LoadAsync(teaching, classes, now, cancellationToken, scope.Value.Teacher.SubjectList());
        var students = facts.Roster.Select(r => r.StudentId).Distinct().ToList();
        var events = new List<MetricEvent>(await reader.GetLearningEventsAsync(students, w.PreviousFromUtc, w.ToUtc, cancellationToken));
        var assignments = facts.Assignments.ToDictionary(a => a.Id);
        foreach (var s in facts.Submissions)
        {
            if (!assignments.TryGetValue(s.AssignmentId, out var a)) continue;
            events.Add(new MetricEvent("assignmentsSubmitted", s.SubmittedUtc, s.StudentId));
            if (s.IsGraded && a.MaxPoints > 0) events.Add(new MetricEvent("averageScore", s.GradedUtc!.Value, s.StudentId, ClassFacts.Percent(s, a)));
        }
        return new TeacherReportData(w, ReportMetrics.Build(ReportMetrics.Teacher, w, events), facts, events);
    }
}

/// <summary>The teacher's trends: one class of theirs, or all of them.</summary>
public sealed class GetTeacherTrendsHandler(TeacherScopeLoader scopes, ITeachingRepository teaching, IReportsReader reader, TimeProvider clock)
{
    public async Task<Result<TrendsDto>> HandleAsync(Guid? classId, DateOnly? from, DateOnly? to, CancellationToken cancellationToken)
    {
        var loaded = await TeacherReport.LoadAsync(scopes, teaching, reader, clock, classId, from, to, cancellationToken);
        return loaded.IsSuccess ? loaded.Value!.Trends : loaded.Error!;
    }
}

/// <summary>The teacher's Excel report: Summary, Trends, Students and Assignments.</summary>
public sealed class ExportTeacherReportHandler(TeacherScopeLoader scopes, ITeachingRepository teaching, IReportsReader reader, TimeProvider clock)
{
    public async Task<Result<ReportFile>> HandleAsync(Guid? classId, DateOnly? from, DateOnly? to, string? lang, CancellationToken cancellationToken)
    {
        var language = ReportLanguage.IsArabic(lang);
        if (!language.IsSuccess) return language.Error!;
        var ar = language.Value;
        var loaded = await TeacherReport.LoadAsync(scopes, teaching, reader, clock, classId, from, to, cancellationToken);
        if (!loaded.IsSuccess) return loaded.Error!;
        var (window, trends, facts, events) = loaded.Value!;
        string T(string en, string a) => ReportLanguage.T(ar, en, a);
        var inWindow = events.Where(e => e.AtUtc >= window.FromUtc && e.AtUtc < window.ToUtc).ToList();
        var lessons = inWindow.Where(e => e.Metric == "lessonsPassed").GroupBy(e => e.Who).ToDictionary(g => g.Key!.Value, g => g.Count());
        var classNames = facts.Classes.ToDictionary(c => c.Id, c => c.Name);

        var students = new XlsxSheet(T("Students", "الطلاب"),
        [
            new(T("Student", "الطالب")), new(T("Class", "الصف")), new(T("Lessons passed", "الدروس المجتازة"), XlsxFormat.Integer),
            new(T("Assignments submitted", "الواجبات المسلّمة"), XlsxFormat.Integer), new(T("Assignments", "الواجبات"), XlsxFormat.Integer),
            new(T("Average score (%)", "متوسط الدرجة (%)"), XlsxFormat.Decimal), new(T("Last active", "آخر نشاط"), XlsxFormat.DateTime),
        ]);
        foreach (var r in facts.Roster.OrderBy(r => classNames.GetValueOrDefault(r.ClassId)).ThenBy(r => r.FullName))
        {
            var mine = facts.AssignmentsOf(r.ClassId).Select(a => a.Id).ToHashSet();
            var submitted = facts.Submissions.Count(s => s.StudentId == r.StudentId && mine.Contains(s.AssignmentId)
                && s.SubmittedUtc >= window.FromUtc && s.SubmittedUtc < window.ToUtc);
            students.Add(r.FullName, classNames.GetValueOrDefault(r.ClassId), lessons.GetValueOrDefault(r.StudentId), submitted, mine.Count,
                facts.Mastery(r.ClassId, r.StudentId), facts.LastActivity.TryGetValue(r.StudentId, out var last) ? last : null);
        }

        var assignments = new XlsxSheet(T("Assignments", "الواجبات"),
        [
            new(T("Assignment", "الواجب")), new(T("Class", "الصف")), new(T("Subject", "المادة")), new(T("Opens", "يبدأ"), XlsxFormat.Date),
            new(T("Due", "موعد التسليم"), XlsxFormat.Date), new(T("Max points", "الدرجة القصوى"), XlsxFormat.Integer),
            new(T("Students", "الطلاب"), XlsxFormat.Integer), new(T("Submitted", "المسلّمة"), XlsxFormat.Integer),
            new(T("Graded", "المصحّحة"), XlsxFormat.Integer), new(T("Average score (%)", "متوسط الدرجة (%)"), XlsxFormat.Decimal),
        ]);
        foreach (var a in facts.Assignments.Where(a => a.OpenUtc < window.ToUtc && a.DueUtc >= window.FromUtc).OrderBy(a => a.DueUtc))
        {
            var subs = facts.Submissions.Where(s => s.AssignmentId == a.Id).ToList();
            var graded = subs.Where(s => s.IsGraded && a.MaxPoints > 0).Select(s => ClassFacts.Percent(s, a)).ToList();
            assignments.Add(a.Title, classNames.GetValueOrDefault(a.ClassId), a.Subject.ToString(), DateOnly.FromDateTime(a.OpenUtc), DateOnly.FromDateTime(a.DueUtc),
                a.MaxPoints, facts.StudentsOf(a.ClassId).Count(), subs.Count, graded.Count, graded.Count == 0 ? null : Math.Round(graded.Average(), 1));
        }

        var sheets = new List<XlsxSheet>
        {
            ReportSheets.Summary(ar, ReportMetrics.Teacher, trends), ReportSheets.Trends(ar, ReportMetrics.Teacher, trends), students, assignments,
        };
        return ReportSheets.File("junior-hub-class-report", DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime), sheets, ar);
    }
}
