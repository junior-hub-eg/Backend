using JuniorHub.Application.Abstractions;
using JuniorHub.Application.Admin;
using JuniorHub.Application.Common;
using JuniorHub.Application.Platform;
using JuniorHub.Domain.Enums;
using JuniorHub.Domain.Interns;

namespace JuniorHub.Application.Interns;

// ---------- Phase D: the internship watch (decisions of 1 Dec 2026) ----------

/// <param name="LastActiveUtc">The member's last task change, GitHub or Figma activity, submit or join.</param>
/// <param name="OnLeave">An approved leave covers today.</param>
public sealed record WatchedMember(SquadMember Member, string FullName, DateTime LastActiveUtc, bool OnLeave);

/// <summary>A squad working on its project, tracked so the watch can record what it sent.</summary>
public sealed record WatchedSquad(Squad Squad, Sprint? ActiveSprint, IReadOnlyList<SquadTask> Tasks, IReadOnlyList<WatchedMember> Members);

public interface IInternWatchRepository
{
    /// <summary>Every squad whose project is revealed and in progress, with its tasks and current members.</summary>
    Task<IReadOnlyList<WatchedSquad>> LoadAsync(DateOnly today, CancellationToken cancellationToken);
}

/// <summary>Why a squad is at risk. Shared by the watch and the views so both say the same.</summary>
public static class SquadRisk
{
    public const string BehindSchedule = "BehindSchedule";
    public const string LateTasks = "LateTasks";
    public const string BlockedTasks = "BlockedTasks";
    public const string InactiveMembers = "InactiveMembers";

    /// <summary>The student is nudged after this many idle days.</summary>
    public const int NudgeDays = 3;

    /// <summary>The monitor is alerted after this many (the same as the mentor area's Inactive warning).</summary>
    public const int AlertDays = MentorArea.MentorAreaRules.InactiveDays;

    public const int LateTasksAtRisk = 2;
    public const int BlockedDaysAtRisk = 2;

    public static IReadOnlyList<string> Reasons(WatchedSquad squad, DateTime nowUtc, DateOnly today)
    {
        var reasons = new List<string>();
        var current = squad.Members.Select(m => m.Member.StudentId).ToHashSet();
        var open = squad.Tasks.Where(t => t.AssigneeStudentId is { } a && current.Contains(a)).ToList();

        if (squad.ActiveSprint is { } sprint && open.Count > 0)
        {
            var length = sprint.EndDate.DayNumber - sprint.StartDate.DayNumber + 1;
            var elapsed = Math.Clamp(today.DayNumber - sprint.StartDate.DayNumber + 1, 0, length);
            var tasks = squad.Tasks.Where(t => t.SprintId == sprint.Id).ToList();
            var points = tasks.Sum(t => t.StoryPoints);
            var done = tasks.Where(t => t.Status == SquadTaskStatus.Done).Sum(t => t.StoryPoints);
            var elapsedPercent = length == 0 ? 0 : 100m * elapsed / length;
            var donePercent = points == 0 ? 100m : 100m * done / points;
            if (elapsedPercent >= 50 && donePercent + 30 < elapsedPercent) reasons.Add(BehindSchedule);
        }
        if (open.Count(t => t.IsLate(nowUtc)) >= LateTasksAtRisk) reasons.Add(LateTasks);
        if (open.Any(t => t.BlockedUtc is { } at && (nowUtc - at).TotalDays >= BlockedDaysAtRisk)) reasons.Add(BlockedTasks);
        var active = squad.Members.Where(m => !m.OnLeave && m.Member.SubmittedUtc is null).ToList();
        if (active.Count > 0 && active.Count(m => (nowUtc - m.LastActiveUtc).TotalDays >= AlertDays) * 2 >= active.Count)
            reasons.Add(InactiveMembers);
        return reasons;
    }

    public static IReadOnlyList<string> Parse(string? reasons) =>
        string.IsNullOrEmpty(reasons) ? [] : reasons.Split(',', StringSplitOptions.RemoveEmptyEntries);
}

/// <summary>
/// Every hour (and a minute after start-up): the deadline reminders (the day before and the day itself), the inactivity
/// nudge to the student and alert to the monitor, and the squad-at-risk flag with a note to the monitor and the admins
/// when it turns on. Each is sent once; members on an approved leave are left alone.
/// </summary>
public sealed class InternWatchJob(
    IInternWatchRepository watch, NotificationService notifications, AdminNotifier admins, IUnitOfWork unitOfWork, TimeProvider clock)
{
    private const string StudentLink = "/learner/interns/internship";

    private int _sent;

    /// <summary>Runs the watch once; returns how many squads it checked, notifications it sent and squads at risk.</summary>
    public async Task<(int Squads, int Sent, int AtRisk)> RunAsync(CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        var today = SchoolCalendar.Today(clock);
        var squads = await watch.LoadAsync(today, cancellationToken);
        foreach (var squad in squads)
        {
            var members = squad.Members.ToDictionary(m => m.Member.StudentId);
            await RemindAsync(squad, members, now, today, cancellationToken);
            await WatchIdleAsync(squad, now, cancellationToken);
            await FlagRiskAsync(squad, now, today, cancellationToken);
        }
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return (squads.Count, _sent, squads.Count(s => s.Squad.AtRiskSinceUtc is not null));
    }

    private async Task RemindAsync(
        WatchedSquad squad, IReadOnlyDictionary<Guid, WatchedMember> members, DateTime now, DateOnly today, CancellationToken cancellationToken)
    {
        foreach (var task in squad.Tasks.Where(t => t.Status is SquadTaskStatus.ToDo or SquadTaskStatus.InProgress && t.DueUtc is not null))
        {
            if (task.AssigneeStudentId is not { } studentId || !members.TryGetValue(studentId, out var member) || member.OnLeave) continue;
            var due = DateOnly.FromDateTime(task.DueUtc!.Value);
            if (due == today && task.DueTodayRemindedUtc is null)
            {
                task.MarkDueTodayReminded(now);
                _sent++;
                await notifications.SendAsync(studentId, NotificationType.TaskDueToday, StudentLink, task.Title,
                    $"اليوم آخر موعد لتسليم المهمة «{task.Title}».", $"Today is the deadline for the task \"{task.Title}\".", cancellationToken);
            }
            else if (due == today.AddDays(1) && task.DueSoonRemindedUtc is null)
            {
                task.MarkDueSoonReminded(now);
                _sent++;
                await notifications.SendAsync(studentId, NotificationType.TaskDueTomorrow, StudentLink, task.Title,
                    $"غدًا آخر موعد لتسليم المهمة «{task.Title}».", $"The task \"{task.Title}\" is due tomorrow.", cancellationToken);
            }
        }
    }

    private async Task WatchIdleAsync(WatchedSquad squad, DateTime now, CancellationToken cancellationToken)
    {
        foreach (var m in squad.Members.Where(m => !m.OnLeave && m.Member.SubmittedUtc is null))
        {
            var idleDays = (now - m.LastActiveUtc).TotalDays;
            var member = m.Member;
            if (idleDays >= SquadRisk.NudgeDays && (member.InactiveNudgedUtc is null || member.InactiveNudgedUtc < m.LastActiveUtc))
            {
                member.InactiveNudgedUtc = now;
                _sent++;
                await notifications.SendAsync(member.StudentId, NotificationType.InactiveNudge, StudentLink, squad.Squad.Name,
                    "لم نرَ أي نشاط منك منذ أيام. فريقك بانتظارك، فحرّك مهمة أو أرسل تحديثًا.",
                    "We have not seen any activity from you for a few days. Your squad is waiting: move a task or post an update.",
                    cancellationToken);
            }
            if (idleDays >= SquadRisk.AlertDays && squad.Squad.MonitorId is { } monitorId
                && (member.InactiveAlertedUtc is null || member.InactiveAlertedUtc < m.LastActiveUtc))
            {
                member.InactiveAlertedUtc = now;
                var days = (int)Math.Floor(idleDays);
                _sent++;
                await notifications.SendAsync(monitorId, NotificationType.MemberInactive, $"/mentor/squads/{squad.Squad.Id}", m.FullName,
                    $"لا نشاط من {m.FullName} في سكواد {squad.Squad.Name} منذ {days} أيام.",
                    $"{m.FullName} of the {squad.Squad.Name} squad has been inactive for {days} days.", cancellationToken);
            }
        }
    }

    private async Task FlagRiskAsync(WatchedSquad squad, DateTime now, DateOnly today, CancellationToken cancellationToken)
    {
        var reasons = SquadRisk.Reasons(squad, now, today);
        var s = squad.Squad;
        if (reasons.Count == 0)
        {
            (s.AtRiskSinceUtc, s.RiskReasons) = (null, null);
            return;
        }
        var text = string.Join(',', reasons);
        var turnedOn = s.AtRiskSinceUtc is null;
        s.RiskReasons = text;
        if (!turnedOn) return;
        s.AtRiskSinceUtc = now;

        var ar = $"سكواد {s.Name} معرّض للخطر: {string.Join("، ", reasons.Select(ArabicReason))}.";
        var en = $"The {s.Name} squad is at risk: {string.Join(", ", reasons.Select(EnglishReason))}.";
        _sent++;
        if (s.MonitorId is { } monitorId)
            await notifications.SendAsync(monitorId, NotificationType.SquadAtRisk, $"/mentor/squads/{s.Id}", s.Name, ar, en, cancellationToken);
        await admins.NotifyAsync(NotificationType.SquadAtRisk, $"/admin/squads/{s.Id}", s.Name, ar, en, cancellationToken);
    }

    private static string ArabicReason(string reason) => reason switch
    {
        SquadRisk.BehindSchedule => "متأخر عن جدول السبرنت",
        SquadRisk.LateTasks => "مهام تجاوزت موعدها",
        SquadRisk.BlockedTasks => "مهام متوقفة منذ يومين أو أكثر",
        SquadRisk.InactiveMembers => "نصف الأعضاء أو أكثر بلا نشاط",
        _ => reason,
    };

    private static string EnglishReason(string reason) => reason switch
    {
        SquadRisk.BehindSchedule => "behind the sprint schedule",
        SquadRisk.LateTasks => "tasks past their deadline",
        SquadRisk.BlockedTasks => "tasks blocked for two days or more",
        SquadRisk.InactiveMembers => "half the members or more are inactive",
        _ => reason,
    };
}

// ---------- The Blocked button ----------

public sealed record BlockTaskRequest(string? Reason);

/// <summary>The assignee marks their task blocked (the monitor is told) or clears it.</summary>
public sealed class BlockTaskHandler(
    ICurrentStudent currentStudent, IInternsRepository interns, NotificationService notifications, IUnitOfWork unitOfWork, TimeProvider clock)
{
    public async Task<Result<TaskBlockDto>> BlockAsync(Guid taskId, BlockTaskRequest request, CancellationToken cancellationToken)
    {
        var reason = request.Reason?.Trim() ?? "";
        if (reason.Length is 0 or > SquadTask.BlockedReasonMaxLength)
            return TaskErrors.Invalid("reason", $"Say what blocks you in 1 to {SquadTask.BlockedReasonMaxLength} characters.");
        var found = await FindAsync(taskId, cancellationToken);
        if (!found.IsSuccess) return found.Error!;
        var (task, squad) = found.Value!;
        if (task.Status is SquadTaskStatus.Done or SquadTaskStatus.Review) return BlockErrors.NotOpen;

        var now = clock.GetUtcNow().UtcDateTime;
        task.Block(reason, currentStudent.Id, now);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        if (squad.Monitor is { } monitor)
        {
            var name = squad.Members.FirstOrDefault(m => m.StudentId == currentStudent.Id)?.FullName ?? "";
            await notifications.SendAsync(monitor.Id, NotificationType.TaskBlocked, $"/mentor/squads/{squad.Id}", $"{task.Title} — {name}",
                $"{name} متوقف في المهمة «{task.Title}»: {reason}", $"{name} is blocked on \"{task.Title}\": {reason}", cancellationToken);
        }
        return new TaskBlockDto(task.Id, task.BlockedReason, task.BlockedUtc);
    }

    public async Task<Result<TaskBlockDto>> UnblockAsync(Guid taskId, CancellationToken cancellationToken)
    {
        var found = await FindAsync(taskId, cancellationToken);
        if (!found.IsSuccess) return found.Error!;
        var task = found.Value!.Task;
        if (task.Unblock(clock.GetUtcNow().UtcDateTime)) await unitOfWork.SaveChangesAsync(cancellationToken);
        return new TaskBlockDto(task.Id, null, null);
    }

    private async Task<Result<(SquadTask Task, SquadInfo Squad)>> FindAsync(Guid taskId, CancellationToken cancellationToken)
    {
        var squad = await interns.GetSquadAsync(currentStudent.Id, cancellationToken);
        if (squad is null) return InternsErrors.NoSquad;
        var task = await interns.GetActiveTaskAsync(taskId, squad.Id, cancellationToken);
        if (task is null) return InternsErrors.TaskNotFound;
        if (task.AssigneeStudentId != currentStudent.Id) return InternsErrors.NotTaskOwner;
        return (task, squad);
    }
}

public sealed record TaskBlockDto(Guid TaskId, string? BlockedReason, DateTime? BlockedUtc);

public static class BlockErrors
{
    public static readonly Error NotOpen = new("TASK_NOT_OPEN", "Only a task in To Do or In progress can be blocked.", ErrorType.Conflict);
}

/// <summary>The squad's monitor (or the admin) clears a block; the student is told.</summary>
public sealed class UnblockTaskHandler(
    ICurrentMentor currentMentor, IInternsRepository interns, NotificationService notifications, IUnitOfWork unitOfWork, TimeProvider clock)
{
    public async Task<Result<bool>> HandleAsync(Guid taskId, bool asAdmin, CancellationToken cancellationToken)
    {
        var found = await MonitorTasks.FindAsync(interns, currentMentor, taskId, cancellationToken, asAdmin);
        if (!found.IsSuccess) return found.Error!;
        var task = found.Value!.Task;
        if (!task.Unblock(clock.GetUtcNow().UtcDateTime)) return true;
        await unitOfWork.SaveChangesAsync(cancellationToken);
        if (task.AssigneeStudentId is { } studentId)
            await notifications.SendAsync(studentId, NotificationType.TaskUnblocked, "/learner/interns/internship", task.Title,
                $"أُزيل التوقف عن المهمة «{task.Title}». يمكنك المتابعة.", $"The task \"{task.Title}\" is no longer blocked. You can carry on.",
                cancellationToken);
        return true;
    }
}
