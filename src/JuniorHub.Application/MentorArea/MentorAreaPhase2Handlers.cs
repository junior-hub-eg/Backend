using JuniorHub.Application.Abstractions;
using JuniorHub.Application.Admin;
using JuniorHub.Application.Common;
using JuniorHub.Application.Platform;
using JuniorHub.Domain.Enums;
using JuniorHub.Domain.Interns;
using JuniorHub.Domain.Mentorship;

namespace JuniorHub.Application.MentorArea;

public static class MentorAreaErrors2
{
    public static readonly Error NotYourStudent = new("NOT_YOUR_STUDENT", "This student is not in your squads or mentees.", ErrorType.Forbidden);
    public static readonly Error StudentNotFound = new("STUDENT_NOT_FOUND", "There is no such student.", ErrorType.NotFound);
    public static readonly Error SessionNotFound = new("SESSION_NOT_FOUND", "There is no such session.", ErrorType.NotFound);
    public static readonly Error OutsideAvailability = new(
        "OUTSIDE_AVAILABILITY", "Sessions only happen inside your availability slots. Pick one of your weekly times.", ErrorType.Conflict);
    public static readonly Error OnTimeOff = new("ON_TIME_OFF", "You are away that day.", ErrorType.Conflict);
    public static readonly Error SlotTaken = new("SLOT_TAKEN", "You already have a session at that time.", ErrorType.Conflict);
    public static readonly Error TimeInPast = new("TIME_IN_PAST", "Pick a time in the future.", ErrorType.Validation);
    public static readonly Error TimeOffNotFound = new("TIME_OFF_NOT_FOUND", "There is no such time off.", ErrorType.NotFound);
    public static readonly Error AnnouncementNotFound = new("ANNOUNCEMENT_NOT_FOUND", "There is no such announcement.", ErrorType.NotFound);
    public static readonly Error NoRecipients = new("NO_RECIPIENTS", "Choose at least one squad or your mentees.", ErrorType.Validation);
    public static readonly Error InvalidCapacity = new("INVALID_CAPACITY", "Give 1 to 500 students and 1 to 50 squads.", ErrorType.Validation);
    public static readonly Error MentorNotFound = new("MENTOR_NOT_FOUND", "There is no such mentor.", ErrorType.NotFound);
}

// ---------- My students ----------

/// <summary>My students (M5): the students of the mentor's current squads, and their mentees.</summary>
public sealed class GetMyStudentsHandler(ICurrentMentor currentMentor, IMentorAreaRepository repo, IMentorAreaRepository2 repo2, TimeProvider clock)
{
    public async Task<Result<MyStudentsDto>> HandleAsync(CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        var today = SchoolCalendar.Today(clock);
        var squads = (await repo.GetSquadsAsync(currentMentor.Id, null, cancellationToken)).Where(s => s.Status != ProjectStatus.Completed).ToList();
        var latest = (await repo.GetMentorStudentReviewsAsync(currentMentor.Id, cancellationToken))
            .Where(r => r.SubmittedUtc is not null && r.Overall is not null)
            .GroupBy(r => r.StudentId).ToDictionary(g => g.Key, g => g.OrderByDescending(r => r.SubmittedUtc).First().Overall);

        var rows = squads.SelectMany(s => s.Members.Select(m =>
        {
            var warning = MentorAreaRules.Warning(s, m, now, today);
            var done = s.Sprints.SelectMany(x => x.Tasks).Count(t => t.AssigneeId == m.StudentId && t.Status == SquadTaskStatus.Done);
            return new SquadStudentRowDto(m.StudentId, m.FullName, m.PhotoUrl, s.Id, s.Name, m.Role.ToString(), s.Level.ToString(), done,
                MentorAreaRules.LastActiveUtc(s, m), latest.GetValueOrDefault(m.StudentId), warning?.Kind, warning?.IdleDays ?? 0, warning?.OverdueTasks ?? 0);
        })).OrderBy(r => r.SquadName).ThenBy(r => r.FullName).ToList();
        return new MyStudentsDto(rows, await repo2.GetMenteeRowsAsync(currentMentor.Id, now, cancellationToken));
    }
}

/// <summary>One student as their monitor or mentor sees them (M5 · Student page).</summary>
public sealed class GetMyStudentHandler(ICurrentMentor currentMentor, IMentorAreaRepository repo, IMentorAreaRepository2 repo2, TimeProvider clock)
{
    public async Task<Result<StudentPageDto>> HandleAsync(Guid studentId, CancellationToken cancellationToken)
    {
        if (await repo2.GetStudentAsync(studentId, cancellationToken) is not { } student) return MentorAreaErrors2.StudentNotFound;
        if (!await repo2.IsMyStudentAsync(currentMentor.Id, studentId, cancellationToken)) return MentorAreaErrors2.NotYourStudent;
        var now = clock.GetUtcNow().UtcDateTime;
        var today = SchoolCalendar.Today(clock);

        CurrentSquadDto? current = null;
        DateTime? lastActive = student.LastSeenUtc;
        var squads = await repo.GetSquadsAsync(currentMentor.Id, null, cancellationToken);
        if (squads.Where(s => s.Status != ProjectStatus.Completed).FirstOrDefault(s => s.Members.Any(m => m.StudentId == studentId)) is { } squad)
        {
            var m = squad.Members.Single(x => x.StudentId == studentId);
            var done = squad.Sprints.SelectMany(x => x.Tasks).Where(t => t.AssigneeId == studentId && t.Status == SquadTaskStatus.Done).ToList();
            lastActive = MentorAreaRules.LastActiveUtc(squad, m);
            current = new CurrentSquadDto(squad.Id, squad.Name, squad.ProjectTitle, m.Role.ToString(), done.Count, done.Sum(t => t.StoryPoints),
                m.SubmittedUtc is not null, lastActive, MentorAreaRules.Warning(squad, m, now, today)?.Kind);
        }

        var progress = student.ActiveTrackId is { } track ? await repo2.GetTrackProgressAsync(studentId, track, cancellationToken) : [];
        var mentees = await repo2.GetMenteeIdsAsync(currentMentor.Id, cancellationToken);
        var notes = (await repo2.GetNotesAsync(currentMentor.Id, studentId, cancellationToken))
            .OrderByDescending(n => n.CreatedUtc).Select(n => new StudentNoteDto(n.Id, n.Text, n.IsShared, n.CreatedUtc)).ToList();
        var reviews = (await repo2.GetStudentReviewHistoryAsync(studentId, cancellationToken)).Where(r => r.SubmittedUtc is not null).ToList();
        return new StudentPageDto(student.Id, student.FullName, student.PhotoUrl, student.TotalXp, student.TrackCode, student.TrackName,
            student.Level?.ToString(), mentees.Contains(studentId), current, progress, reviews,
            await repo2.GetSquadHistoryAsync(studentId, cancellationToken), notes,
            await repo2.GetSessionsWithAsync(currentMentor.Id, studentId, now, cancellationToken), lastActive);
    }
}

/// <summary>"Write review" outside a sprint review: a note, sent to the student when shared.</summary>
public sealed class AddStudentNoteHandler(
    ICurrentMentor currentMentor, IMentorAreaRepository repo, IMentorAreaRepository2 repo2, IUnitOfWork unitOfWork, NotificationService notifications, TimeProvider clock)
{
    public async Task<Result<StudentNoteDto>> HandleAsync(Guid studentId, AddStudentNoteRequest request, CancellationToken cancellationToken)
    {
        if (await repo2.GetStudentAsync(studentId, cancellationToken) is null) return MentorAreaErrors2.StudentNotFound;
        if (!await repo2.IsMyStudentAsync(currentMentor.Id, studentId, cancellationToken)) return MentorAreaErrors2.NotYourStudent;
        var note = new MentorStudentNote(currentMentor.Id, studentId, request.Text ?? "", request.Share ?? false, clock.GetUtcNow().UtcDateTime);
        repo.Add(note);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        if (note.IsShared)
        {
            var mentor = await repo.GetMentorNameAsync(currentMentor.Id, cancellationToken) ?? "";
            await notifications.SendAsync(studentId, NotificationType.SystemMessage, "/learner/dashboard", note.Text,
                $"{mentor} كتب لك ملاحظة.", $"{mentor} wrote you a note.", cancellationToken);
        }
        return new StudentNoteDto(note.Id, note.Text, note.IsShared, note.CreatedUtc);
    }
}

// ---------- Calendar ----------

/// <summary>The calendar (M6): sprint starts and ends, review due dates, the mentor's sessions (with overlaps) and time off.</summary>
public sealed class GetMentorCalendarHandler(ICurrentMentor currentMentor, IMentorAreaRepository repo, IMentorAreaRepository2 repo2)
{
    public async Task<Result<CalendarDto>> HandleAsync(DateTime? fromUtc, DateTime? toUtc, CancellationToken cancellationToken)
    {
        var from = fromUtc ?? DateTime.UtcNow.AddDays(-31);
        var to = toUtc ?? from.AddDays(62);
        if (to <= from || to - from > TimeSpan.FromDays(120)) to = from.AddDays(62);
        var marks = new List<CalendarMarkDto>();
        foreach (var squad in (await repo.GetSquadsAsync(currentMentor.Id, null, cancellationToken)).Where(s => s.Status != ProjectStatus.Completed))
        {
            foreach (var sprint in squad.Sprints)
            {
                var start = SchoolCalendar.ToUtc(sprint.StartDate, new TimeOnly(9, 0));
                var end = SchoolCalendar.ToUtc(sprint.EndDate, new TimeOnly(17, 0));
                if (start >= from && start < to) marks.Add(new CalendarMarkDto("SprintStarts", start, squad.Id, squad.Name, sprint.Name));
                if (end >= from && end < to) marks.Add(new CalendarMarkDto("SprintEnds", end, squad.Id, squad.Name, sprint.Name));
            }
            if (MentorAreaRules.ReviewDueUtc(squad) is { } due && due >= from && due < to)
                marks.Add(new CalendarMarkDto("ReviewDue", due, squad.Id, squad.Name, MentorAreaRules.ActiveSprint(squad)?.Name));
        }
        var timeOff = (await repo2.GetTimeOffAsync(currentMentor.Id, cancellationToken))
            .Select(t => new TimeOffDto(t.Id, t.StartDate, t.EndDate, t.Reason)).ToList();
        return new CalendarDto(marks.OrderBy(m => m.AtUtc).ToList(), await repo2.GetCalendarSessionsAsync(currentMentor.Id, from, to, cancellationToken), timeOff);
    }
}

/// <summary>"Move session": an upcoming session to another of the mentor's weekly times; the students are told.</summary>
public sealed class MoveMentorSessionHandler(
    ICurrentMentor currentMentor, IMentorAreaRepository2 repo2, IUnitOfWork unitOfWork, NotificationService notifications, TimeProvider clock)
{
    public async Task<Result<bool>> HandleAsync(Guid sessionId, MoveSessionRequest request, CancellationToken cancellationToken)
    {
        if (request.StartsUtc is not { } when)
            return Error.Validation(new Dictionary<string, string[]> { ["startsUtc"] = ["Pick the new time."] });
        when = DateTime.SpecifyKind(when.ToUniversalTime(), DateTimeKind.Utc);
        if (await repo2.GetSessionAsync(sessionId, cancellationToken) is not { } session || session.MentorId != currentMentor.Id)
            return MentorAreaErrors2.SessionNotFound;

        // The mentor picks any time they like (26 Oct 2026), not only their weekly slots: it must be ahead, outside
        // their time off, and must not overlap another of their sessions.
        var now = clock.GetUtcNow().UtcDateTime;
        if (when <= now) return MentorAreaErrors2.TimeInPast;
        var (day, time) = SchoolCalendar.FromUtc(when);
        if ((await repo2.GetTimeOffAsync(currentMentor.Id, cancellationToken)).Any(t => t.Covers(day))) return MentorAreaErrors2.OnTimeOff;
        // A group session moves with every student in it.
        var group = await SessionGroup.OfAsync(repo2, session, cancellationToken);
        var ids = group.Select(g => g.Id).ToHashSet();
        var length = TimeSpan.FromMinutes(MentorSession.DurationMinutes);
        var others = await repo2.GetCalendarSessionsAsync(currentMentor.Id, when - length, when + length, cancellationToken);
        if (others.Any(o => !ids.Contains(o.Id) && o.StartsUtc > when - length && o.StartsUtc < when + length)) return MentorAreaErrors2.SlotTaken;

        foreach (var s in group) s.Reschedule(when, now);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        var at = $"{day:yyyy-MM-dd} {time:HH:mm}";
        foreach (var s in group)
            await notifications.SendAsync(s.StudentId, NotificationType.SessionBooked, "/learner/mentors", at,
                $"موعد جلستك مع المنتور اتغير إلى {at}.", $"Your mentor moved your session to {at}.", cancellationToken);
        return true;
    }
}

/// <summary>A session with, for a group session, every student's booking at the same time: they move and cancel together.</summary>
internal static class SessionGroup
{
    public static async Task<IReadOnlyList<MentorSession>> OfAsync(IMentorAreaRepository2 repo2, MentorSession session, CancellationToken cancellationToken)
    {
        if (session.Type != MentorSessionType.Group) return [session];
        var all = (await repo2.GetGroupSessionsAsync(session.MentorId, session.StartsUtc, cancellationToken)).ToList();
        if (!all.Contains(session)) all.Add(session);
        return all;
    }
}

/// <summary>"Cancel session": the student is told.</summary>
public sealed class CancelMentorSessionHandler(
    ICurrentMentor currentMentor, IMentorAreaRepository2 repo2, IUnitOfWork unitOfWork, NotificationService notifications, TimeProvider clock)
{
    public async Task<Result<bool>> HandleAsync(Guid sessionId, CancellationToken cancellationToken)
    {
        if (await repo2.GetSessionAsync(sessionId, cancellationToken) is not { } session || session.MentorId != currentMentor.Id)
            return MentorAreaErrors2.SessionNotFound;
        // A group session is cancelled for every student in it.
        var group = await SessionGroup.OfAsync(repo2, session, cancellationToken);
        var now = clock.GetUtcNow().UtcDateTime;
        foreach (var s in group.Where(g => g.IsBooked)) s.Cancel(now);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        var (day, time) = SchoolCalendar.FromUtc(session.StartsUtc);
        var at = $"{day:yyyy-MM-dd} {time:HH:mm}";
        foreach (var s in group)
            await notifications.SendAsync(s.StudentId, NotificationType.SessionCancelled, "/learner/mentors", at,
                $"المنتور ألغى جلسة {at}.", $"Your mentor cancelled the session of {at}.", cancellationToken);
        return true;
    }
}

public sealed class AddTimeOffHandler(ICurrentMentor currentMentor, IMentorAreaRepository repo, IUnitOfWork unitOfWork, TimeProvider clock)
{
    public async Task<Result<TimeOffDto>> HandleAsync(AddTimeOffRequest request, CancellationToken cancellationToken)
    {
        if (request.StartDate is not { } start || request.EndDate is not { } end || start < SchoolCalendar.Today(clock))
            return MentorAreaErrors.InvalidDate;
        var off = new MentorTimeOff(currentMentor.Id, start, end, request.Reason, clock.GetUtcNow().UtcDateTime);
        repo.Add(off);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return new TimeOffDto(off.Id, off.StartDate, off.EndDate, off.Reason);
    }
}

public sealed class RemoveTimeOffHandler(ICurrentMentor currentMentor, IMentorAreaRepository2 repo2, IUnitOfWork unitOfWork, TimeProvider clock)
{
    public async Task<Result<bool>> HandleAsync(Guid id, CancellationToken cancellationToken)
    {
        if (await repo2.FindTimeOffAsync(id, cancellationToken) is not { } off || off.MentorId != currentMentor.Id) return MentorAreaErrors2.TimeOffNotFound;
        off.Remove(clock.GetUtcNow().UtcDateTime);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return true;
    }
}

// ---------- Announcements ----------

/// <summary>Announcements (M7): the audience to choose from, and the mentor's drafts, scheduled and sent ones.</summary>
public sealed class GetMentorAnnouncementsHandler(ICurrentMentor currentMentor, IMentorAreaRepository repo, IMentorAreaRepository2 repo2)
{
    public async Task<Result<MentorAnnouncementsPageDto>> HandleAsync(CancellationToken cancellationToken)
    {
        var squads = (await repo.GetSquadsAsync(currentMentor.Id, null, cancellationToken)).Where(s => s.Status != ProjectStatus.Completed)
            .OrderBy(s => s.Name).Select(s => new AnnouncementAudienceDto(s.Id, s.Name, s.Members.Count)).ToList();
        var mentees = (await repo2.GetMenteeIdsAsync(currentMentor.Id, cancellationToken)).Count;
        var all = await repo2.GetAnnouncementsAsync(currentMentor.Id, cancellationToken);
        return new MentorAnnouncementsPageDto(squads, mentees, await MentorAnnouncementViews.RowsAsync(repo2, all, cancellationToken));
    }
}

internal static class MentorAnnouncementViews
{
    public static async Task<IReadOnlyList<MentorAnnouncementDto>> RowsAsync(IMentorAreaRepository2 repo2, IReadOnlyList<MentorAnnouncement> all, CancellationToken cancellationToken)
    {
        var names = await repo2.GetSquadNamesAsync(all.SelectMany(a => a.Squads).Distinct().ToList(), cancellationToken);
        var reads = await repo2.GetReadCountsAsync(all.Where(a => a.IsSent).Select(a => a.Id).ToList(), cancellationToken);
        return all.OrderByDescending(a => a.SentUtc ?? a.SendAtUtc ?? a.UpdatedUtc).Select(a =>
        {
            var read = reads.GetValueOrDefault(a.Id);
            return new MentorAnnouncementDto(a.Id, a.Title, a.Body, a.Link, a.Language, a.Squads,
                a.Squads.Select(id => names.GetValueOrDefault(id, "")).Where(n => n != "").ToList(), a.IncludeMentees,
                a.IsSent ? "Sent" : a.SendAtUtc is not null ? "Scheduled" : "Draft", a.SendAtUtc, a.SentUtc, a.IsSent ? read.Recipients : a.RecipientCount,
                a.IsSent && read.Recipients > 0 ? (int)Math.Round(100.0 * read.Read / read.Recipients) : null, a.UpdatedUtc);
        }).ToList();
    }
}

/// <summary>Saves a draft, schedules it, or sends it now to the chosen squads' members and the mentees.</summary>
public sealed class SaveMentorAnnouncementHandler(
    ICurrentMentor currentMentor, IMentorAreaRepository repo, IMentorAreaRepository2 repo2, IUnitOfWork unitOfWork, MentorAnnouncementDispatcher dispatcher,
    TimeProvider clock)
{
    public async Task<Result<MentorAnnouncementDto>> HandleAsync(SaveMentorAnnouncementRequest request, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        var mine = (await repo.GetSquadsAsync(currentMentor.Id, null, cancellationToken)).Where(s => s.Status != ProjectStatus.Completed).Select(s => s.Id).ToHashSet();
        var squads = (request.SquadIds ?? []).Distinct().ToList();
        if (squads.Any(id => !mine.Contains(id))) return MentorAreaErrors.NotYourSquad;
        var mode = request.Mode ?? "Draft";
        if (mode != "Draft" && squads.Count == 0 && request.IncludeMentees != true) return MentorAreaErrors2.NoRecipients;
        if (mode == "Schedule" && (request.SendAtUtc is not { } at || at <= now))
            return Error.Validation(new Dictionary<string, string[]> { ["sendAtUtc"] = ["Pick a time in the future."] });

        MentorAnnouncement announcement;
        if (request.Id is { } id)
        {
            if (await repo2.FindAnnouncementAsync(id, cancellationToken) is not { } found || found.MentorId != currentMentor.Id)
                return MentorAreaErrors2.AnnouncementNotFound;
            announcement = found;
        }
        else
        {
            announcement = new MentorAnnouncement(currentMentor.Id, now);
            repo.Add(announcement);
        }
        announcement.Edit(request.Title ?? "", request.Body ?? "", request.Link, request.Language ?? "en", squads, request.IncludeMentees ?? false,
            mode == "Schedule" ? DateTime.SpecifyKind(request.SendAtUtc!.Value.ToUniversalTime(), DateTimeKind.Utc) : null, now);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        if (mode == "Now") await dispatcher.SendAsync(announcement, cancellationToken);
        return (await MentorAnnouncementViews.RowsAsync(repo2, [announcement], cancellationToken)).Single();
    }
}

/// <summary>Sends an announcement: a notification to each current member of the chosen squads and each mentee, once.</summary>
public sealed class MentorAnnouncementDispatcher(
    IMentorAreaRepository repo, IMentorAreaRepository2 repo2, IUnitOfWork unitOfWork, NotificationService notifications, INotificationRepository notificationRows,
    TimeProvider clock)
{
    public async Task SendAsync(MentorAnnouncement announcement, CancellationToken cancellationToken)
    {
        if (announcement.IsSent) return;
        var students = new HashSet<Guid>();
        foreach (var squad in announcement.Squads)
            foreach (var id in await repo.GetCurrentMemberIdsAsync(squad, cancellationToken)) students.Add(id);
        if (announcement.IncludeMentees)
            foreach (var id in await repo2.GetMenteeIdsAsync(announcement.MentorId, cancellationToken)) students.Add(id);

        var mentor = await repo.GetMentorNameAsync(announcement.MentorId, cancellationToken) ?? "";
        foreach (var student in students)
        {
            await notifications.SendAsync(student, NotificationType.AnnouncementPublished, announcement.Link ?? "/learner/dashboard", announcement.Body,
                announcement.Language == "ar" ? announcement.Title : $"{mentor}: {announcement.Title}",
                announcement.Language == "ar" ? $"{mentor}: {announcement.Title}" : announcement.Title, cancellationToken);
            var sent = await notificationRows.GetLatestAsync(student, NotificationType.AnnouncementPublished, cancellationToken);
            repo.Add(new MentorAnnouncementRecipient { AnnouncementId = announcement.Id, StudentId = student, NotificationId = sent?.Id });
        }
        announcement.MarkSent(students.Count, clock.GetUtcNow().UtcDateTime);
        await unitOfWork.SaveChangesAsync(cancellationToken);
    }

    /// <summary>The scheduled announcements whose time has come (the background service calls this every minute).</summary>
    public async Task<int> SendDueAsync(CancellationToken cancellationToken)
    {
        var due = await repo2.GetDueAnnouncementsAsync(clock.GetUtcNow().UtcDateTime, cancellationToken);
        foreach (var announcement in due) await SendAsync(announcement, cancellationToken);
        return due.Count;
    }
}

// ---------- Reports ----------

/// <summary>The squad report (M8): progress, tasks and points per sprint and member, delays and the review result.</summary>
public sealed class GetSquadReportHandler(ICurrentMentor currentMentor, IMentorAreaRepository repo, IMentorAreaRepository2 repo2)
{
    public async Task<Result<SquadReportDto>> HandleAsync(Guid squadId, DateOnly? from, DateOnly? to, CancellationToken cancellationToken)
    {
        var found = await MentorAreaAccess.SquadAsync(repo, currentMentor.Id, squadId, cancellationToken);
        if (found.Value is not { } squad) return found.Error!;
        var sprints = squad.Sprints.Where(s => (from == null || s.EndDate >= from) && (to == null || s.StartDate <= to)).OrderBy(s => s.StartDate).ToList();
        var tasks = sprints.SelectMany(s => s.Tasks).ToList();
        var done = tasks.Where(t => t.Status == SquadTaskStatus.Done).ToList();
        var sprintNames = squad.Sprints.ToDictionary(s => s.Id, s => s.Name);
        var delays = squad.Delays.Where(d => d.SprintId is null || sprints.Any(s => s.Id == d.SprintId)).OrderBy(d => d.CreatedUtc)
            .Select(d => new DelayRowDto(d.SprintId is { } id ? sprintNames.GetValueOrDefault(id) : null, d.Reason.ToString(), d.Note, d.CreatedUtc)).ToList();

        var round = MentorAreaViews.CurrentRound(squad);
        var reviews = await repo.GetStudentReviewsAsync(squadId, round, cancellationToken);
        var first = squad.Reviews.OrderBy(r => r.Round).FirstOrDefault();
        var review = new ReviewResultDto(MentorAreaRules.State(squad, DateOnly.FromDateTime(DateTime.UtcNow)), first?.Round, first?.Decision.ToString(),
            first?.AverageScore, reviews.Count(r => r.IsDone), squad.Members.Count, await repo2.CountExportsAsync(currentMentor.Id, squadId, null, cancellationToken));

        return new SquadReportDto(squad.Id, squad.Name, squad.Status == ProjectStatus.Completed ? 100 : MentorAreaRules.Progress(MentorAreaRules.ActiveSprint(squad)),
            done.Count, tasks.Count, done.Sum(t => t.StoryPoints), tasks.Sum(t => t.StoryPoints), delays.Count,
            sprints.Select(s => new ReportSprintDto(s.Name, s.StartDate, s.EndDate, (int)MentorAreaRules.Progress(s))).ToList(),
            squad.Members.Select(m => new MemberWorkloadDto(m.StudentId, m.FullName, m.PhotoUrl,
                    done.Count(t => t.AssigneeId == m.StudentId), done.Where(t => t.AssigneeId == m.StudentId).Sum(t => t.StoryPoints)))
                .OrderByDescending(m => m.Points).ToList(),
            delays, review);
    }
}

/// <summary>The student report: tasks and points per sprint in the mentor's squads, scores, sessions and delays.</summary>
public sealed class GetStudentReportHandler(ICurrentMentor currentMentor, IMentorAreaRepository repo, IMentorAreaRepository2 repo2, TimeProvider clock)
{
    public async Task<Result<StudentReportDto>> HandleAsync(Guid studentId, CancellationToken cancellationToken)
    {
        if (await repo2.GetStudentAsync(studentId, cancellationToken) is not { } student) return MentorAreaErrors2.StudentNotFound;
        if (!await repo2.IsMyStudentAsync(currentMentor.Id, studentId, cancellationToken)) return MentorAreaErrors2.NotYourStudent;
        var squads = (await repo.GetSquadsAsync(currentMentor.Id, null, cancellationToken)).Where(s => s.Members.Any(m => m.StudentId == studentId)).ToList();
        var rows = squads.SelectMany(s => s.Sprints.OrderBy(x => x.StartDate).Select(sp =>
        {
            var mine = sp.Tasks.Where(t => t.AssigneeId == studentId && t.Status == SquadTaskStatus.Done).ToList();
            return new StudentSprintDto(s.Name, sp.Name, mine.Count, mine.Sum(t => t.StoryPoints));
        })).ToList();
        var reviews = (await repo2.GetStudentReviewHistoryAsync(studentId, cancellationToken)).Where(r => r.SubmittedUtc is not null).ToList();
        var scores = reviews.Where(r => r.Overall is not null).Select(r => r.Overall!.Value).ToList();
        var sessions = await repo2.GetSessionsWithAsync(currentMentor.Id, studentId, clock.GetUtcNow().UtcDateTime, cancellationToken);
        return new StudentReportDto(student.Id, student.FullName, student.PhotoUrl, rows.Sum(r => r.Tasks), rows.Sum(r => r.Points),
            scores.Count == 0 ? null : Math.Round(scores.Average(), 1), sessions.Count(s => s.Status == "Completed"),
            squads.Sum(s => s.Delays.Count), rows, reviews, await repo2.CountExportsAsync(currentMentor.Id, null, studentId, cancellationToken));
    }
}

public sealed class RecordReportExportHandler(ICurrentMentor currentMentor, IMentorAreaRepository repo, IUnitOfWork unitOfWork, TimeProvider clock)
{
    public async Task<Result<bool>> HandleAsync(RecordExportRequest request, CancellationToken cancellationToken)
    {
        repo.Add(new ReportExport(currentMentor.Id, request.SquadId, request.StudentId, request.Language ?? "en", clock.GetUtcNow().UtcDateTime));
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return true;
    }
}

// ---------- Profile & settings ----------

/// <summary>Profile and settings (M9): stats, capacity, email notifications, password date and track requests.</summary>
public sealed class GetMentorSettingsHandler(ICurrentMentor currentMentor, IMentorAreaRepository repo, IMentorAreaRepository2 repo2)
{
    public async Task<Result<MentorSettingsDto>> HandleAsync(CancellationToken cancellationToken)
    {
        if (await repo2.FindMentorAsync(currentMentor.Id, cancellationToken) is not { } mentor) return MentorAreaErrors2.MentorNotFound;
        var squads = await repo.GetSquadsAsync(currentMentor.Id, null, cancellationToken);
        var reviews = squads.SelectMany(s => s.Reviews).Where(r => r.SubmittedUtc is not null).ToList();
        var scores = (await repo.GetMentorStudentReviewsAsync(currentMentor.Id, cancellationToken))
            .Where(r => r.SubmittedUtc is not null && r.Overall is not null).Select(r => r.Overall!.Value).ToList();
        var stats = new MentorStatsDto(squads.Count(s => s.Status == ProjectStatus.Completed),
            reviews.Count == 0 ? null : Math.Round(reviews.Average(r => (r.CreatedUtc - r.SubmittedUtc!.Value).TotalDays), 1),
            scores.Count == 0 ? null : Math.Round(scores.Average(), 1));
        var current = squads.Where(s => s.Status != ProjectStatus.Completed).ToList();
        var mentees = await repo2.GetMenteeIdsAsync(currentMentor.Id, cancellationToken);
        var capacity = new MentorCapacityDto(mentor.MaxStudents, mentor.MaxSquads, current.Count,
            current.SelectMany(s => s.Members.Select(m => m.StudentId)).Concat(mentees).Distinct().Count());
        var settings = await repo2.GetNotificationSettingsAsync(currentMentor.Id, cancellationToken) ?? new MentorNotificationSettings(currentMentor.Id);
        return new MentorSettingsDto(stats, capacity,
            new NotificationSettingsDto(settings.NewSquad, settings.Submission, settings.Warning, settings.ChatMessage, settings.AdminReply),
            await repo2.GetPasswordChangedAsync(currentMentor.Id, cancellationToken), await repo2.GetTrackRequestsAsync(currentMentor.Id, cancellationToken));
    }
}

public sealed class SaveNotificationSettingsHandler(ICurrentMentor currentMentor, IMentorAreaRepository repo, IMentorAreaRepository2 repo2, IUnitOfWork unitOfWork)
{
    public async Task<Result<NotificationSettingsDto>> HandleAsync(NotificationSettingsDto request, CancellationToken cancellationToken)
    {
        var settings = await repo2.GetNotificationSettingsAsync(currentMentor.Id, cancellationToken);
        if (settings is null)
        {
            settings = new MentorNotificationSettings(currentMentor.Id);
            repo.Add(settings);
        }
        (settings.NewSquad, settings.Submission, settings.Warning, settings.ChatMessage, settings.AdminReply) =
            (request.NewSquad, request.Submission, request.Warning, request.ChatMessage, request.AdminReply);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return request;
    }
}

/// <summary>The admin sets how many students and squads a mentor may take.</summary>
public sealed class SetMentorCapacityHandler(IMentorAreaRepository2 repo2, IUnitOfWork unitOfWork)
{
    public async Task<Result<MentorCapacityDto>> HandleAsync(Guid mentorId, SetCapacityRequest request, CancellationToken cancellationToken)
    {
        // maxSquads may be left out (the admin's Mentor Details page only edits the students): it keeps its value.
        if (request.MaxStudents is not (>= 1 and <= 500) || request.MaxSquads is not (null or (>= 1 and <= 50))) return MentorAreaErrors2.InvalidCapacity;
        if (await repo2.FindMentorAsync(mentorId, cancellationToken) is not { } mentor) return MentorAreaErrors2.MentorNotFound;
        mentor.MaxStudents = request.MaxStudents.Value;
        mentor.MaxSquads = request.MaxSquads ?? mentor.MaxSquads;
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return new MentorCapacityDto(mentor.MaxStudents, mentor.MaxSquads, 0, 0);
    }
}

/// <summary>Tells the monitor when every member of a squad submitted (the "Submission" email setting).</summary>
public sealed class SquadSubmittedNotifier(NotificationService notifications)
{
    public Task NotifyAsync(Guid monitorId, Guid squadId, string squadName, CancellationToken cancellationToken) =>
        notifications.SendAsync(monitorId, NotificationType.ProjectSubmitted, $"/mentor/reviews/{squadId}", squadName,
            $"فريق {squadName} سلّم شغله، راجعه خلال 3 أيام.", $"{squadName} submitted their work. Review it within 3 days.", cancellationToken);
}
