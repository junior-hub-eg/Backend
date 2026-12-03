using JuniorHub.Application.Abstractions;
using JuniorHub.Application.Common;
using JuniorHub.Application.Interns;
using JuniorHub.Domain.Interns;

namespace JuniorHub.Application.Admin;

/// <summary>Null keeps a field. A new deadline replaces the old one, so it also unlocks a late task.</summary>
public sealed record UpdateAdminTaskRequest(string? Title, string? Description, Guid? AssigneeStudentId, int? StoryPoints, DateOnly? DueDate);

/// <summary>Null keeps a field.</summary>
public sealed record UpdateSprintRequest(string? Name, DateOnly? StartDate, DateOnly? EndDate);

public static class AdminControlErrors
{
    public static readonly Error SprintNotFound = new("SPRINT_NOT_FOUND", "We could not find this sprint.", ErrorType.NotFound);

    public static Error Invalid(string field, string message) =>
        Error.Validation(new Dictionary<string, string[]> { [field] = [message] });
}

/// <summary>Decision of 2 Dec 2026: the admin controls everything in a squad. Edits or reassigns any task of it.</summary>
public sealed class UpdateAdminTaskHandler(IAdminSquadsRepository squads, IUnitOfWork unitOfWork, TimeProvider clock)
{
    public async Task<Result<AdminSquadFullDto>> HandleAsync(Guid taskId, UpdateAdminTaskRequest request, CancellationToken cancellationToken)
    {
        var title = request.Title?.Trim();
        if (title is not null && title.Length is 0 or > AddMonitorTaskHandler.TitleMaxLength)
            return AdminControlErrors.Invalid("title", $"Write the task in 1 to {AddMonitorTaskHandler.TitleMaxLength} characters.");
        if (request.Description is { Length: > 1000 }) return AdminControlErrors.Invalid("description", "Up to 1000 characters.");
        if (request.StoryPoints is < 1 or > 13) return AdminControlErrors.Invalid("storyPoints", "Story points are 1 to 13.");
        var now = clock.GetUtcNow().UtcDateTime;
        if (request.DueDate is { } due && due < DateOnly.FromDateTime(now)) return TaskDeadlines.InThePast;

        var task = await squads.FindTaskAsync(taskId, cancellationToken);
        if (task is null) return InternsErrors.TaskNotFound;
        var sprint = await squads.FindSprintAsync(task.SprintId, cancellationToken);
        if (sprint is null || await squads.FindSquadAsync(sprint.SquadId, cancellationToken) is not { } squad) return InternsErrors.TaskNotFound;
        if (request.AssigneeStudentId is { } assignee && !squad.Members.Any(m => m.StudentId == assignee && m.LeftUtc == null))
            return SquadAdminErrors.NotAMember;

        if (title is not null) task.Title = title;
        if (request.Description is { } description) task.Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim();
        if (request.AssigneeStudentId is { } newAssignee) task.AssigneeStudentId = newAssignee;
        if (request.StoryPoints is { } points) task.StoryPoints = points;
        if (request.DueDate is { } newDue) task.DueUtc = SquadTask.EndOfDay(newDue);
        task.UpdatedUtc = now;
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return (await squads.GetSquadDetailAsync(squad.Id, cancellationToken))!;
    }
}

/// <summary>The admin deletes a task of any squad.</summary>
public sealed class DeleteAdminTaskHandler(IAdminSquadsRepository squads, IUnitOfWork unitOfWork)
{
    public async Task<Result<bool>> HandleAsync(Guid taskId, CancellationToken cancellationToken)
    {
        var task = await squads.FindTaskAsync(taskId, cancellationToken);
        if (task is null) return InternsErrors.TaskNotFound;
        squads.Remove(task);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return true;
    }
}

/// <summary>The admin renames a sprint or changes its dates (the start never after the end).</summary>
public sealed class UpdateSprintHandler(IAdminSquadsRepository squads, IUnitOfWork unitOfWork)
{
    public const int NameMaxLength = 60;

    public async Task<Result<AdminSquadFullDto>> HandleAsync(Guid sprintId, UpdateSprintRequest request, CancellationToken cancellationToken)
    {
        var name = request.Name?.Trim();
        if (name is not null && name.Length is 0 or > NameMaxLength)
            return AdminControlErrors.Invalid("name", $"Write the sprint's name in 1 to {NameMaxLength} characters.");
        var sprint = await squads.FindSprintAsync(sprintId, cancellationToken);
        if (sprint is null) return AdminControlErrors.SprintNotFound;

        var start = request.StartDate ?? sprint.StartDate;
        var end = request.EndDate ?? sprint.EndDate;
        if (end < start) return AdminControlErrors.Invalid("endDate", "The sprint cannot end before it starts.");

        if (name is not null) sprint.Name = name;
        sprint.StartDate = start;
        sprint.EndDate = end;
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return (await squads.GetSquadDetailAsync(sprint.SquadId, cancellationToken))!;
    }
}
