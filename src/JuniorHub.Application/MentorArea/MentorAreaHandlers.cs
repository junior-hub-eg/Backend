using JuniorHub.Application.Abstractions;
using JuniorHub.Application.Admin;
using JuniorHub.Application.Common;
using JuniorHub.Application.Interns;
using JuniorHub.Application.Platform;
using JuniorHub.Domain.Common;
using JuniorHub.Domain.Enums;
using JuniorHub.Domain.Interns;
using JuniorHub.Domain.Mentorship;

namespace JuniorHub.Application.MentorArea;

internal static class MentorAreaAccess
{
    /// <summary>The squad's snapshot when the mentor monitors it; NOT_YOUR_SQUAD (403) for another monitor's squad.</summary>
    public static async Task<Result<SquadSnapshot>> SquadAsync(IMentorAreaRepository repo, Guid mentorId, Guid squadId, CancellationToken cancellationToken)
    {
        var (exists, monitor) = await repo.GetMonitorAsync(squadId, cancellationToken);
        if (!exists) return MentorAreaErrors.SquadNotFound;
        if (monitor != mentorId) return MentorAreaErrors.NotYourSquad;
        return (await repo.GetSquadsAsync(mentorId, squadId, cancellationToken)).Single();
    }

    /// <summary>The average overall score of the students of each review round, when some were scored.</summary>
    public static async Task<IReadOnlyDictionary<int, decimal?>> RoundScoresAsync(IMentorAreaRepository repo, Guid squadId, CancellationToken cancellationToken)
    {
        var scores = new Dictionary<int, decimal?>();
        foreach (var round in (await repo.GetStudentReviewsAsync(squadId, null, cancellationToken)).GroupBy(r => r.Round))
        {
            var overall = round.Where(r => r.Overall is not null).Select(r => r.Overall!.Value).ToList();
            scores[round.Key] = overall.Count == 0 ? null : Math.Round(overall.Average(), 1);
        }
        return scores;
    }
}

/// <summary>The squads the mentor monitors, now and before, for My squads (M2).</summary>
public sealed class GetMentorSquadsHandler(ICurrentMentor currentMentor, IMentorAreaRepository repo, TimeProvider clock)
{
    public async Task<Result<IReadOnlyList<SquadRowDto>>> HandleAsync(CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        var today = SchoolCalendar.Today(clock);
        return (await repo.GetSquadsAsync(currentMentor.Id, null, cancellationToken))
            .Select(s => MentorAreaViews.Row(s, now, today)).OrderBy(r => r.Name).ToList();
    }
}

/// <summary>Everything that needs the mentor today (M1).</summary>
public sealed class GetMentorOverviewHandler(ICurrentMentor currentMentor, IMentorAreaRepository repo, TimeProvider clock)
{
    public async Task<Result<OverviewDto>> HandleAsync(CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        var today = SchoolCalendar.Today(clock);
        var all = await repo.GetSquadsAsync(currentMentor.Id, null, cancellationToken);
        var current = all.Where(s => s.Status != ProjectStatus.Completed).ToList();
        var rows = current.Select(s => MentorAreaViews.Row(s, now, today)).ToList();

        // The week from today (Cairo) for seven days.
        var weekStart = SchoolCalendar.ToUtc(today, TimeOnly.MinValue);
        var weekEnd = weekStart.AddDays(7);
        var sessions = await repo.GetSessionsAsync(currentMentor.Id, now, weekEnd, cancellationToken);

        var waiting = rows.Where(r => r.ReviewDueUtc is not null).ToList();
        var dueSoon = waiting.Where(r => r.ReviewDueUtc >= now && r.ReviewDueUtc <= now.AddHours(24)).OrderBy(r => r.ReviewDueUtc).ToList();
        var warned = rows.Where(r => r.Warnings > 0).ToList();
        var stats = new OverviewStatsDto(
            rows.Count, rows.Count(r => r.State == "Late"), waiting.Count,
            current.Sum(s => s.Members.Count), current.Count(s => s.Members.Count > 0),
            waiting.Count, waiting.Count(r => r.ReviewDueUtc < now),
            dueSoon.Count, dueSoon.FirstOrDefault()?.Name, dueSoon.FirstOrDefault()?.ReviewDueUtc,
            warned.Sum(r => r.Warnings), warned.Count,
            sessions.Select(s => (s.StartsUtc, s.Type)).Distinct().Count(), sessions.Min(s => (DateTime?)s.StartsUtc));

        var actions = new List<NeedsActionDto>();
        foreach (var r in waiting.OrderBy(r => r.ReviewDueUtc))
            actions.Add(new NeedsActionDto("Submitted", r.Id, r.Name, r.ProjectTitle, null, null, null, r.SubmittedCount, r.MemberCount, r.ReviewDueUtc, r.SubmittedUtc, null));
        foreach (var squad in current)
            foreach (var m in squad.Members)
                if (MentorAreaRules.Warning(squad, m, now, today) is { Kind: "Inactive" } w)
                    actions.Add(new NeedsActionDto("Inactive", squad.Id, squad.Name, squad.ProjectTitle, m.StudentId, m.FullName, m.Role.ToString(), w.IdleDays, 0, null, null, null));
        foreach (var squad in current.Where(s => s.Chat.Unanswered > 0))
            actions.Add(new NeedsActionDto("Unanswered", squad.Id, squad.Name, squad.ProjectTitle, null, null, null, squad.Chat.Unanswered, 0, null,
                squad.Chat.LastStudentMessageUtc, null));
        foreach (var report in await repo.GetAnsweredReportsAsync(currentMentor.Id, now.AddDays(-7), cancellationToken))
            actions.Add(new NeedsActionDto("AdminReplied", report.SquadId, report.SquadName, null, report.StudentId, report.StudentName, null, 0, 0, null,
                report.RepliedUtc, report.Id));

        var week = new List<WeekEventDto>();
        foreach (var r in waiting.Where(r => r.ReviewDueUtc < weekEnd))
            week.Add(new WeekEventDto("ReviewDue", r.ReviewDueUtc!.Value, r.Name, r.Id, null, r.SprintName));
        foreach (var r in rows.Where(r => r.SprintEndDate is { } end && r.State != "WaitingForReview" && end >= today && end < today.AddDays(7)))
            week.Add(new WeekEventDto("SprintEnds", SchoolCalendar.ToUtc(r.SprintEndDate!.Value, new TimeOnly(23, 0)), r.Name, r.Id, null, r.SprintName));
        foreach (var group in sessions.GroupBy(s => (s.StartsUtc, s.Type)))
        {
            var first = group.First();
            week.Add(new WeekEventDto(first.Type == MentorSessionType.Group ? "GroupSession" : "OneToOne", first.StartsUtc,
                first.Type == MentorSessionType.Group ? string.Join(", ", group.Select(s => s.StudentName)) : first.StudentName, null, first.Id, null));
        }

        var activity = current.SelectMany(s => s.Sprints.SelectMany(sp => sp.Tasks)
                .Where(t => t.AssigneeId is not null && t.UpdatedUtc > now.AddDays(-14))
                .Select(t => (Squad: s, Task: t, Member: s.Members.FirstOrDefault(m => m.StudentId == t.AssigneeId))))
            .Where(x => x.Member is not null)
            .Select(x => new SquadActivityDto("TaskMoved", x.Member!.StudentId, x.Member.FullName, x.Member.PhotoUrl, x.Squad.Id, x.Squad.Name,
                x.Task.Title, x.Task.Status.ToString(), x.Task.UpdatedUtc))
            .Concat(rows.Where(r => r.SubmittedUtc is not null)
                .Select(r => new SquadActivityDto("Submitted", null, null, null, r.Id, r.Name, null, null, r.SubmittedUtc!.Value)))
            .OrderByDescending(a => a.AtUtc).Take(6).ToList();

        return new OverviewDto(stats, actions.Take(8).ToList(), week.OrderBy(e => e.AtUtc).ToList(), rows.OrderBy(r => r.Name).ToList(), activity);
    }
}

/// <summary>The count on the Reviews icon of the sidebar.</summary>
public sealed class GetMentorAreaBadgesHandler(ICurrentMentor currentMentor, IMentorAreaRepository repo)
{
    public async Task<Result<MentorAreaBadgesDto>> HandleAsync(CancellationToken cancellationToken) =>
        new MentorAreaBadgesDto((await repo.GetSquadsAsync(currentMentor.Id, null, cancellationToken)).Count(s => s.Status == ProjectStatus.InReview));
}

/// <summary>"Search my students and squads…": the mentor's squads and their members, and their mentees.</summary>
public sealed class SearchMentorAreaHandler(ICurrentMentor currentMentor, IMentorAreaRepository repo)
{
    public async Task<Result<MentorAreaSearchDto>> HandleAsync(string? q, CancellationToken cancellationToken)
    {
        var text = q?.Trim() ?? "";
        if (text.Length < 2) return new MentorAreaSearchDto([], []);
        bool Match(string value) => value.Contains(text, StringComparison.OrdinalIgnoreCase);

        var squads = await repo.GetSquadsAsync(currentMentor.Id, null, cancellationToken);
        var found = squads.Where(s => Match(s.Name) || Match(s.ProjectTitle)).Take(5).Select(s => new SearchSquadDto(s.Id, s.Name, s.ProjectTitle)).ToList();
        var students = squads.OrderBy(s => s.Status == ProjectStatus.Completed)
            .SelectMany(s => s.Members.Select(m => new SearchStudentDto(m.StudentId, m.FullName, m.PhotoUrl, s.Name)))
            .Concat((await repo.GetMenteesAsync(currentMentor.Id, cancellationToken)).Select(m => new SearchStudentDto(m.Id, m.Name, m.PhotoUrl, null)))
            .Where(s => Match(s.FullName)).DistinctBy(s => s.Id).Take(6).ToList();
        return new MentorAreaSearchDto(found, students);
    }
}

/// <summary>One monitored squad in full (M3).</summary>
public sealed class GetMentorSquadDetailHandler(ICurrentMentor currentMentor, IMentorAreaRepository repo, TimeProvider clock, Chat.IChatLinkSigner signer)
{
    public async Task<Result<SquadDetailDto>> HandleAsync(Guid squadId, CancellationToken cancellationToken)
    {
        var found = await MentorAreaAccess.SquadAsync(repo, currentMentor.Id, squadId, cancellationToken);
        if (found.Value is not { } squad) return found.Error!;
        var scores = await MentorAreaAccess.RoundScoresAsync(repo, squadId, cancellationToken);
        var now = clock.GetUtcNow().UtcDateTime;
        return MentorAreaViews.Detail(squad, scores, now, SchoolCalendar.Today(clock), id => Interns.TaskViews.EvidenceImageUrl(id, signer, now));
    }
}

/// <summary>The admin reads any squad as its monitor sees it: sprints, board, members, links, reviews and delays.</summary>
public sealed class GetAdminSquadMonitorViewHandler(IMentorAreaRepository repo, TimeProvider clock, Chat.IChatLinkSigner signer)
{
    public async Task<Result<SquadDetailDto>> HandleAsync(Guid squadId, CancellationToken cancellationToken)
    {
        if (await repo.GetSquadAsync(squadId, cancellationToken) is not { } squad) return MentorAreaErrors.SquadNotFound;
        var scores = await MentorAreaAccess.RoundScoresAsync(repo, squadId, cancellationToken);
        var now = clock.GetUtcNow().UtcDateTime;
        return MentorAreaViews.Detail(squad, scores, now, SchoolCalendar.Today(clock), id => Interns.TaskViews.EvidenceImageUrl(id, signer, now));
    }
}

/// <summary>Opens every link of the squad and records whether it is reachable, expired or not reachable.</summary>
public sealed class CheckSquadLinksHandler(
    ICurrentMentor currentMentor, IMentorAreaRepository repo, ILinkChecker checker, IUnitOfWork unitOfWork, TimeProvider clock)
{
    public async Task<Result<IReadOnlyList<LinkRowDto>>> HandleAsync(Guid squadId, CancellationToken cancellationToken)
    {
        var found = await MentorAreaAccess.SquadAsync(repo, currentMentor.Id, squadId, cancellationToken);
        if (found.Value is null) return found.Error!;
        var now = clock.GetUtcNow().UtcDateTime;
        var links = await repo.GetLinksAsync(squadId, cancellationToken);
        var results = await Task.WhenAll(links.Select(l => checker.CheckAsync(l.Url, cancellationToken)));
        for (var i = 0; i < links.Count; i++) links[i].RecordCheck(results[i], now);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        var squad = (await repo.GetSquadsAsync(currentMentor.Id, squadId, cancellationToken)).Single();
        return MentorAreaViews.Detail(squad, new Dictionary<int, decimal?>(), now, SchoolCalendar.Today(clock)).Links.ToList();
    }
}

/// <summary>The monitor marks the squad late in its sprint; the admins and the squad's students are told.</summary>
public sealed class MarkSquadLateHandler(
    ICurrentMentor currentMentor, IMentorAreaRepository repo, IUnitOfWork unitOfWork, NotificationService notifications, AdminNotifier admins, TimeProvider clock)
{
    public async Task<Result<DelayDto>> HandleAsync(Guid squadId, MarkLateRequest request, CancellationToken cancellationToken)
    {
        if (request.Reason is not { } reason)
            return Error.Validation(new Dictionary<string, string[]> { ["reason"] = ["Choose why the squad is late."] });
        var found = await MentorAreaAccess.SquadAsync(repo, currentMentor.Id, squadId, cancellationToken);
        if (found.Value is not { } squad) return found.Error!;
        if (squad.Status == ProjectStatus.Completed) return MentorAreaErrors.SquadCompleted;

        var sprint = MentorAreaRules.ActiveSprint(squad);
        var delay = new SquadDelay(squadId, sprint?.Id, currentMentor.Id, reason, request.Note, clock.GetUtcNow().UtcDateTime);
        repo.Add(delay);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        var sprintName = sprint?.Name ?? "";
        foreach (var member in squad.Members)
            await notifications.SendAsync(member.StudentId, NotificationType.SquadMarkedLate, "/learner/internship", squad.Name,
                $"المشرف سجّل أن فريق {squad.Name} متأخر في {sprintName}.", $"Your monitor marked {squad.Name} as late in {sprintName}.", cancellationToken);
        await admins.NotifyAsync(NotificationType.SquadMarkedLate, "/admin/squads", squad.Name,
            $"فريق {squad.Name} متأخر في {sprintName}.", $"{squad.Name} is late in {sprintName}.", cancellationToken);
        return new DelayDto(delay.Id, delay.SprintId, sprint?.Name, delay.Reason.ToString(), delay.Note, delay.CreatedUtc);
    }
}

/// <summary>The monitor proposes a new end date for the running sprint; it waits for the admin.</summary>
public sealed class ProposeDateChangeHandler(
    ICurrentMentor currentMentor, IMentorAreaRepository repo, IUnitOfWork unitOfWork, AdminNotifier admins, TimeProvider clock)
{
    public async Task<Result<DateChangeDto>> HandleAsync(Guid squadId, ProposeDateChangeRequest request, CancellationToken cancellationToken)
    {
        var found = await MentorAreaAccess.SquadAsync(repo, currentMentor.Id, squadId, cancellationToken);
        if (found.Value is not { } squad) return found.Error!;
        if (request.ProposedEndDate is not { } date || date < SchoolCalendar.Today(clock)) return MentorAreaErrors.InvalidDate;
        if (squad.Status == ProjectStatus.Completed) return MentorAreaErrors.SquadCompleted;
        if (squad.PendingDateChange is not null) return MentorAreaErrors.DateChangePending;
        if (await repo.GetActiveSprintAsync(squadId, cancellationToken) is not { } sprint) return MentorAreaErrors.NoActiveSprint;

        var change = new SprintDateChangeRequest(squadId, sprint.Id, currentMentor.Id, sprint.EndDate, date, request.Reason ?? "", clock.GetUtcNow().UtcDateTime);
        repo.Add(change);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        await admins.NotifyAsync(NotificationType.SprintDateChangeRequested, "/admin/squads", squad.Name,
            $"طلب تغيير موعد {sprint.Name} لفريق {squad.Name} إلى {date:yyyy-MM-dd}.",
            $"{squad.Name}: move the end of {sprint.Name} to {date:yyyy-MM-dd}?", cancellationToken);
        return new DateChangeDto(change.Id, change.CurrentEndDate, change.ProposedEndDate, change.Reason, change.Status.ToString(), change.CreatedUtc);
    }
}

/// <summary>The mentor reports a problem to the admins, about one of their squads or its students.</summary>
public sealed class SendMentorReportHandler(
    ICurrentMentor currentMentor, IMentorAreaRepository repo, IUnitOfWork unitOfWork, AdminNotifier admins, TimeProvider clock)
{
    public async Task<Result<MentorReportDto>> HandleAsync(SendMentorReportRequest request, CancellationToken cancellationToken)
    {
        if (request.Category is not { } category)
            return Error.Validation(new Dictionary<string, string[]> { ["category"] = ["Choose what the report is about."] });
        string? squadName = null;
        if (request.SquadId is { } squadId)
        {
            var found = await MentorAreaAccess.SquadAsync(repo, currentMentor.Id, squadId, cancellationToken);
            if (found.Value is not { } squad) return found.Error!;
            if (request.StudentId is { } sid && squad.Members.All(m => m.StudentId != sid)) return MentorAreaErrors.NotAMember;
            squadName = squad.Name;
        }
        else if (request.StudentId is not null) return MentorAreaErrors.NotAMember;

        var report = new MentorReport(currentMentor.Id, request.SquadId, request.StudentId, category, request.Message ?? "", clock.GetUtcNow().UtcDateTime);
        repo.Add(report);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        var mentor = await repo.GetMentorNameAsync(currentMentor.Id, cancellationToken) ?? "";
        await admins.NotifyAsync(NotificationType.MentorReportSent, "/admin/notifications", squadName ?? mentor,
            $"بلاغ جديد من {mentor}{(squadName is null ? "" : $" عن {squadName}")}.",
            $"New report from {mentor}{(squadName is null ? "" : $" about {squadName}")}.", cancellationToken);
        return (await repo.GetReportsAsync(currentMentor.Id, null, cancellationToken)).First(r => r.Id == report.Id);
    }
}

public sealed class GetMyMentorReportsHandler(ICurrentMentor currentMentor, IMentorAreaRepository repo)
{
    public async Task<Result<IReadOnlyList<MentorReportDto>>> HandleAsync(CancellationToken cancellationToken) =>
        (await repo.GetReportsAsync(currentMentor.Id, null, cancellationToken)).ToList();
}

// ---------- Review sheet ----------

/// <summary>The review screen (M4): the work, each student's review of the round, and the squad decision draft.</summary>
public sealed class GetReviewSheetHandler(ICurrentMentor currentMentor, IMentorAreaRepository repo)
{
    public async Task<Result<ReviewSheetDto>> HandleAsync(Guid squadId, int? round, CancellationToken cancellationToken)
    {
        var found = await MentorAreaAccess.SquadAsync(repo, currentMentor.Id, squadId, cancellationToken);
        if (found.Value is not { } squad) return found.Error!;
        var current = MentorAreaViews.CurrentRound(squad);
        var shown = round is { } r && r >= 1 && r <= current ? r : current;
        var readOnly = shown != current || squad.Status != ProjectStatus.InReview;

        var reviews = (await repo.GetStudentReviewsAsync(squadId, shown, cancellationToken)).ToDictionary(x => x.StudentId);
        var tasks = squad.Sprints.SelectMany(s => s.Tasks).ToList();
        var draft = readOnly ? null : await repo.GetDraftAsync(squadId, currentMentor.Id, cancellationToken);
        var past = squad.Reviews.FirstOrDefault(x => x.Round == shown);
        return new ReviewSheetDto(
            squad.Id, squad.Name, squad.ProjectTitle, squad.ProjectDescription, squad.Level.ToString(), shown, readOnly,
            past?.SubmittedUtc ?? MentorAreaRules.SubmittedUtc(squad), readOnly ? null : MentorAreaRules.ReviewDueUtc(squad),
            tasks.Count(t => t.Status == SquadTaskStatus.Done), tasks.Count,
            tasks.Where(t => t.Status == SquadTaskStatus.Done).Sum(t => t.StoryPoints), tasks.Sum(t => t.StoryPoints),
            squad.Members.Select(m => new MemberWorkDto(m.StudentId, m.FullName, m.PhotoUrl, m.Role.ToString(),
                tasks.Count(t => t.AssigneeId == m.StudentId && t.Status == SquadTaskStatus.Done),
                squad.Links.Where(l => l.StudentId == m.StudentId).Select(l => new WorkLinkRefDto(l.Kind.ToString(), l.Url)).ToList())).ToList(),
            squad.Members.Select(m => MentorAreaViews.StudentReview(m, reviews.GetValueOrDefault(m.StudentId))).ToList(),
            past?.Decision.ToString() ?? draft?.Decision?.ToString(), past?.Feedback ?? draft?.Feedback);
    }
}

/// <summary>Saves one student's review of the waiting round, as a draft or done.</summary>
public sealed class SaveStudentReviewHandler(ICurrentMentor currentMentor, IMentorAreaRepository repo, IUnitOfWork unitOfWork, TimeProvider clock)
{
    public async Task<Result<StudentReviewDto>> HandleAsync(Guid squadId, Guid studentId, SaveStudentReviewRequest request, CancellationToken cancellationToken)
    {
        var found = await MentorAreaAccess.SquadAsync(repo, currentMentor.Id, squadId, cancellationToken);
        if (found.Value is not { } squad) return found.Error!;
        if (squad.Status != ProjectStatus.InReview) return InternsErrors.ProjectNotInReview;
        if (squad.Members.FirstOrDefault(m => m.StudentId == studentId) is not { } member) return MentorAreaErrors.NotAMember;

        var round = MentorAreaViews.CurrentRound(squad);
        var now = clock.GetUtcNow().UtcDateTime;
        var review = (await repo.GetStudentReviewsAsync(squadId, round, cancellationToken)).FirstOrDefault(r => r.StudentId == studentId);
        if (review is null)
        {
            review = new StudentReview(squadId, studentId, currentMentor.Id, round, now);
            repo.Add(review);
        }
        review.Save(request.QualityOfWork, request.DeliveredOnTime, request.Teamwork, request.Communication, request.RoleSkills,
            request.Strengths, request.ToImprove, request.ShareWithStudent ?? true, request.Done ?? false, now);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return MentorAreaViews.StudentReview(member, review);
    }
}

/// <summary>"Save draft": keeps the squad decision and feedback without submitting.</summary>
public sealed class SaveReviewDraftHandler(ICurrentMentor currentMentor, IMentorAreaRepository repo, IUnitOfWork unitOfWork, TimeProvider clock)
{
    public async Task<Result<bool>> HandleAsync(Guid squadId, SaveReviewDraftRequest request, CancellationToken cancellationToken)
    {
        var found = await MentorAreaAccess.SquadAsync(repo, currentMentor.Id, squadId, cancellationToken);
        if (found.Value is not { } squad) return found.Error!;
        if (squad.Status != ProjectStatus.InReview) return InternsErrors.ProjectNotInReview;
        var draft = await repo.GetDraftAsync(squadId, currentMentor.Id, cancellationToken);
        if (draft is null)
        {
            draft = new SquadReviewDraft(squadId, currentMentor.Id);
            repo.Add(draft);
        }
        draft.Save(request.Decision, request.Feedback, clock.GetUtcNow().UtcDateTime);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return true;
    }
}

/// <summary>
/// Submits the round: every student's review must be done; then the squad decision is recorded as in
/// POST squads/{id}/review, with the round's average score, and each student whose review is shared is told.
/// </summary>
public sealed class SubmitReviewSheetHandler(
    ICurrentMentor currentMentor, IMentorAreaRepository repo, ReviewProjectHandler review, IUnitOfWork unitOfWork, NotificationService notifications,
    TimeProvider clock)
{
    public async Task<Result<ProjectStatusDto>> HandleAsync(Guid squadId, ReviewProjectRequest request, CancellationToken cancellationToken)
    {
        var found = await MentorAreaAccess.SquadAsync(repo, currentMentor.Id, squadId, cancellationToken);
        if (found.Value is not { } squad) return found.Error!;
        if (squad.Status != ProjectStatus.InReview) return InternsErrors.ProjectNotInReview;
        var round = MentorAreaViews.CurrentRound(squad);
        var reviews = await repo.GetStudentReviewsAsync(squadId, round, cancellationToken);
        if (squad.Members.Any(m => reviews.FirstOrDefault(r => r.StudentId == m.StudentId) is not { IsDone: true })) return MentorAreaErrors.ReviewsIncomplete;

        var scores = reviews.Where(r => r.Overall is not null).Select(r => r.Overall!.Value).ToList();
        var average = scores.Count == 0 ? (decimal?)null : Math.Round(scores.Average(), 1);
        var result = await review.HandleAsync(squadId, request, cancellationToken, round, average, MentorAreaRules.SubmittedUtc(squad));
        if (!result.IsSuccess) return result;

        var now = clock.GetUtcNow().UtcDateTime;
        foreach (var r in reviews) r.Submit(now);
        if (await repo.GetDraftAsync(squadId, currentMentor.Id, cancellationToken) is { } draft) draft.Save(null, null, now);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        var approved = request.Decision == ReviewDecision.Approved;
        foreach (var member in squad.Members)
            await notifications.SendAsync(member.StudentId, NotificationType.ProjectReviewed, "/learner/internship", squad.Name,
                approved ? $"المشرف وافق على مشروع {squad.ProjectTitle}." : $"المشرف طلب تعديلات على مشروع {squad.ProjectTitle}.",
                approved ? $"Your monitor approved {squad.ProjectTitle}." : $"Your monitor asked for changes to {squad.ProjectTitle}.", cancellationToken);
        return result;
    }
}

/// <summary>The Reviews page (M4): waiting squads oldest first, drafts, the student reviews and the history with turnaround.</summary>
public sealed class GetMentorReviewsHandler(ICurrentMentor currentMentor, IMentorAreaRepository repo, TimeProvider clock)
{
    public async Task<Result<ReviewsPageDto>> HandleAsync(CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        var squads = await repo.GetSquadsAsync(currentMentor.Id, null, cancellationToken);
        var byId = squads.ToDictionary(s => s.Id);
        var studentReviews = await repo.GetMentorStudentReviewsAsync(currentMentor.Id, cancellationToken);
        var drafts = (await repo.GetDraftsAsync(currentMentor.Id, cancellationToken)).ToDictionary(d => d.SquadId);

        var waiting = squads.Where(s => s.Status == ProjectStatus.InReview && MentorAreaRules.SubmittedUtc(s) is not null)
            .Select(s => new WaitingReviewDto(s.Id, s.Name, s.ProjectTitle, s.Level.ToString(), s.Members.Count(m => m.SubmittedUtc is not null),
                s.Members.Count, MentorAreaRules.SubmittedUtc(s)!.Value, MentorAreaRules.ReviewDueUtc(s)!.Value))
            .OrderBy(w => w.SubmittedUtc).ToList();

        var draftRows = new List<DraftReviewDto>();
        foreach (var s in squads.Where(s => s.Status == ProjectStatus.InReview))
        {
            var round = MentorAreaViews.CurrentRound(s);
            var mine = studentReviews.Where(r => r.SquadId == s.Id && r.Round == round).ToList();
            var draft = drafts.GetValueOrDefault(s.Id);
            if (mine.Count == 0 && draft?.Decision is null && draft?.Feedback is null) continue;
            var updated = mine.Select(r => r.UpdatedUtc).Append(draft?.UpdatedUtc ?? DateTime.MinValue).Max();
            draftRows.Add(new DraftReviewDto(s.Id, s.Name, s.ProjectTitle, round, mine.Count(r => r.IsDone), s.Members.Count, updated));
        }

        var studentRows = studentReviews.Where(r => r.SubmittedUtc is not null && byId.ContainsKey(r.SquadId))
            .Select(r =>
            {
                var s = byId[r.SquadId];
                var m = s.Members.FirstOrDefault(x => x.StudentId == r.StudentId);
                return new StudentReviewRowDto(s.Id, s.Name, r.Round, r.StudentId, m?.FullName ?? "Former member", m?.PhotoUrl, m?.Role.ToString() ?? "",
                    r.Overall, r.ShareWithStudent, r.SubmittedUtc!.Value);
            }).OrderByDescending(r => r.SubmittedUtc).ToList();

        var history = squads.SelectMany(s => s.Reviews.Select(r => new HistoryReviewDto(s.Id, s.Name, s.ProjectTitle, r.Round, r.Decision.ToString(),
                r.AverageScore, r.CreatedUtc, r.SubmittedUtc is { } at ? Math.Round((r.CreatedUtc - at).TotalDays, 1) : null)))
            .OrderByDescending(h => h.ReviewedUtc).ToList();

        var timed = history.Where(h => h.DaysToReview is not null).ToList();
        var months = Enumerable.Range(0, 5).Select(i => now.AddMonths(i - 4)).Select(d =>
        {
            var inMonth = history.Where(h => h.ReviewedUtc.Year == d.Year && h.ReviewedUtc.Month == d.Month).ToList();
            var withDays = inMonth.Where(h => h.DaysToReview is not null).ToList();
            return new MonthTurnaroundDto($"{d:yyyy-MM}", withDays.Count == 0 ? null : Math.Round(withDays.Average(h => h.DaysToReview!.Value), 1), inMonth.Count);
        }).ToList();
        var turnaround = new TurnaroundDto(
            timed.Count == 0 ? null : Math.Round(timed.Average(h => h.DaysToReview!.Value), 1),
            history.Count(h => h.ReviewedUtc.Year == now.Year && h.ReviewedUtc.Month == now.Month),
            timed.Count == 0 ? null : (int)Math.Round(100.0 * timed.Count(h => h.DaysToReview <= MentorAreaRules.ReviewDays) / timed.Count),
            months);

        return new ReviewsPageDto(waiting, draftRows.OrderBy(d => d.UpdatedUtc).ToList(), studentRows, history, turnaround);
    }
}

// ---------- Squad chat for the monitor ----------

/// <summary>The squad's group chat as its monitor sees it: the last 50 messages, oldest first.</summary>
public sealed class GetMonitorSquadChatHandler(ICurrentMentor currentMentor, IMentorAreaRepository repo, IInternsRepository interns)
{
    public async Task<Result<ChatMessagesResponse>> HandleAsync(Guid squadId, DateTime? before, CancellationToken cancellationToken)
    {
        var found = await MentorAreaAccess.SquadAsync(repo, currentMentor.Id, squadId, cancellationToken);
        if (found.Value is null) return found.Error!;
        var info = (await interns.GetSquadByIdAsync(squadId, cancellationToken))!;
        var page = await interns.GetChatMessagesAsync(squadId, currentMentor.Id, null, before?.ToUniversalTime(), SquadChat.PageSize + 1, cancellationToken);
        var people = SquadChat.Everyone(info);
        var messages = page.Take(SquadChat.PageSize).Reverse().Select(m => SquadChat.ToDto(m, people, currentMentor.Id)).ToList();
        return new ChatMessagesResponse(messages, page.Count > SquadChat.PageSize);
    }
}

/// <summary>The monitor writes in the squad's group chat; the squad hears it live.</summary>
public sealed class SendMonitorSquadChatHandler(
    ICurrentMentor currentMentor, IMentorAreaRepository repo, IInternsRepository interns, IUnitOfWork unitOfWork, ILiveUpdates live, TimeProvider clock)
{
    public async Task<Result<ChatMessageDto>> HandleAsync(Guid squadId, SquadChatSendRequest request, CancellationToken cancellationToken)
    {
        var body = request.Body?.Trim() ?? "";
        if (body.Length is 0 or > SquadChatMessage.BodyMaxLength)
            return Error.Validation(new Dictionary<string, string[]> { ["body"] = [$"Write a message of 1 to {SquadChatMessage.BodyMaxLength} characters."] });
        var found = await MentorAreaAccess.SquadAsync(repo, currentMentor.Id, squadId, cancellationToken);
        if (found.Value is null) return found.Error!;
        var info = (await interns.GetSquadByIdAsync(squadId, cancellationToken))!;

        var now = clock.GetUtcNow().UtcDateTime;
        var message = new SquadChatMessage { SquadId = squadId, SenderId = currentMentor.Id, RecipientId = null, Body = body, SentUtc = now };
        interns.Add(message);
        // Writing counts as reading the chat.
        if (await interns.GetChatReadAsync(squadId, currentMentor.Id, Guid.Empty, cancellationToken) is { } read) read.LastReadUtc = now;
        else interns.Add(new SquadChatRead { SquadId = squadId, ReaderId = currentMentor.Id, PartnerId = Guid.Empty, LastReadUtc = now });
        await unitOfWork.SaveChangesAsync(cancellationToken);

        var dto = SquadChat.ToDto(new ChatMessageInfo(message.Id, message.SenderId, null, body, now), SquadChat.Everyone(info), currentMentor.Id);
        await live.ChatMessageAsync(squadId,
            new ChatMessageEvent(dto.Id, squadId, dto.SenderId, dto.SenderName, dto.SenderPhotoUrl, null, dto.Body, dto.SentUtc), cancellationToken);
        return dto;
    }
}

public sealed class MarkMonitorSquadChatReadHandler(
    ICurrentMentor currentMentor, IMentorAreaRepository repo, IInternsRepository interns, IUnitOfWork unitOfWork, TimeProvider clock)
{
    public async Task<Result<bool>> HandleAsync(Guid squadId, CancellationToken cancellationToken)
    {
        var found = await MentorAreaAccess.SquadAsync(repo, currentMentor.Id, squadId, cancellationToken);
        if (found.Value is null) return found.Error!;
        var now = clock.GetUtcNow().UtcDateTime;
        if (await interns.GetChatReadAsync(squadId, currentMentor.Id, Guid.Empty, cancellationToken) is { } read) read.LastReadUtc = now;
        else interns.Add(new SquadChatRead { SquadId = squadId, ReaderId = currentMentor.Id, PartnerId = Guid.Empty, LastReadUtc = now });
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return true;
    }
}

// ---------- The admin's side ----------

/// <summary>The sprint date changes the monitors proposed; pending ones by default.</summary>
public sealed class GetDateChangeRequestsHandler(IMentorAreaRepository repo)
{
    public async Task<Result<IReadOnlyList<DateChangeRowDto>>> HandleAsync(RequestStatus? status, CancellationToken cancellationToken) =>
        (await repo.GetDateChangesAsync(status, cancellationToken)).ToList();
}

/// <summary>Approve moves the sprint's end date; either way the monitor and the squad's students are told.</summary>
public sealed class DecideDateChangeHandler(IMentorAreaRepository repo, IUnitOfWork unitOfWork, NotificationService notifications, TimeProvider clock)
{
    public async Task<Result<DateChangeRowDto>> HandleAsync(Guid id, bool approve, DecideDateChangeRequest request, CancellationToken cancellationToken)
    {
        if (await repo.GetDateChangeAsync(id, cancellationToken) is not { } change) return MentorAreaErrors.DateChangeNotFound;
        var now = clock.GetUtcNow().UtcDateTime;
        if (approve) change.Approve(now);
        else change.Reject(request.Note, now);
        if (approve && await repo.GetSprintAsync(change.SprintId, cancellationToken) is { } sprint) sprint.EndDate = change.ProposedEndDate;
        await unitOfWork.SaveChangesAsync(cancellationToken);

        var row = (await repo.GetDateChangesAsync(null, cancellationToken)).First(r => r.Id == id);
        var type = approve ? NotificationType.SprintDateChangeApproved : NotificationType.SprintDateChangeRejected;
        var date = $"{change.ProposedEndDate:yyyy-MM-dd}";
        await notifications.SendAsync(change.MentorId, type, $"/mentor/squads/{change.SquadId}", row.SquadName,
            approve ? $"الأدمن وافق على موعد {date} لفريق {row.SquadName}." : $"الأدمن رفض تغيير موعد فريق {row.SquadName}.",
            approve ? $"The Admin moved {row.SquadName}'s sprint end to {date}." : $"The Admin kept {row.SquadName}'s sprint date.", cancellationToken);
        if (approve)
            foreach (var student in await repo.GetCurrentMemberIdsAsync(change.SquadId, cancellationToken))
                await notifications.SendAsync(student, type, "/learner/internship", row.SquadName,
                    $"موعد نهاية {row.SprintName} أصبح {date}.", $"{row.SprintName} now ends on {date}.", cancellationToken);
        return row;
    }
}

public sealed class GetMentorReportsForAdminHandler(IMentorAreaRepository repo)
{
    public async Task<Result<IReadOnlyList<MentorReportDto>>> HandleAsync(bool? answered, CancellationToken cancellationToken) =>
        (await repo.GetReportsAsync(null, answered, cancellationToken)).ToList();
}

/// <summary>The admin answers a mentor's report; the mentor is told ("Admin replied to your report").</summary>
public sealed class ReplyMentorReportHandler(
    ICurrentAdmin currentAdmin, IMentorAreaRepository repo, IUnitOfWork unitOfWork, NotificationService notifications, TimeProvider clock)
{
    public async Task<Result<MentorReportDto>> HandleAsync(Guid id, ReplyMentorReportRequest request, CancellationToken cancellationToken)
    {
        if (await repo.GetReportAsync(id, cancellationToken) is not { } report) return MentorAreaErrors.ReportNotFound;
        report.Reply(currentAdmin.Id, request.Reply ?? "", clock.GetUtcNow().UtcDateTime);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        await notifications.SendAsync(report.MentorId, NotificationType.MentorReportAnswered, "/mentor/dashboard", null,
            "الأدمن رد على بلاغك.", "The Admin replied to your report.", cancellationToken);
        return (await repo.GetReportsAsync(null, null, cancellationToken)).First(r => r.Id == id);
    }
}
