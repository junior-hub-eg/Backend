using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using JuniorHub.Application.Abstractions;
using JuniorHub.Application.Common;
using JuniorHub.Application.Mentorship;
using JuniorHub.Application.Platform;
using JuniorHub.Application.TeachingAi;
using JuniorHub.Domain.Enums;
using JuniorHub.Domain.Mentorship;
using JuniorHub.Domain.Teaching;

namespace JuniorHub.Application.Teachers;

public static class TeacherWorkspaceErrors
{
    public static readonly Error EventNotFound = new("EVENT_NOT_FOUND", "We could not find this event in your calendar.", ErrorType.NotFound);
    public static readonly Error SlugTaken = new("BOOKING_LINK_TAKEN", "Another teacher uses this booking link. Choose another one.", ErrorType.Conflict);

    public static Error Field(string field, string message) => Error.Validation(new Dictionary<string, string[]> { [field] = [message] });
}

/// <summary>
/// Who a teacher may reach: the students of their classes. Loads the scope and the class facts once for the pages of the
/// teacher design (26 Oct 2026).
/// </summary>
internal static class TeacherReach
{
    public static RosterRow? Student(ClassFacts facts, Guid studentId) => facts.Roster.FirstOrDefault(r => r.StudentId == studentId);

    public static string Text(string? text, int max) => (text ?? "").Trim() is var t && t.Length > max ? t[..max] : t;
}

/// <summary>
/// The competency matrix: grammar topics for Arabic teachers (the coach's progress), otherwise the graded assignments
/// of the classes, by title, oldest first.
/// </summary>
internal sealed class Competencies
{
    private readonly ClassFacts facts;
    private readonly Dictionary<(Guid Student, string Topic), GrammarProgress> grammar;

    private Competencies(string basis, IReadOnlyList<ProgressColumnDto> columns, ClassFacts facts, IReadOnlyList<GrammarProgress> grammar)
    {
        Basis = basis;
        Columns = columns;
        this.facts = facts;
        this.grammar = grammar.ToDictionary(g => (g.StudentId, g.TopicKey));
    }

    public string Basis { get; }
    public IReadOnlyList<ProgressColumnDto> Columns { get; }

    public static async Task<Competencies> LoadAsync(
        TeacherScope scope, ClassFacts facts, string? basis, ITeacherWorkspaceRepository workspace, ITeachingAiRepository grammarRepo,
        DateTime now, CancellationToken ct)
    {
        var useGrammar = basis is not null
            ? basis.Equals("Grammar", StringComparison.OrdinalIgnoreCase)
            : scope.Teacher.SubjectList().Contains(SchoolSubject.Language);
        if (useGrammar)
        {
            var topics = await GrammarCatalog.LoadAsync(grammarRepo, now, ct);
            var progress = await workspace.GetGrammarProgressAsync(facts.Roster.Select(r => r.StudentId).Distinct().ToList(), ct);
            return new Competencies("Grammar", topics.Select(t => new ProgressColumnDto(t.Key, t.TitleAr)).ToList(), facts, progress);
        }

        var columns = facts.Assignments.Where(a => a.DueUtc <= now || facts.Submissions.Any(s => s.AssignmentId == a.Id && s.IsGraded))
            .GroupBy(a => a.Title).OrderBy(g => g.Min(a => a.DueUtc)).Take(8)
            .Select(g => new ProgressColumnDto(g.Key, g.Key)).ToList();
        return new Competencies("Subjects", columns, facts, []);
    }

    public decimal? Score(RosterRow student, ProgressColumnDto column)
    {
        if (Basis == "Grammar")
        {
            if (!grammar.TryGetValue((student.StudentId, column.Key), out var g)) return null;
            if (g.QuickCheckScore is { } quick) return quick * 100m / GrammarStatus.QuickCheckQuestions;
            var tries = g.RightSentences + g.WrongSentences;
            return tries == 0 ? null : ClassFacts.Round(g.RightSentences * 100m / tries);
        }

        var assignment = facts.AssignmentsOf(student.ClassId).FirstOrDefault(a => a.Title == column.Key);
        if (assignment is null) return null;
        var submission = facts.Submission(assignment.Id, student.StudentId);
        return submission is { IsGraded: true } ? ClassFacts.Percent(submission, assignment) : assignment.DueUtc <= facts.Now ? 0 : null;
    }

    public IReadOnlyList<decimal?> Scores(RosterRow student) => Columns.Select(c => Score(student, c)).ToList();

    public decimal? Mastery(RosterRow student) =>
        Basis == "Grammar" ? ClassFacts.Average(Scores(student).Where(s => s is not null).Select(s => s!.Value)) : facts.Mastery(student.ClassId, student.StudentId);

    public IReadOnlyList<CompetencyDto> Of(RosterRow student) =>
        Columns.Select(c => (c.Title, Score: Score(student, c))).Where(x => x.Score is not null)
            .Select(x => new CompetencyDto(x.Title, x.Score!.Value)).ToList();
}

// ---------- Messages ----------

/// <summary>GET teacher/messages: class channels, direct conversations with the students, and the numbers on top.</summary>
public sealed class GetTeacherMessagesHandler(
    TeacherScopeLoader scopes, ITeachingRepository teaching, ITeacherWorkspaceRepository workspace, IMonitorDashboardRepository messages,
    ICurrentTeacher current, TimeProvider clock)
{
    public async Task<Result<TeacherMessagesDto>> HandleAsync(CancellationToken cancellationToken)
    {
        var scope = await scopes.LoadAsync(cancellationToken);
        if (!scope.IsSuccess) return scope.Error!;
        var classes = scope.Value!.Classes;
        var now = clock.GetUtcNow().UtcDateTime;
        var facts = await ClassFacts.LoadAsync(teaching, classes, now, cancellationToken, scope.Value.Teacher.SubjectList());

        var channelMessages = await workspace.GetChannelMessagesAsync(classes.Select(c => c.Id).ToList(), 500, cancellationToken);
        var names = await workspace.GetUserNamesAsync(channelMessages.Select(m => m.SenderId).Distinct().ToList(), cancellationToken);
        var channels = classes.Select(c =>
        {
            var mine = channelMessages.Where(m => m.ClassId == c.Id).ToList();
            var last = mine.FirstOrDefault();
            return new ChannelSummaryDto(c.Id, c.Name, c.Grade, facts.StudentsOf(c.Id).Count(), last?.Text,
                last is null ? null : names.GetValueOrDefault(last.SenderId), last?.CreatedUtc, mine.Count);
        }).OrderByDescending(c => c.LastUtc ?? DateTime.MinValue).ThenBy(c => c.Name).ToList();

        var all = await messages.GetConversationsForUserAsync(current.Id, cancellationToken);
        var direct = facts.Roster.GroupBy(r => r.StudentId).Select(g => g.First()).Select(r =>
        {
            var thread = all.Where(m => m.SenderId == r.StudentId || m.RecipientId == r.StudentId).OrderByDescending(m => m.CreatedUtc).ToList();
            var last = thread.FirstOrDefault();
            return new DirectSummaryDto(r.StudentId, r.FullName, r.PhotoUrl, r.Gender, r.ClassId, classes.First(c => c.Id == r.ClassId).Name,
                facts.Mastery(r.ClassId, r.StudentId), facts.Status(r.ClassId, r.StudentId), last?.Text, last?.CreatedUtc,
                thread.Count(m => m.RecipientId == current.Id && m.ReadUtc is null));
        }).OrderByDescending(d => d.LastUtc ?? DateTime.MinValue).ThenBy(d => d.FullName).ToList();

        var questions = await teaching.GetQuestionsAsync(classes.Select(c => c.Id).ToList(), openOnly: true, cancellationToken);
        var today = now.Date;
        var events = await workspace.GetEventsAsync(current.Id, today, today.AddDays(14), cancellationToken);
        var next = events.Where(e => e.EndUtc > now).OrderBy(e => e.StartUtc).FirstOrDefault();

        var stats = new TeacherMessagesStatsDto(
            direct.Sum(d => d.Unread), questions.Count, events.Count(e => e.StartUtc < today.AddDays(1)),
            next?.StartUtc, next?.Title, AverageReplyMinutes(all, current.Id));
        return new TeacherMessagesDto(stats, channels, direct);
    }

    /// <summary>Minutes from a student's message to the teacher's next reply, over the replies of the last 30 days.</summary>
    internal static int? AverageReplyMinutes(IReadOnlyList<DirectMessage> all, Guid teacherId)
    {
        var minutes = new List<double>();
        foreach (var thread in all.GroupBy(m => m.SenderId == teacherId ? m.RecipientId : m.SenderId))
        {
            DateTime? waiting = null;
            foreach (var m in thread.OrderBy(m => m.CreatedUtc))
            {
                if (m.SenderId != teacherId) waiting ??= m.CreatedUtc;
                else if (waiting is { } since)
                {
                    if (m.CreatedUtc > DateTime.UtcNow.AddDays(-30)) minutes.Add((m.CreatedUtc - since).TotalMinutes);
                    waiting = null;
                }
            }
        }
        return minutes.Count == 0 ? null : (int)Math.Round(minutes.Average());
    }
}

/// <summary>
/// GET teacher/messages/students/{id}: the conversation, marked read, with the student's panel. An admin looking at the
/// teacher's messages leaves it unread (markRead false).
/// </summary>
public sealed class GetStudentThreadHandler(
    TeacherScopeLoader scopes, ITeachingRepository teaching, ITeacherWorkspaceRepository workspace, ITeachingAiRepository grammar,
    IMonitorDashboardRepository messages, ICurrentTeacher current, TimeProvider clock)
{
    public async Task<Result<StudentThreadDto>> HandleAsync(Guid studentId, CancellationToken cancellationToken, bool markRead = true)
    {
        var scope = await scopes.LoadAsync(cancellationToken);
        if (!scope.IsSuccess) return scope.Error!;
        var now = clock.GetUtcNow().UtcDateTime;
        var facts = await ClassFacts.LoadAsync(teaching, scope.Value!.Classes, now, cancellationToken, scope.Value.Teacher.SubjectList());
        if (TeacherReach.Student(facts, studentId) is not { } student) return TeachingErrors.StudentNotInClass;

        if (markRead) await messages.MarkMessagesReadAsync(current.Id, studentId, now, cancellationToken);
        var thread = await messages.GetMessagesBetweenAsync(current.Id, studentId, cancellationToken);
        var teacherName = scope.Value.Teacher.User.FullName;
        var competencies = await Competencies.LoadAsync(scope.Value, facts, null, workspace, grammar, now, cancellationToken);
        var deliverables = facts.AssignmentsOf(student.ClassId).Where(a => a.OpenUtc <= now).OrderByDescending(a => a.DueUtc).Take(4)
            .Select(a =>
            {
                var s = facts.Submission(a.Id, studentId);
                return new TeacherDeliverableDto(a.Id, a.Title, StatusOf.For(a, s, now), s?.Score, a.MaxPoints, a.DueUtc);
            }).ToList();

        return new StudentThreadDto(student.StudentId, student.FullName, student.PhotoUrl, student.Gender, student.ClassId,
            scope.Value.Class(student.ClassId)!.Name, student.Email, competencies.Mastery(student), facts.Status(student.ClassId, studentId),
            facts.Attendance(studentId), competencies.Of(student).OrderByDescending(c => c.Percent).Take(3).ToList(), deliverables,
            thread.OrderBy(m => m.CreatedUtc).Select(m => new ThreadMessageDto(m.Id, m.SenderId,
                m.SenderId == current.Id ? teacherName : student.FullName, m.SenderId == current.Id ? "Teacher" : "Student",
                m.SenderId == current.Id, m.Text, m.CreatedUtc, false)).ToList());
    }
}

/// <summary>POST teacher/messages/students/{id}: a direct message; the student is notified.</summary>
public sealed class SendTeacherMessageHandler(
    TeacherScopeLoader scopes, ITeachingRepository teaching, IMonitorDashboardRepository messages, IUnitOfWork unitOfWork,
    NotificationService notifications, ICurrentTeacher current, TimeProvider clock)
{
    public async Task<Result<ThreadMessageDto>> HandleAsync(Guid studentId, PostMessageRequest request, CancellationToken cancellationToken)
    {
        var text = TeacherReach.Text(request.Text, 2000);
        if (text.Length == 0) return TeacherWorkspaceErrors.Field("text", "Write a message.");
        var scope = await scopes.LoadAsync(cancellationToken);
        if (!scope.IsSuccess) return scope.Error!;
        var now = clock.GetUtcNow().UtcDateTime;
        var roster = await teaching.GetRosterAsync(scope.Value!.Classes.Select(ClassKey.Of).ToList(), cancellationToken);
        if (!roster.Any(r => r.StudentId == studentId)) return TeachingErrors.StudentNotInClass;

        var message = new DirectMessage(current.Id, studentId, "Teacher", text, now);
        messages.AddDirectMessage(message);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        var name = scope.Value.Teacher.User.FullName;
        await notifications.SendAsync(studentId, NotificationType.TeacherMessage, "/learner/dashboard", name,
            $"رسالة جديدة من {name}", $"New message from {name}", cancellationToken);
        return new ThreadMessageDto(message.Id, current.Id, name, "Teacher", true, message.Text, message.CreatedUtc, false);
    }
}

/// <summary>GET teacher/messages/classes/{id}: the class channel, oldest first (the last 200).</summary>
public sealed class GetChannelHandler(TeacherScopeLoader scopes, ITeachingRepository teaching, ITeacherWorkspaceRepository workspace, ICurrentTeacher current)
{
    public async Task<Result<ChannelThreadDto>> HandleAsync(Guid classId, CancellationToken cancellationToken)
    {
        var scope = await scopes.LoadAsync(cancellationToken);
        if (!scope.IsSuccess) return scope.Error!;
        if (scope.Value!.Class(classId) is not { } schoolClass) return TeachingErrors.ClassNotFound;
        var roster = await teaching.GetRosterAsync([ClassKey.Of(schoolClass)], cancellationToken);
        return await Channels.ThreadAsync(workspace, schoolClass, roster.Count, current.Id, cancellationToken);
    }
}

/// <summary>POST teacher/messages/classes/{id}: a message in the class channel.</summary>
public sealed class PostChannelMessageHandler(
    TeacherScopeLoader scopes, ITeacherWorkspaceRepository workspace, IUnitOfWork unitOfWork, ICurrentTeacher current, TimeProvider clock)
{
    public async Task<Result<ThreadMessageDto>> HandleAsync(Guid classId, PostMessageRequest request, CancellationToken cancellationToken)
    {
        var text = TeacherReach.Text(request.Text, 2000);
        if (text.Length == 0) return TeacherWorkspaceErrors.Field("text", "Write a message.");
        var scope = await scopes.LoadAsync(cancellationToken);
        if (!scope.IsSuccess) return scope.Error!;
        if (scope.Value!.Class(classId) is null) return TeachingErrors.ClassNotFound;

        var message = new ClassChannelMessage
        {
            ClassId = classId, SenderId = current.Id, SenderRole = "Teacher", Text = text, CreatedUtc = clock.GetUtcNow().UtcDateTime,
        };
        workspace.Add(message);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return new ThreadMessageDto(message.Id, current.Id, scope.Value.Teacher.User.FullName, "Teacher", true, text, message.CreatedUtc, false);
    }
}

/// <summary>POST teacher/broadcast: one message to a class (or every class) channel, and a notification to each student.</summary>
public sealed class BroadcastHandler(
    TeacherScopeLoader scopes, ITeachingRepository teaching, ITeacherWorkspaceRepository workspace, IUnitOfWork unitOfWork,
    NotificationService notifications, ICurrentTeacher current, TimeProvider clock)
{
    public async Task<Result<BroadcastResultDto>> HandleAsync(BroadcastRequest request, CancellationToken cancellationToken)
    {
        var text = TeacherReach.Text(request.Text, 2000);
        if (text.Length == 0) return TeacherWorkspaceErrors.Field("text", "Write the message.");
        var scope = await scopes.LoadAsync(cancellationToken);
        if (!scope.IsSuccess) return scope.Error!;
        var classes = scope.Value!.Classes.Where(c => request.ClassId is null || c.Id == request.ClassId).ToList();
        if (classes.Count == 0) return TeachingErrors.ClassNotFound;

        var now = clock.GetUtcNow().UtcDateTime;
        foreach (var c in classes)
            workspace.Add(new ClassChannelMessage { ClassId = c.Id, SenderId = current.Id, SenderRole = "Teacher", Text = text, IsBroadcast = true, CreatedUtc = now });
        await unitOfWork.SaveChangesAsync(cancellationToken);

        var name = scope.Value.Teacher.User.FullName;
        var students = (await teaching.GetRosterAsync(classes.Select(ClassKey.Of).ToList(), cancellationToken)).Select(r => r.StudentId).Distinct().ToList();
        var preview = text.Length > 120 ? text[..120] + "…" : text;
        await notifications.SendToManyAsync(students, NotificationType.ClassBroadcast, "/learner/dashboard", preview,
                $"{name}: {preview}", $"{name}: {preview}", cancellationToken);
        return new BroadcastResultDto(classes.Count, students.Count);
    }
}

internal static class Channels
{
    public static async Task<ChannelThreadDto> ThreadAsync(
        ITeacherWorkspaceRepository workspace, SchoolClass schoolClass, int students, Guid viewerId, CancellationToken ct)
    {
        var list = (await workspace.GetChannelMessagesAsync([schoolClass.Id], 200, ct)).OrderBy(m => m.CreatedUtc).ToList();
        var names = await workspace.GetUserNamesAsync(list.Select(m => m.SenderId).Distinct().ToList(), ct);
        return new ChannelThreadDto(schoolClass.Id, schoolClass.Name, students, list.Select(m => new ThreadMessageDto(
            m.Id, m.SenderId, names.GetValueOrDefault(m.SenderId) ?? "", m.SenderRole, m.SenderId == viewerId, m.Text, m.CreatedUtc, m.IsBroadcast)).ToList());
    }
}

// ---------- Calendar ----------

internal static class Calendar
{
    public const int MaxDays = 62;

    public static (DateOnly From, DateOnly To) Range(DateOnly? from, DateOnly? to, DateTime now)
    {
        var today = DateOnly.FromDateTime(now);
        var monday = today.AddDays(-(((int)today.DayOfWeek + 6) % 7));
        var start = from ?? monday;
        var end = to ?? start.AddDays(7);
        if (end <= start) end = start.AddDays(1);
        if (end.DayNumber - start.DayNumber > MaxDays) end = start.AddDays(MaxDays);
        return (start, end);
    }

    public static DateTime Utc(DateOnly day) => day.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);

    public static Error? Validate(SaveEventRequest r, TeacherScope scope, IReadOnlyList<RosterRow> roster)
    {
        if (r.Kind is null || !TeacherEventKinds.All.Contains(r.Kind)) return TeacherWorkspaceErrors.Field("kind", "Choose the kind of event.");
        if (string.IsNullOrWhiteSpace(r.Title) || r.Title.Trim().Length > 150) return TeacherWorkspaceErrors.Field("title", "Write a title (up to 150 characters).");
        if (r.StartUtc is not { } start || r.EndUtc is not { } end || end <= start) return TeacherWorkspaceErrors.Field("endUtc", "The event must end after it starts.");
        if (end - start > TimeSpan.FromHours(12)) return TeacherWorkspaceErrors.Field("endUtc", "An event is up to 12 hours long.");
        if (r.ClassId is { } classId && scope.Class(classId) is null) return TeachingErrors.ClassNotFound;
        if (r.StudentId is { } studentId && !roster.Any(x => x.StudentId == studentId)) return TeachingErrors.StudentNotInClass;
        if (r.Kind == TeacherEventKinds.OneOnOne && r.StudentId is null) return TeacherWorkspaceErrors.Field("studentId", "Choose the student of the 1-on-1.");
        return null;
    }

    public static void Apply(TeacherEvent e, SaveEventRequest r)
    {
        e.Kind = r.Kind!;
        e.Title = r.Title!.Trim();
        e.Notes = string.IsNullOrWhiteSpace(r.Notes) ? null : TeacherReach.Text(r.Notes, 1000);
        e.Location = string.IsNullOrWhiteSpace(r.Location) ? null : TeacherReach.Text(r.Location, 200);
        e.ClassId = r.ClassId;
        e.StudentId = r.StudentId;
        e.StartUtc = DateTime.SpecifyKind(r.StartUtc!.Value, DateTimeKind.Utc);
        e.EndUtc = DateTime.SpecifyKind(r.EndUtc!.Value, DateTimeKind.Utc);
    }

    public static CalendarItemDto Item(TeacherEvent e, TeacherScope scope, IReadOnlyList<RosterRow> roster) =>
        new(e.Id, "Event", e.Kind, e.Title, e.Notes, e.Location, e.ClassId, e.ClassId is { } c ? scope.Class(c)?.Name : null,
            e.StudentId, e.StudentId is { } s ? roster.FirstOrDefault(r => r.StudentId == s)?.FullName : null, e.StartUtc, e.EndUtc);

    /// <summary>The students to tell about an event: its student, or its class.</summary>
    public static IEnumerable<Guid> Audience(TeacherEvent e, IReadOnlyList<RosterRow> roster) =>
        e.StudentId is { } s ? [s] : e.ClassId is { } c ? roster.Where(r => r.ClassId == c).Select(r => r.StudentId).Distinct() : [];

    public static async Task NotifyAsync(NotificationService notifications, TeacherEvent e, IReadOnlyList<RosterRow> roster, string teacher, CancellationToken ct)
    {
        var when = e.StartUtc.ToString("ddd d MMM, HH:mm", CultureInfo.InvariantCulture);
        await notifications.SendToManyAsync(Audience(e, roster), NotificationType.ClassEventScheduled, "/learner/dashboard", e.Title,
                $"{teacher} حدد موعد: {e.Title} ({when} UTC)", $"{teacher} scheduled {e.Title} ({when} UTC)", ct);
    }
}

/// <summary>GET teacher/calendar: the teacher's events, the assignments due and the weekly plan in a date range (a week by default).</summary>
public sealed class GetTeacherCalendarHandler(
    TeacherScopeLoader scopes, ITeachingRepository teaching, ITeacherWorkspaceRepository workspace, ICurrentTeacher current,
    SettingsLoader settings, TimeProvider clock)
{
    public async Task<Result<TeacherCalendarDto>> HandleAsync(DateOnly? from, DateOnly? to, CancellationToken cancellationToken)
    {
        var scope = await scopes.LoadAsync(cancellationToken);
        if (!scope.IsSuccess) return scope.Error!;
        var now = clock.GetUtcNow().UtcDateTime;
        var (start, end) = Calendar.Range(from, to, now);
        var (fromUtc, toUtc) = (Calendar.Utc(start), Calendar.Utc(end));
        var classes = scope.Value!.Classes;
        var roster = await teaching.GetRosterAsync(classes.Select(ClassKey.Of).ToList(), cancellationToken);

        var items = (await workspace.GetEventsAsync(current.Id, fromUtc, toUtc, cancellationToken)).Select(e => Calendar.Item(e, scope.Value, roster)).ToList();
        var subjects = scope.Value.Teacher.SubjectList();
        foreach (var a in (await teaching.GetAssignmentsAsync(classes.Select(c => c.Id).ToList(), cancellationToken))
                     .Where(a => subjects.Contains(a.Subject) && a.DueUtc >= fromUtc && a.DueUtc < toUtc))
            items.Add(new CalendarItemDto(a.Id, "Due", "Deadline", a.Title, a.Instructions, null, a.ClassId, scope.Value.Class(a.ClassId)?.Name,
                null, null, a.DueUtc.AddMinutes(-30), a.DueUtc));
        foreach (var p in (await teaching.GetPlanAsync(classes.Select(c => c.Id).ToList(), cancellationToken))
                     .Where(p => subjects.Contains(p.Subject) && p.WeekStart >= start.AddDays(-6) && p.WeekStart < end))
        {
            var day = Calendar.Utc(p.WeekStart < start ? start : p.WeekStart);
            items.Add(new CalendarItemDto(p.Id, "Plan", "Plan", p.Title, p.Notes, null, p.ClassId, scope.Value.Class(p.ClassId)?.Name,
                null, null, day.AddHours(8), day.AddHours(9)));
        }

        var channels = TeacherEventKinds.All.Append("Deadline").Select(kind =>
        {
            var of = items.Where(i => i.Kind == kind).ToList();
            return new CalendarChannelDto(kind, of.Count, ClassFacts.Round((decimal)of.Where(i => i.Source == "Event").Sum(i => (i.EndUtc - i.StartUtc).TotalHours)));
        }).ToList();
        var mine = await settings.LoadAsync(scope.Value, cancellationToken);
        return new TeacherCalendarDto(start, end, items.OrderBy(i => i.StartUtc).ToList(), channels, mine.BookingSlug);
    }
}

/// <summary>POST teacher/calendar/events; the class (or the student of a 1-on-1) is notified.</summary>
public sealed class CreateTeacherEventHandler(
    TeacherScopeLoader scopes, ITeachingRepository teaching, ITeacherWorkspaceRepository workspace, IUnitOfWork unitOfWork,
    NotificationService notifications, ICurrentTeacher current, TimeProvider clock)
{
    public async Task<Result<CalendarItemDto>> HandleAsync(SaveEventRequest request, CancellationToken cancellationToken)
    {
        var scope = await scopes.LoadAsync(cancellationToken);
        if (!scope.IsSuccess) return scope.Error!;
        var roster = await teaching.GetRosterAsync(scope.Value!.Classes.Select(ClassKey.Of).ToList(), cancellationToken);
        if (Calendar.Validate(request, scope.Value, roster) is { } error) return error;

        var e = new TeacherEvent { TeacherId = current.Id, CreatedUtc = clock.GetUtcNow().UtcDateTime };
        Calendar.Apply(e, request);
        if (e.StudentId is { } s && e.ClassId is null) e.ClassId = roster.First(r => r.StudentId == s).ClassId;
        workspace.Add(e);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        await Calendar.NotifyAsync(notifications, e, roster, scope.Value.Teacher.User.FullName, cancellationToken);
        return Calendar.Item(e, scope.Value, roster);
    }
}

/// <summary>PUT teacher/calendar/events/{id}: moves or edits the event; the students are told the new time.</summary>
public sealed class UpdateTeacherEventHandler(
    TeacherScopeLoader scopes, ITeachingRepository teaching, ITeacherWorkspaceRepository workspace, IUnitOfWork unitOfWork,
    NotificationService notifications, ICurrentTeacher current)
{
    public async Task<Result<CalendarItemDto>> HandleAsync(Guid eventId, SaveEventRequest request, CancellationToken cancellationToken)
    {
        var e = await workspace.FindEventAsync(eventId, cancellationToken);
        if (e is null || e.TeacherId != current.Id) return TeacherWorkspaceErrors.EventNotFound;
        var scope = await scopes.LoadAsync(cancellationToken);
        if (!scope.IsSuccess) return scope.Error!;
        var roster = await teaching.GetRosterAsync(scope.Value!.Classes.Select(ClassKey.Of).ToList(), cancellationToken);
        if (Calendar.Validate(request, scope.Value, roster) is { } error) return error;

        var moved = e.StartUtc != request.StartUtc || e.EndUtc != request.EndUtc;
        Calendar.Apply(e, request);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        if (moved) await Calendar.NotifyAsync(notifications, e, roster, scope.Value.Teacher.User.FullName, cancellationToken);
        return Calendar.Item(e, scope.Value, roster);
    }
}

public sealed class DeleteTeacherEventHandler(ITeacherWorkspaceRepository workspace, IUnitOfWork unitOfWork, ICurrentTeacher current)
{
    public async Task<Result<bool>> HandleAsync(Guid eventId, CancellationToken cancellationToken)
    {
        var e = await workspace.FindEventAsync(eventId, cancellationToken);
        if (e is null || e.TeacherId != current.Id) return TeacherWorkspaceErrors.EventNotFound;
        workspace.Remove(e);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return true;
    }
}

/// <summary>GET teacher/calendar.ics: the same range as an iCalendar file, to add to Google or Outlook ("Sync External Calendar").</summary>
public sealed class ExportTeacherCalendarHandler(GetTeacherCalendarHandler calendar)
{
    public async Task<Result<string>> HandleAsync(DateOnly? from, DateOnly? to, CancellationToken cancellationToken)
    {
        var result = await calendar.HandleAsync(from ?? DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-7), to ?? DateOnly.FromDateTime(DateTime.UtcNow).AddDays(55), cancellationToken);
        if (!result.IsSuccess) return result.Error!;
        static string Esc(string? s) => (s ?? "").Replace("\\", "\\\\").Replace(";", "\\;").Replace(",", "\\,").Replace("\r", "").Replace("\n", "\\n");
        static string At(DateTime d) => d.ToString("yyyyMMdd'T'HHmmss'Z'", CultureInfo.InvariantCulture);
        var ics = new StringBuilder("BEGIN:VCALENDAR\r\nVERSION:2.0\r\nPRODID:-//Junior Hub//Teacher calendar//EN\r\nCALSCALE:GREGORIAN\r\n");
        foreach (var i in result.Value!.Items)
            ics.Append("BEGIN:VEVENT\r\n")
                .Append($"UID:{i.Id}-{i.Source}@juniorhub\r\nDTSTAMP:{At(DateTime.UtcNow)}\r\nDTSTART:{At(i.StartUtc)}\r\nDTEND:{At(i.EndUtc)}\r\n")
                .Append($"SUMMARY:{Esc(i.ClassName is null ? i.Title : $"{i.Title} ({i.ClassName})")}\r\n")
                .Append(i.Location is null ? "" : $"LOCATION:{Esc(i.Location)}\r\n")
                .Append(i.Notes is null ? "" : $"DESCRIPTION:{Esc(i.Notes)}\r\n")
                .Append("END:VEVENT\r\n");
        return ics.Append("END:VCALENDAR\r\n").ToString();
    }
}

// ---------- Progress ----------

/// <summary>GET teacher/progress: the competency matrix of a class (or every class), the weakest skills and two students to look at.</summary>
public sealed class GetTeacherProgressHandler(
    TeacherScopeLoader scopes, ITeachingRepository teaching, ITeacherWorkspaceRepository workspace, ITeachingAiRepository grammar,
    IStudentPracticeReader practice, TimeProvider clock)
{
    private const decimal Ready = 75;
    private const decimal Weak = 70;

    public async Task<Result<TeacherProgressDto>> HandleAsync(Guid? classId, string? basis, CancellationToken cancellationToken)
    {
        var scope = await scopes.LoadAsync(cancellationToken);
        if (!scope.IsSuccess) return scope.Error!;
        var classes = scope.Value!.Classes.Where(c => classId == null || c.Id == classId).ToList();
        if (classId is not null && classes.Count == 0) return TeachingErrors.ClassNotFound;

        var now = clock.GetUtcNow().UtcDateTime;
        var facts = await ClassFacts.LoadAsync(teaching, classes, now, cancellationToken, scope.Value.Teacher.SubjectList());
        var competencies = await Competencies.LoadAsync(scope.Value, facts, basis, workspace, grammar, now, cancellationToken);
        var time = await practice.GetAsync(facts.Roster.Select(r => r.StudentId).Distinct().ToList(), cancellationToken);
        int Minutes(Guid id) => (time.GetValueOrDefault(id)?.TimeSeconds ?? 0) / 60;

        var rows = facts.Roster.Select(r => new ProgressRowDto(r.StudentId, r.FullName, r.PhotoUrl, r.Gender, r.ClassId,
                classes.First(c => c.Id == r.ClassId).Name, competencies.Scores(r), competencies.Mastery(r), facts.Status(r.ClassId, r.StudentId),
                Minutes(r.StudentId)))
            .OrderByDescending(r => r.Mastery ?? -1).ThenBy(r => r.FullName).ToList();

        var masteries = rows.Where(r => r.Mastery is not null).Select(r => r.Mastery!.Value).ToList();
        var stats = new ProgressStatsDto(ClassFacts.Average(masteries), masteries.Count(m => m >= Ready), rows.Count,
            rows.Count(r => r.Status == ClassStudentStatus.NeedsAssistance),
            rows.Count == 0 ? 0 : ClassFacts.Round((decimal)rows.Average(r => r.TimeSpentMinutes) / 60m));
        var gaps = competencies.Columns.Select((c, i) => (c.Title, Avg: ClassFacts.Average(rows.Where(r => r.Scores[i] is not null).Select(r => r.Scores[i]!.Value))))
            .Where(x => x.Avg is not null).OrderByDescending(x => x.Avg).Select(x => new CompetencyDto(x.Title, x.Avg!.Value)).ToList();

        SpotlightDto? Spot(ProgressRowDto? row)
        {
            if (row is null) return null;
            var roster = facts.Roster.First(r => r.StudentId == row.StudentId && r.ClassId == row.ClassId);
            var all = competencies.Of(roster);
            return new SpotlightDto(row.StudentId, row.FullName, row.PhotoUrl, row.Gender, row.ClassName, row.Mastery,
                all.Where(c => c.Percent >= Ready).OrderByDescending(c => c.Percent).Take(3).ToList(),
                all.Where(c => c.Percent < Weak).OrderBy(c => c.Percent).Take(3).ToList(), row.TimeSpentMinutes);
        }

        var graded = rows.Where(r => r.Mastery is not null).ToList();
        var top = graded.FirstOrDefault();
        var low = graded.LastOrDefault(r => r.StudentId != top?.StudentId);
        return new TeacherProgressDto(competencies.Basis, competencies.Columns, rows, stats, gaps, Spot(top), Spot(low));
    }
}

// ---------- Nudges ----------

/// <summary>
/// POST teacher/students/{id}/nudge: a reminder about an assignment, a hint, a note to the parent (the student is told
/// too) or a certificate of excellence. Each is kept and reaches the student as a notification.
/// </summary>
public sealed class NudgeStudentHandler(
    TeacherScopeLoader scopes, ITeachingRepository teaching, ITeacherWorkspaceRepository workspace, IUnitOfWork unitOfWork,
    NotificationService notifications, ICurrentTeacher current, TimeProvider clock)
{
    private static readonly string[] Kinds = ["Reminder", "Hint", "Parent", "Certificate"];

    public async Task<Result<NudgeResultDto>> HandleAsync(Guid studentId, NudgeRequest request, CancellationToken cancellationToken)
    {
        var kind = Kinds.FirstOrDefault(k => k.Equals(request.Kind, StringComparison.OrdinalIgnoreCase));
        if (kind is null) return TeacherWorkspaceErrors.Field("kind", "Choose Reminder, Hint, Parent or Certificate.");
        var scope = await scopes.LoadAsync(cancellationToken);
        if (!scope.IsSuccess) return scope.Error!;
        var roster = await teaching.GetRosterAsync(scope.Value!.Classes.Select(ClassKey.Of).ToList(), cancellationToken);
        if (roster.FirstOrDefault(r => r.StudentId == studentId) is not { } student) return TeachingErrors.StudentNotInClass;

        Assignment? assignment = null;
        if (request.AssignmentId is { } assignmentId)
        {
            assignment = await teaching.FindAssignmentAsync(assignmentId, cancellationToken);
            if (assignment is null || assignment.ClassId != student.ClassId || !scope.Value.Teacher.SubjectList().Contains(assignment.Subject))
                return TeachingErrors.AssignmentNotFound;
        }

        var teacher = scope.Value.Teacher.User.FullName;
        var title = assignment?.Title;
        var custom = TeacherReach.Text(request.Text, 500);
        var (type, ar, en) = kind switch
        {
            "Reminder" => (NotificationType.TeacherReminder,
                title is null ? $"تذكير من {teacher}" : $"تذكير من {teacher}: سلّم \"{title}\"",
                title is null ? $"A reminder from {teacher}" : $"{teacher} reminds you to submit \"{title}\""),
            "Hint" => (NotificationType.TeacherHint, $"تلميح من {teacher}", $"A hint from {teacher}"),
            "Parent" => (NotificationType.TeacherReminder, $"{teacher} تواصل مع ولي أمرك بخصوص متابعتك", $"{teacher} contacted your parent about your progress"),
            _ => (NotificationType.CertificateIssued, $"مبروك! {teacher} منحك شهادة تميّز", $"Congratulations! {teacher} gave you a certificate of excellence"),
        };
        if (custom.Length > 0) (ar, en) = ($"{ar}: {custom}", $"{en}: {custom}");

        var parents = kind == "Parent" ? await workspace.GetParentNamesAsync([studentId], cancellationToken) : new Dictionary<Guid, string>();
        var nudge = new StudentNudge
        {
            TeacherId = current.Id, StudentId = studentId, Kind = kind, AssignmentId = assignment?.Id, Text = custom.Length > 0 ? custom : en,
            CreatedUtc = clock.GetUtcNow().UtcDateTime,
        };
        workspace.Add(nudge);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        await notifications.SendAsync(studentId, type, "/learner/dashboard", custom.Length > 0 ? custom : title, ar, en, cancellationToken);
        return new NudgeResultDto(nudge.Id, kind, student.FullName, parents.GetValueOrDefault(studentId), nudge.CreatedUtc);
    }
}

// ---------- Settings ----------

public sealed partial class SettingsLoader(ITeacherWorkspaceRepository workspace, IUnitOfWork unitOfWork, TimeProvider clock)
{
    [GeneratedRegex("^[a-z0-9](?:[a-z0-9-]{1,38}[a-z0-9])$")]
    public static partial Regex Slug();

    /// <summary>The teacher's settings, made with a booking link from their email the first time.</summary>
    public async Task<TeacherSettings> LoadAsync(TeacherScope scope, CancellationToken ct)
    {
        var settings = await workspace.FindSettingsAsync(scope.Teacher.Id, ct);
        if (settings is not null) return settings;
        var local = new string(scope.Teacher.User.Email.Split('@')[0].ToLowerInvariant().Select(c => char.IsAsciiLetterOrDigit(c) ? c : '-').ToArray()).Trim('-');
        var slug = local.Length >= 3 ? local[..Math.Min(local.Length, 30)].Trim('-') : $"teacher-{scope.Teacher.Id.ToString()[..6]}";
        for (var i = 2; await workspace.SlugTakenAsync(slug, scope.Teacher.Id, ct); i++) slug = $"{slug.TrimEnd('0', '1', '2', '3', '4', '5', '6', '7', '8', '9', '-')}-{i}";
        settings = new TeacherSettings { Id = scope.Teacher.Id, BookingSlug = slug, UpdatedUtc = clock.GetUtcNow().UtcDateTime };
        workspace.Add(settings);
        await unitOfWork.SaveChangesAsync(ct);
        return settings;
    }

    public static TeacherSettingsDto Dto(TeacherScope scope, TeacherSettings s) =>
        new(scope.Teacher.User.FullName, scope.Teacher.User.Email, scope.Teacher.School.Name, scope.Teacher.SubjectList(), scope.Teacher.GradeList(),
            s.BookingSlug, s.OfficeLocation, s.NotifyMessages, s.NotifySubmissions, s.NotifyQuestions, s.WeeklyDigest);
}

public sealed class GetTeacherSettingsHandler(TeacherScopeLoader scopes, SettingsLoader settings)
{
    public async Task<Result<TeacherSettingsDto>> HandleAsync(CancellationToken cancellationToken)
    {
        var scope = await scopes.LoadAsync(cancellationToken);
        if (!scope.IsSuccess) return scope.Error!;
        return SettingsLoader.Dto(scope.Value!, await settings.LoadAsync(scope.Value!, cancellationToken));
    }
}

public sealed class UpdateTeacherSettingsHandler(
    TeacherScopeLoader scopes, SettingsLoader settings, ITeacherWorkspaceRepository workspace, IUnitOfWork unitOfWork, TimeProvider clock)
{
    public async Task<Result<TeacherSettingsDto>> HandleAsync(UpdateTeacherSettingsRequest request, CancellationToken cancellationToken)
    {
        var scope = await scopes.LoadAsync(cancellationToken);
        if (!scope.IsSuccess) return scope.Error!;
        var s = await settings.LoadAsync(scope.Value!, cancellationToken);
        if (request.BookingSlug is not null)
        {
            var slug = request.BookingSlug.Trim().ToLowerInvariant();
            if (!SettingsLoader.Slug().IsMatch(slug))
                return TeacherWorkspaceErrors.Field("bookingSlug", "Use 3 to 40 small English letters, digits and dashes.");
            if (await workspace.SlugTakenAsync(slug, s.Id, cancellationToken)) return TeacherWorkspaceErrors.SlugTaken;
            s.BookingSlug = slug;
        }
        if (request.OfficeLocation is not null) s.OfficeLocation = string.IsNullOrWhiteSpace(request.OfficeLocation) ? null : TeacherReach.Text(request.OfficeLocation, 200);
        s.NotifyMessages = request.NotifyMessages ?? s.NotifyMessages;
        s.NotifySubmissions = request.NotifySubmissions ?? s.NotifySubmissions;
        s.NotifyQuestions = request.NotifyQuestions ?? s.NotifyQuestions;
        s.WeeklyDigest = request.WeeklyDigest ?? s.WeeklyDigest;
        s.UpdatedUtc = clock.GetUtcNow().UtcDateTime;
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return SettingsLoader.Dto(scope.Value!, s);
    }
}

// ---------- Public booking page ----------

public sealed record PublicOfficeHourDto(string Title, string? Location, DateTime StartUtc, DateTime EndUtc);

public sealed record PublicTeacherDto(string FullName, string School, IReadOnlyList<SchoolSubject> Subjects, string? OfficeLocation, IReadOnlyList<PublicOfficeHourDto> OfficeHours);

/// <summary>GET public/teachers/{slug}: the booking link's page — the teacher's office hours in the next two weeks.</summary>
public sealed class GetPublicTeacherHandler(ITeacherWorkspaceRepository workspace, ITeachingRepository teaching, TimeProvider clock)
{
    public static readonly Error NotFound = new("TEACHER_LINK_NOT_FOUND", "This booking link does not exist.", ErrorType.NotFound);

    public async Task<Result<PublicTeacherDto>> HandleAsync(string slug, CancellationToken cancellationToken)
    {
        var settings = await workspace.FindSettingsBySlugAsync((slug ?? "").Trim().ToLowerInvariant(), cancellationToken);
        if (settings is null || await teaching.GetTeacherAsync(settings.Id, cancellationToken) is not { } teacher) return NotFound;
        var now = clock.GetUtcNow().UtcDateTime;
        var hours = (await workspace.GetEventsAsync(teacher.Id, now, now.AddDays(14), cancellationToken))
            .Where(e => e.Kind == TeacherEventKinds.OfficeHour)
            .Select(e => new PublicOfficeHourDto(e.Title, e.Location, e.StartUtc, e.EndUtc)).ToList();
        return new PublicTeacherDto(teacher.User.FullName, teacher.School.Name, teacher.SubjectList(), settings.OfficeLocation, hours);
    }
}

// ---------- Telling the teacher ----------

/// <summary>
/// Notifications to teachers about their students' work (a submission, a question, a direct message), unless the teacher
/// turned that kind off in Settings.
/// </summary>
public sealed class TeacherNotifier(ITeacherWorkspaceRepository workspace, ITeachingRepository teaching, NotificationService notifications)
{
    /// <summary>Whether this user is a teacher of the student's school and grade (so the student may message them).</summary>
    public async Task<bool> TeachesAsync(Guid teacherId, Guid studentId, CancellationToken ct)
    {
        if (await teaching.GetTeacherAsync(teacherId, ct) is not { } teacher) return false;
        var classes = await teaching.GetStudentClassesAsync(studentId, ct);
        return classes.Any(x => x.Status == ClassMembershipStatus.Active && x.Class.SchoolId == teacher.SchoolId && teacher.GradeList().Contains(x.Class.Grade));
    }

    public async Task SubmissionAsync(Assignment assignment, string studentName, bool late, CancellationToken ct)
    {
        if (!await WantsAsync(assignment.TeacherId, s => s.NotifySubmissions, ct)) return;
        await notifications.SendAsync(assignment.TeacherId, NotificationType.SubmissionReceived,
            $"/teacher/assignments?assignment={assignment.Id}", studentName,
            late ? $"{studentName} سلّم \"{assignment.Title}\" متأخرًا" : $"{studentName} سلّم \"{assignment.Title}\"",
            late ? $"{studentName} submitted \"{assignment.Title}\" late" : $"{studentName} submitted \"{assignment.Title}\"", ct);
    }

    public async Task QuestionAsync(SchoolClass schoolClass, string studentName, string text, CancellationToken ct)
    {
        var preview = text.Length > 100 ? text[..100] + "…" : text;
        foreach (var teacherId in await workspace.GetTeacherIdsAsync(schoolClass.SchoolId, schoolClass.Grade, ct))
            if (await WantsAsync(teacherId, s => s.NotifyQuestions, ct))
                await notifications.SendAsync(teacherId, NotificationType.StudentQuestionAsked, "/teacher/dashboard", preview,
                    $"سؤال من {studentName} (فصل {schoolClass.Name}): {preview}", $"Question from {studentName} (class {schoolClass.Name}): {preview}", ct);
    }

    /// <summary>A student's direct message, when the recipient is a teacher.</summary>
    public async Task MessageAsync(Guid recipientId, Guid studentId, string studentName, CancellationToken ct)
    {
        if (!await workspace.IsTeacherAsync(recipientId, ct) || !await WantsAsync(recipientId, s => s.NotifyMessages, ct)) return;
        await notifications.SendAsync(recipientId, NotificationType.TeacherMessage, $"/teacher/messages?student={studentId}", studentName,
            $"رسالة جديدة من {studentName}", $"New message from {studentName}", ct);
    }

    private async Task<bool> WantsAsync(Guid teacherId, Func<TeacherSettings, bool> kind, CancellationToken ct) =>
        await workspace.FindSettingsAsync(teacherId, ct) is not { } settings || kind(settings);
}

// ---------- Student side ----------

/// <summary>GET student/classes/{id}/messages: the class channel, for a student of the class.</summary>
public sealed class GetStudentChannelHandler(ICurrentStudent current, ITeachingRepository teaching, ITeacherWorkspaceRepository workspace)
{
    public async Task<Result<ChannelThreadDto>> HandleAsync(Guid classId, CancellationToken cancellationToken)
    {
        var mine = (await teaching.GetStudentClassesAsync(current.Id, cancellationToken))
            .FirstOrDefault(x => x.Class.Id == classId && x.Status == ClassMembershipStatus.Active);
        if (mine.Class is null) return TeachingErrors.ClassNotFound;
        var roster = await teaching.GetRosterAsync([ClassKey.Of(mine.Class)], cancellationToken);
        return await Channels.ThreadAsync(workspace, mine.Class, roster.Count, current.Id, cancellationToken);
    }
}

/// <summary>POST student/classes/{id}/messages: a student's reply in the class channel.</summary>
public sealed class PostStudentChannelMessageHandler(
    ICurrentStudent current, ITeachingRepository teaching, ITeacherWorkspaceRepository workspace, IUnitOfWork unitOfWork, TimeProvider clock)
{
    public async Task<Result<ThreadMessageDto>> HandleAsync(Guid classId, PostMessageRequest request, CancellationToken cancellationToken)
    {
        var text = TeacherReach.Text(request.Text, 1000);
        if (text.Length == 0) return TeacherWorkspaceErrors.Field("text", "Write a message.");
        var mine = (await teaching.GetStudentClassesAsync(current.Id, cancellationToken))
            .FirstOrDefault(x => x.Class.Id == classId && x.Status == ClassMembershipStatus.Active);
        if (mine.Class is null) return TeachingErrors.ClassNotFound;
        var message = new ClassChannelMessage { ClassId = classId, SenderId = current.Id, SenderRole = "Student", Text = text, CreatedUtc = clock.GetUtcNow().UtcDateTime };
        workspace.Add(message);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        var name = (await workspace.GetUserNamesAsync([current.Id], cancellationToken)).GetValueOrDefault(current.Id) ?? "";
        return new ThreadMessageDto(message.Id, current.Id, name, "Student", true, text, message.CreatedUtc, false);
    }
}

/// <summary>GET student/calendar: the events of the student's classes and their 1-on-1s (a week by default).</summary>
public sealed class GetStudentCalendarHandler(ICurrentStudent current, ITeachingRepository teaching, ITeacherWorkspaceRepository workspace, TimeProvider clock)
{
    public async Task<Result<IReadOnlyList<StudentCalendarItemDto>>> HandleAsync(DateOnly? from, DateOnly? to, CancellationToken cancellationToken)
    {
        var (start, end) = Calendar.Range(from, to, clock.GetUtcNow().UtcDateTime);
        var classes = (await teaching.GetStudentClassesAsync(current.Id, cancellationToken))
            .Where(x => x.Status == ClassMembershipStatus.Active).Select(x => x.Class).ToList();
        var events = await workspace.GetStudentEventsAsync(classes.Select(c => c.Id).ToList(), current.Id, Calendar.Utc(start), Calendar.Utc(end), cancellationToken);
        return events.Where(e => e.StudentId is null || e.StudentId == current.Id).OrderBy(e => e.StartUtc)
            .Select(e => new StudentCalendarItemDto(e.Id, e.Kind, e.Title, e.Notes, e.Location,
                classes.FirstOrDefault(c => c.Id == e.ClassId)?.Name ?? "", e.StartUtc, e.EndUtc)).ToList();
    }
}
