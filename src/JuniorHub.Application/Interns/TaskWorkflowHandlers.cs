using JuniorHub.Application.Abstractions;
using JuniorHub.Application.Chat;
using JuniorHub.Application.Common;
using JuniorHub.Application.Students;
using JuniorHub.Domain.Activity;
using JuniorHub.Domain.Enums;
using JuniorHub.Domain.Interns;

namespace JuniorHub.Application.Interns;

/// <summary>
/// The task flow of 1–2 Dec 2026: the admin and the monitor write tasks with a deadline; the student sends a task to Review
/// with a link and a screenshot; only the monitor marks it Done (with the TaskDone XP) or returns it with a comment. A task
/// past its deadline is Late: the student cannot move it, and the monitor may extend it once.
/// </summary>
public static class TaskViews
{
    public static readonly TimeSpan EvidenceLinkLifetime = TimeSpan.FromHours(12);

    public static string EvidenceImageUrl(Guid taskId, IChatLinkSigner signer, DateTime nowUtc)
    {
        var expiresUtc = nowUtc + EvidenceLinkLifetime;
        var expires = new DateTimeOffset(expiresUtc, TimeSpan.Zero).ToUnixTimeSeconds();
        return $"/api/v1/interns/tasks/{taskId}/evidence-image?exp={expires}&sig={Uri.EscapeDataString(signer.Sign(taskId, expiresUtc))}";
    }

    public static TaskDto From(SprintTaskInfo t, TaskAssigneeDto? assignee, bool isMine, DateTime nowUtc, IChatLinkSigner signer)
    {
        DateOnly? due = t.DueUtc is { } d ? DateOnly.FromDateTime(d) : null;
        int? daysLeft = due is { } day ? day.DayNumber - DateOnly.FromDateTime(nowUtc).DayNumber : null;
        var late = t.IsLate(nowUtc);
        return new TaskDto(t.Id, t.Title, t.Status.ToString(), t.StoryPoints, assignee, isMine,
            t.Description, due, daysLeft, late, late && !t.ExtensionUsed, t.ExtensionUsed, t.EvidenceUrl,
            t.EvidenceImagePath is null ? null : EvidenceImageUrl(t.Id, signer, nowUtc), t.ReturnComment, t.BlockedReason, t.BlockedUtc);
    }
}

public static class TaskErrors
{
    public static readonly Error NeedsEvidence = new(
        "TASK_NEEDS_EVIDENCE", "Send the task to Review with a link and a screenshot of your work.", ErrorType.Conflict);
    public static readonly Error DoneByMentor = new(
        "TASK_DONE_BY_MENTOR", "Your monitor marks a task Done after checking your work.", ErrorType.Conflict);
    public static readonly Error AlreadyDone = new("TASK_ALREADY_DONE", "This task is already approved.", ErrorType.Conflict);
    public static readonly Error Late = new("TASK_LATE", "This task is past its deadline. Ask your monitor for an extension.", ErrorType.Conflict);
    public static readonly Error NotAMember = new("STUDENT_NOT_IN_SQUAD", "This student is not a member of the squad.", ErrorType.Conflict);
    public static readonly Error EvidenceNotFound = new("EVIDENCE_NOT_FOUND", "This screenshot is not available.", ErrorType.NotFound);

    public static Error Invalid(string field, string message) =>
        Error.Validation(new Dictionary<string, string[]> { [field] = [message] });
}

/// <summary>A screenshot the student uploads with the task.</summary>
public sealed record EvidenceUpload(string FileName, long Length, Func<Stream> Open);

/// <summary>The student sends their task to Review with a link and a screenshot.</summary>
public sealed class SubmitTaskEvidenceHandler(
    ICurrentStudent currentStudent, IInternsRepository interns, IChatFileStore files, IUnitOfWork unitOfWork, ILiveUpdates live, TimeProvider clock)
{
    public async Task<Result<MoveTaskResponse>> HandleAsync(Guid taskId, string? url, EvidenceUpload? screenshot, CancellationToken cancellationToken)
    {
        var link = url?.Trim() ?? "";
        if (link.Length is 0 or > SquadTask.EvidenceUrlMaxLength
            || !Uri.TryCreate(link, UriKind.Absolute, out var uri) || uri.Scheme is not ("http" or "https"))
            return TaskErrors.Invalid("url", "Add the link to your work (https://…).");
        if (screenshot is null || screenshot.Length is 0 or > ChatFileRules.MaxImageBytes)
            return TaskErrors.Invalid("screenshot", "Add a screenshot of your work (a picture up to 5 MB).");

        var squad = await interns.GetSquadAsync(currentStudent.Id, cancellationToken);
        if (squad is null) return InternsErrors.NoSquad;
        if (!squad.IsProjectRevealed) return InternsErrors.ProjectNotReady;
        var task = await interns.GetActiveTaskAsync(taskId, squad.Id, cancellationToken);
        if (task is null) return InternsErrors.TaskNotFound;
        if (task.AssigneeStudentId != currentStudent.Id) return InternsErrors.NotTaskOwner;
        var now = clock.GetUtcNow().UtcDateTime;
        if (task.Status == SquadTaskStatus.Done) return TaskErrors.AlreadyDone;
        if (task.IsLate(now)) return TaskErrors.Late;

        await using var content = screenshot.Open();
        var head = new byte[16];
        var read = await content.ReadAtLeastAsync(head, head.Length, throwOnEndOfStream: false, cancellationToken);
        if (ChatFileRules.Classify(screenshot.FileName, head.AsSpan(0, read)) is not { IsImage: true })
            return TaskErrors.Invalid("screenshot", "The screenshot must be a picture (PNG, JPG, WEBP or GIF).");
        using var whole = new MemoryStream();
        await whole.WriteAsync(head.AsMemory(0, read), cancellationToken);
        await content.CopyToAsync(whole, cancellationToken);
        whole.Position = 0;
        var path = await files.SaveAsync(whole, Path.GetExtension(screenshot.FileName).ToLowerInvariant(), cancellationToken);

        task.SubmitEvidence(link, path, currentStudent.Id, now);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return await TaskMoves.AnnounceAsync(interns, live, squad.Id, task, 0, cancellationToken);
    }
}

/// <summary>Opens a task's screenshot from its signed link (an image's src carries no token).</summary>
public sealed class OpenTaskEvidenceHandler(IInternsRepository interns, IChatFileStore files, IChatLinkSigner signer, TimeProvider clock)
{
    public async Task<Result<(Stream Content, string ContentType)>> HandleAsync(Guid taskId, long expires, string? signature, CancellationToken cancellationToken)
    {
        if (!signer.IsValid(taskId, expires, signature, clock.GetUtcNow().UtcDateTime)) return TaskErrors.EvidenceNotFound;
        var task = await interns.FindTaskAsync(taskId, cancellationToken);
        if (task?.EvidenceImagePath is not { } path || files.Open(path) is not { } stream) return TaskErrors.EvidenceNotFound;
        var type = ChatFileRules.Classify(path, []) is { } t ? t.ContentType : "image/png";
        return (stream, type);
    }
}

internal static class TaskMoves
{
    public static async Task<Result<MoveTaskResponse>> AnnounceAsync(
        IInternsRepository interns, ILiveUpdates live, Guid squadId, SquadTask task, int xpAwarded, CancellationToken cancellationToken)
    {
        var (done, total) = await interns.CountTasksAsync(task.SprintId, cancellationToken);
        var progress = new SprintProgressDto(Sprint.CalculateProgressPercent(done, total), done, total);
        await live.TaskUpdatedAsync(squadId, new TaskUpdatedEvent(task.Id, task.Status.ToString(), task.AssigneeStudentId, progress), cancellationToken);
        return new MoveTaskResponse(task.Id, task.Status.ToString(), xpAwarded, progress);
    }
}

public sealed record MonitorTaskRequest(string? Title, string? Description, Guid? AssigneeStudentId, int? StoryPoints, DateOnly? DueDate);
public sealed record ReturnTaskRequest(string? Comment);
public sealed record ExtendTaskRequest(DateOnly? DueDate);

/// <summary>The monitor finds a task of a squad they monitor.</summary>
internal static class MonitorTasks
{
    public static async Task<Result<(SquadTask Task, SquadInfo Squad)>> FindAsync(
        IInternsRepository interns, ICurrentMentor mentor, Guid taskId, CancellationToken cancellationToken, bool asAdmin = false)
    {
        var task = await interns.FindTaskAsync(taskId, cancellationToken);
        if (task is null) return InternsErrors.TaskNotFound;
        var squadId = await interns.GetTaskSquadIdAsync(task.Id, cancellationToken);
        if (squadId is null || await interns.GetSquadByIdAsync(squadId.Value, cancellationToken) is not { } squad
            || (!asAdmin && squad.Monitor?.Id != mentor.Id)) return InternsErrors.TaskNotFound;
        return (task, squad);
    }
}

/// <summary>The monitor writes a task for a member of their squad, with a deadline (by default the sprint's last day).</summary>
public sealed class AddMonitorTaskHandler(
    ICurrentMentor currentMentor, IInternsRepository interns, IUnitOfWork unitOfWork, ILiveUpdates live, TimeProvider clock)
{
    public const int TitleMaxLength = 150;

    public async Task<Result<TaskDto>> HandleAsync(Guid squadId, MonitorTaskRequest request, CancellationToken cancellationToken)
    {
        var title = request.Title?.Trim() ?? "";
        if (title.Length is 0 or > TitleMaxLength) return TaskErrors.Invalid("title", $"Write the task in 1 to {TitleMaxLength} characters.");
        var description = request.Description?.Trim();
        if (description is { Length: > 1000 }) return TaskErrors.Invalid("description", "Up to 1000 characters.");
        var points = request.StoryPoints ?? 1;
        if (points is < 1 or > 13) return TaskErrors.Invalid("storyPoints", "Story points are 1 to 13.");
        var now = clock.GetUtcNow().UtcDateTime;
        if (request.DueDate is { } due && due < DateOnly.FromDateTime(now)) return TaskErrors.Invalid("dueDate", "Choose today or a later day.");

        var squad = await interns.GetSquadByIdAsync(squadId, cancellationToken);
        if (squad is null || squad.Monitor?.Id != currentMentor.Id) return InternsErrors.NotYourSquad;
        if (!squad.IsProjectRevealed) return InternsErrors.ProjectNotReady;
        var sprint = await interns.GetActiveSprintAsync(squad.Id, cancellationToken);
        if (sprint is null) return InternsErrors.NoActiveSprint;
        if (request.AssigneeStudentId is not { } assignee || squad.Members.FirstOrDefault(m => m.StudentId == assignee) is not { } member)
            return TaskErrors.NotAMember;

        var task = new SquadTask
        {
            SprintId = sprint.Id,
            AssigneeStudentId = assignee,
            Title = title,
            Description = string.IsNullOrEmpty(description) ? null : description,
            StoryPoints = points,
            DueUtc = SquadTask.EndOfDay(request.DueDate ?? sprint.EndDate),
            SortOrder = sprint.Tasks.Count + 1,
            UpdatedUtc = now,
        };
        interns.Add(task);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        await TaskMoves.AnnounceAsync(interns, live, squad.Id, task, 0, cancellationToken);

        var info = new SprintTaskInfo(task.Id, task.Title, task.Status, task.StoryPoints, assignee, task.DueUtc, Description: task.Description);
        DateOnly? dueDay = DateOnly.FromDateTime(task.DueUtc!.Value);
        return new TaskDto(task.Id, task.Title, task.Status.ToString(), task.StoryPoints,
            new TaskAssigneeDto(member.StudentId, Names.FirstName(member.FullName), member.PhotoUrl, member.Role.ToString()), false,
            task.Description, dueDay, dueDay.Value.DayNumber - DateOnly.FromDateTime(now).DayNumber, info.IsLate(now));
    }
}

/// <summary>The monitor approves a task in Review: Done, with the TaskDone XP for the student (once).</summary>
public sealed class ApproveTaskHandler(
    ICurrentMentor currentMentor, IInternsRepository interns, IStudentRepository students, IUnitOfWork unitOfWork,
    IXpRules xpRules, ILiveUpdates live, TimeProvider clock)
{
    /// <param name="asAdmin">The admin acts on any squad (decision of 2 Dec 2026).</param>
    public async Task<Result<MoveTaskResponse>> HandleAsync(Guid taskId, CancellationToken cancellationToken, bool asAdmin = false)
    {
        var found = await MonitorTasks.FindAsync(interns, currentMentor, taskId, cancellationToken, asAdmin);
        if (!found.IsSuccess) return found.Error!;
        var (task, squad) = found.Value!;
        var now = clock.GetUtcNow().UtcDateTime;
        task.Approve(now);

        var xpAwarded = 0;
        if (task.AssigneeStudentId is { } studentId && !await interns.HasXpAsync(studentId, XpReason.TaskDone, task.Id, cancellationToken)
            && await students.GetWithUserAndSchoolAsync(studentId, cancellationToken) is { } student)
        {
            xpAwarded = await xpRules.PointsAsync(student.Id, XpReason.TaskDone, cancellationToken);
            if (xpAwarded > 0) interns.AddXp(student.AwardXp(XpReason.TaskDone, task.Id, xpAwarded, now));
            interns.AddActivity(new ActivityEvent(student.Id, student.SchoolId, ActivityType.TaskDone, $"Finished the task {task.Title}", task.Id, now));
        }
        await unitOfWork.SaveChangesAsync(cancellationToken);
        var result = await TaskMoves.AnnounceAsync(interns, live, squad.Id, task, xpAwarded, cancellationToken);
        if (result.Value is { } moved)
            await live.LeaderboardUpdatedAsync(squad.SchoolId, new LeaderboardUpdatedEvent(squad.Id, moved.Sprint.ProgressPercent), cancellationToken);
        return result;
    }
}

/// <summary>The monitor returns a task in Review to In progress with what to change.</summary>
public sealed class ReturnTaskHandler(ICurrentMentor currentMentor, IInternsRepository interns, IUnitOfWork unitOfWork, ILiveUpdates live, TimeProvider clock)
{
    public async Task<Result<MoveTaskResponse>> HandleAsync(Guid taskId, ReturnTaskRequest request, CancellationToken cancellationToken, bool asAdmin = false)
    {
        var comment = request.Comment?.Trim() ?? "";
        if (comment.Length is 0 or > SquadTask.ReturnCommentMaxLength)
            return TaskErrors.Invalid("comment", $"Write what to change in 1 to {SquadTask.ReturnCommentMaxLength} characters.");
        var found = await MonitorTasks.FindAsync(interns, currentMentor, taskId, cancellationToken, asAdmin);
        if (!found.IsSuccess) return found.Error!;
        var (task, squad) = found.Value!;
        task.Return(comment, clock.GetUtcNow().UtcDateTime);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return await TaskMoves.AnnounceAsync(interns, live, squad.Id, task, 0, cancellationToken);
    }
}

/// <summary>The monitor gives a late task a new deadline, once (decision of 2 Dec 2026).</summary>
public sealed class ExtendTaskHandler(ICurrentMentor currentMentor, IInternsRepository interns, IUnitOfWork unitOfWork, ILiveUpdates live, TimeProvider clock)
{
    public async Task<Result<MoveTaskResponse>> HandleAsync(Guid taskId, ExtendTaskRequest request, CancellationToken cancellationToken, bool asAdmin = false)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        if (request.DueDate is not { } due || due < DateOnly.FromDateTime(now)) return TaskErrors.Invalid("dueDate", "Choose today or a later day.");
        var found = await MonitorTasks.FindAsync(interns, currentMentor, taskId, cancellationToken, asAdmin);
        if (!found.IsSuccess) return found.Error!;
        var (task, squad) = found.Value!;
        task.Extend(SquadTask.EndOfDay(due), now);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return await TaskMoves.AnnounceAsync(interns, live, squad.Id, task, 0, cancellationToken);
    }
}
