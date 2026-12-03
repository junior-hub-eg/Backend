using FluentValidation;
using JuniorHub.Application.Abstractions;
using JuniorHub.Application.Common;
using JuniorHub.Domain.Activity;
using JuniorHub.Domain.Enums;
using JuniorHub.Domain.Interns;

namespace JuniorHub.Application.Admin;

/// <summary>Squad and project management for the admin (review notes of 25 Oct 2026).</summary>
public interface IAdminSquadsRepository
{
    Task<AdminSquadFullDto?> GetSquadDetailAsync(Guid squadId, CancellationToken cancellationToken);
    /// <summary>Tracked, with its current members.</summary>
    Task<Squad?> FindSquadAsync(Guid squadId, CancellationToken cancellationToken);
    /// <summary>The student's current squad membership, tracked.</summary>
    Task<SquadMember?> FindCurrentMembershipAsync(Guid studentId, CancellationToken cancellationToken);
    Task<Sprint?> FindActiveSprintAsync(Guid squadId, CancellationToken cancellationToken);
    Task<int> CountSprintsAsync(Guid squadId, CancellationToken cancellationToken);
    Task<ProjectUseCase?> FindUseCaseAsync(Guid useCaseId, CancellationToken cancellationToken);
    Task<IReadOnlyList<ProjectUseCase>> GetUseCasesAsync(Guid squadId, CancellationToken cancellationToken);
    Task<Guid?> FindStudentSchoolAsync(Guid studentId, CancellationToken cancellationToken);
    /// <summary>Tracked.</summary>
    Task<SquadTask?> FindTaskAsync(Guid taskId, CancellationToken cancellationToken);
    /// <summary>Tracked.</summary>
    Task<Sprint?> FindSprintAsync(Guid sprintId, CancellationToken cancellationToken);
    Task<bool> StudentExistsAsync(Guid studentId, CancellationToken cancellationToken);
    /// <summary>The squad's current members, with their e-mails, for a task sheet.</summary>
    Task<IReadOnlyList<SheetMember>> GetSheetMembersAsync(Guid squadId, CancellationToken cancellationToken);
    void Add(object entity);
    void Remove(object entity);
}

public sealed record AdminSeatDto(SquadRole Role, int Needed, int Filled);

/// <param name="Progress">Done tasks assigned to the member, 0 to 100.</param>
public sealed record AdminSquadMemberDto(
    Guid StudentId,
    string FullName,
    string? PhotoUrl,
    SquadRole Role,
    DateTime JoinedUtc,
    DateTime? SubmittedUtc,
    int TasksDone,
    int TasksTotal,
    decimal Progress,
    int StoryPointsDone,
    int TotalXp,
    DateOnly? LastActiveDate);

/// <summary>A task of the active sprint (the latest sprint when none is active), for the admin's board.</summary>
/// <param name="DueDate">The deadline (2 Dec 2026); DaysLeft is negative once past.</param>
/// <param name="CanExtend">Late and not extended yet.</param>
public sealed record AdminSquadTaskDto(
    Guid Id, string Title, string? Description, SquadTaskStatus Status, int StoryPoints, Guid? AssigneeStudentId, string? AssigneeName,
    DateTime UpdatedUtc, DateTime? CompletedUtc,
    DateOnly? DueDate = null, int? DaysLeft = null, bool IsLate = false, bool CanExtend = false, bool Extended = false,
    string? EvidenceUrl = null, string? EvidenceImageUrl = null, string? ReturnComment = null, string? BlockedReason = null, DateTime? BlockedUtc = null);

public sealed record AdminSprintDto(Guid Id, string Name, DateOnly StartDate, DateOnly EndDate, SprintStatus Status, int TasksDone, int TasksTotal, decimal Progress);

public sealed record UseCaseDto(
    Guid Id,
    string Title,
    string Actor,
    string Description,
    string Preconditions,
    string MainFlow,
    string AcceptanceCriteria,
    SquadRole? Role,
    int SortOrder,
    DateTime UpdatedUtc)
{
    public static UseCaseDto From(ProjectUseCase u) =>
        new(u.Id, u.Title, u.Actor, u.Description, u.Preconditions, u.MainFlow, u.AcceptanceCriteria, u.Role, u.SortOrder, u.UpdatedUtc);
}

/// <param name="Progress">Done tasks of the active sprint, 0 to 100 (100 once completed).</param>
public sealed record AdminSquadFullDto(
    Guid Id,
    string Name,
    string ProjectTitle,
    string ProjectDescription,
    TrackLevel Level,
    AdminSquadStatus Status,
    AdminPersonDto? Monitor,
    decimal Progress,
    IReadOnlyList<AdminSeatDto> Seats,
    IReadOnlyList<AdminSquadMemberDto> Members,
    IReadOnlyList<AdminSprintDto> Sprints,
    IReadOnlyList<UseCaseDto> UseCases,
    DateTime? ProjectRevealedUtc,
    DateTime? CompletedUtc,
    IReadOnlyList<AdminSquadTaskDto>? Tasks = null,
    DateTime? AtRiskSinceUtc = null,
    IReadOnlyList<string>? RiskReasons = null);

/// <param name="Name">The squad's name; null keeps it.</param>
public sealed record UpdateSquadProjectRequest(string? Name, string? ProjectTitle, string? ProjectDescription);

public sealed record UseCaseRequest(
    string? Title, string? Actor, string? Description, string? Preconditions, string? MainFlow, string? AcceptanceCriteria, SquadRole? Role, int? SortOrder);

/// <param name="DueDate">The deadline (2 Dec 2026); by default the sprint's last day.</param>
public sealed record AddSquadTaskRequest(string? Title, string? Description, Guid? AssigneeStudentId, int? StoryPoints, DateOnly? DueDate = null);

/// <param name="SquadId">The squad to move to; null takes the student out of their squad.</param>
/// <param name="Role">The role in the new squad; null keeps the current one.</param>
public sealed record MoveStudentSquadRequest(Guid? SquadId, SquadRole? Role);

/// <param name="Squad">The squad the student is in now; null when they left their squad.</param>
public sealed record MoveStudentSquadResult(AdminSquadFullDto? Squad);

public static class SquadAdminErrors
{
    public static readonly Error UseCaseNotFound = new("USE_CASE_NOT_FOUND", "We could not find this use case.", ErrorType.NotFound);
    public static readonly Error NoActiveSprint = new("NO_ACTIVE_SPRINT", "This squad has no active sprint yet.", ErrorType.Conflict);
    public static readonly Error NotAMember = new("NOT_A_SQUAD_MEMBER", "Choose a student of this squad.", ErrorType.Validation);
    public static readonly Error SquadCompleted = new("SQUAD_COMPLETED", "This squad finished its project.", ErrorType.Conflict);
    public static readonly Error NotInASquad = new("NOT_IN_A_SQUAD", "This student is not in a squad.", ErrorType.Conflict);
    public static readonly Error AlreadyInSquad = new("ALREADY_IN_THIS_SQUAD", "The student is already in this squad.", ErrorType.Conflict);
}

public sealed class GetAdminSquadDetailHandler(IAdminSquadsRepository squads)
{
    public async Task<Result<AdminSquadFullDto>> HandleAsync(Guid squadId, CancellationToken cancellationToken) =>
        await squads.GetSquadDetailAsync(squadId, cancellationToken) is { } squad ? squad : AdminErrors.SquadNotFound;
}

/// <summary>The admin edits the squad's name and project.</summary>
public sealed class UpdateSquadProjectHandler(IValidator<UpdateSquadProjectRequest> validator, IAdminSquadsRepository squads, IUnitOfWork unitOfWork)
{
    public async Task<Result<AdminSquadFullDto>> HandleAsync(Guid squadId, UpdateSquadProjectRequest request, CancellationToken cancellationToken)
    {
        if (await validator.ValidateToErrorAsync(request, cancellationToken) is { } invalid) return invalid;
        var squad = await squads.FindSquadAsync(squadId, cancellationToken);
        if (squad is null) return AdminErrors.SquadNotFound;
        if ((request.ProjectTitle is not null || request.ProjectDescription is not null) && ProjectLock.IsLocked(squad))
            return ProjectLock.Locked;

        if (request.Name is { } name) squad.Name = name.Trim();
        if (request.ProjectTitle is { } title) squad.ProjectTitle = title.Trim();
        if (request.ProjectDescription is { } description) squad.ProjectDescription = description.Trim();
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return (await squads.GetSquadDetailAsync(squadId, cancellationToken))!;
    }
}

public sealed class UpdateSquadProjectRequestValidator : AbstractValidator<UpdateSquadProjectRequest>
{
    public UpdateSquadProjectRequestValidator()
    {
        RuleFor(x => x.Name).Must(v => v is null || v.Trim().Length is > 0 and <= 60).WithMessage("Use 1 to 60 characters.");
        RuleFor(x => x.ProjectTitle).Must(v => v is null || v.Trim().Length is > 0 and <= 120).WithMessage("Use 1 to 120 characters.");
        RuleFor(x => x.ProjectDescription).Must(v => v is null || v.Trim().Length is > 0 and <= 1000).WithMessage("Use 1 to 1000 characters.");
    }
}

public sealed class UseCaseRequestValidator : AbstractValidator<UseCaseRequest>
{
    public UseCaseRequestValidator()
    {
        RuleFor(x => x.Title).Must(v => !string.IsNullOrWhiteSpace(v) && v.Trim().Length <= 150).WithMessage("Write a title of up to 150 characters.");
        RuleFor(x => x.Actor).Must(v => !string.IsNullOrWhiteSpace(v) && v.Trim().Length <= 80).WithMessage("Write who uses it, up to 80 characters.");
        RuleFor(x => x.Description).MaximumLength(2000);
        RuleFor(x => x.Preconditions).MaximumLength(1000);
        RuleFor(x => x.MainFlow).MaximumLength(4000);
        RuleFor(x => x.AcceptanceCriteria).MaximumLength(2000);
    }
}

public sealed class AddUseCaseHandler(IValidator<UseCaseRequest> validator, IAdminSquadsRepository squads, IUnitOfWork unitOfWork, TimeProvider clock)
{
    public async Task<Result<UseCaseDto>> HandleAsync(Guid squadId, UseCaseRequest request, CancellationToken cancellationToken)
    {
        if (await validator.ValidateToErrorAsync(request, cancellationToken) is { } invalid) return invalid;
        if (await squads.FindSquadAsync(squadId, cancellationToken) is not { } squad) return AdminErrors.SquadNotFound;
        if (ProjectLock.IsLocked(squad)) return ProjectLock.Locked;

        var now = clock.GetUtcNow().UtcDateTime;
        var order = request.SortOrder ?? (await squads.GetUseCasesAsync(squadId, cancellationToken)).Select(u => u.SortOrder + 1).DefaultIfEmpty(1).Max();
        var useCase = new ProjectUseCase
        {
            SquadId = squadId,
            Title = request.Title!.Trim(),
            Actor = request.Actor!.Trim(),
            CreatedUtc = now,
        };
        UseCaseFields.Apply(useCase, request, order, now);
        squads.Add(useCase);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return UseCaseDto.From(useCase);
    }
}

public sealed class UpdateUseCaseHandler(IValidator<UseCaseRequest> validator, IAdminSquadsRepository squads, IUnitOfWork unitOfWork, TimeProvider clock)
{
    public async Task<Result<UseCaseDto>> HandleAsync(Guid useCaseId, UseCaseRequest request, CancellationToken cancellationToken)
    {
        if (await validator.ValidateToErrorAsync(request, cancellationToken) is { } invalid) return invalid;
        var useCase = await squads.FindUseCaseAsync(useCaseId, cancellationToken);
        if (useCase is null) return SquadAdminErrors.UseCaseNotFound;
        if (await ProjectLock.IsLockedAsync(squads, useCase.SquadId, cancellationToken)) return ProjectLock.Locked;

        useCase.Title = request.Title!.Trim();
        useCase.Actor = request.Actor!.Trim();
        UseCaseFields.Apply(useCase, request, request.SortOrder ?? useCase.SortOrder, clock.GetUtcNow().UtcDateTime);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return UseCaseDto.From(useCase);
    }
}

public sealed class DeleteUseCaseHandler(IAdminSquadsRepository squads, IUnitOfWork unitOfWork)
{
    public async Task<Result<bool>> HandleAsync(Guid useCaseId, CancellationToken cancellationToken)
    {
        var useCase = await squads.FindUseCaseAsync(useCaseId, cancellationToken);
        if (useCase is null) return SquadAdminErrors.UseCaseNotFound;
        if (await ProjectLock.IsLockedAsync(squads, useCase.SquadId, cancellationToken)) return ProjectLock.Locked;
        squads.Remove(useCase);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return true;
    }
}

internal static class UseCaseFields
{
    public static void Apply(ProjectUseCase useCase, UseCaseRequest request, int sortOrder, DateTime nowUtc)
    {
        useCase.Description = request.Description?.Trim() ?? "";
        useCase.Preconditions = request.Preconditions?.Trim() ?? "";
        useCase.MainFlow = request.MainFlow?.Trim() ?? "";
        useCase.AcceptanceCriteria = request.AcceptanceCriteria?.Trim() ?? "";
        useCase.Role = request.Role;
        useCase.SortOrder = sortOrder;
        useCase.UpdatedUtc = nowUtc;
    }
}

/// <summary>The admin adds a task to the squad's active sprint, optionally for one member.</summary>
public sealed class AddSquadTaskHandler(IValidator<AddSquadTaskRequest> validator, IAdminSquadsRepository squads, IUnitOfWork unitOfWork, TimeProvider clock)
{
    public async Task<Result<AdminSquadFullDto>> HandleAsync(Guid squadId, AddSquadTaskRequest request, CancellationToken cancellationToken)
    {
        if (await validator.ValidateToErrorAsync(request, cancellationToken) is { } invalid) return invalid;
        var squad = await squads.FindSquadAsync(squadId, cancellationToken);
        if (squad is null) return AdminErrors.SquadNotFound;
        var sprint = await squads.FindActiveSprintAsync(squadId, cancellationToken);
        if (sprint is null) return SquadAdminErrors.NoActiveSprint;
        if (request.AssigneeStudentId is { } assignee && !squad.Members.Any(m => m.StudentId == assignee && m.LeftUtc == null))
            return SquadAdminErrors.NotAMember;

        var now = clock.GetUtcNow().UtcDateTime;
        if (request.DueDate is { } due && due < DateOnly.FromDateTime(now)) return TaskDeadlines.InThePast;

        squads.Add(new SquadTask
        {
            SprintId = sprint.Id,
            DueUtc = SquadTask.EndOfDay(request.DueDate ?? sprint.EndDate),
            Title = request.Title!.Trim(),
            Description = string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim(),
            AssigneeStudentId = request.AssigneeStudentId,
            StoryPoints = request.StoryPoints ?? 1,
            SortOrder = sprint.Tasks.Count + 1,
            UpdatedUtc = clock.GetUtcNow().UtcDateTime,
        });
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return (await squads.GetSquadDetailAsync(squadId, cancellationToken))!;
    }
}

/// <summary>
/// The admin's "Complete Sprint" (1 Dec 2026): the active sprint closes today and the next one ("Sprint 02", …) starts
/// today for <see cref="Sprint.FirstSprintDays"/> days. Tasks not done yet move to the new sprint; done tasks stay with
/// the closed one, so its progress is kept.
/// </summary>
public sealed class CompleteSquadSprintHandler(IAdminSquadsRepository squads, IUnitOfWork unitOfWork, TimeProvider clock)
{
    public async Task<Result<AdminSquadFullDto>> HandleAsync(Guid squadId, CancellationToken cancellationToken)
    {
        var squad = await squads.FindSquadAsync(squadId, cancellationToken);
        if (squad is null) return AdminErrors.SquadNotFound;
        if (squad.ProjectStatus == ProjectStatus.Completed) return SquadAdminErrors.SquadCompleted;
        var sprint = await squads.FindActiveSprintAsync(squadId, cancellationToken);
        if (sprint is null) return SquadAdminErrors.NoActiveSprint;

        var now = clock.GetUtcNow().UtcDateTime;
        var today = SchoolCalendar.Today(clock);
        sprint.Status = SprintStatus.Closed;
        // Closed early: it ends today (never before it started).
        if (sprint.EndDate > today) sprint.EndDate = today < sprint.StartDate ? sprint.StartDate : today;

        var number = await squads.CountSprintsAsync(squadId, cancellationToken) + 1;
        var next = Sprint.First(squadId, today);
        next.Name = $"Sprint {number:00}";
        squads.Add(next);

        var order = 0;
        foreach (var task in sprint.Tasks.Where(t => t.Status != SquadTaskStatus.Done).OrderBy(t => t.SortOrder).ToList())
        {
            task.SprintId = next.Id;
            task.SortOrder = ++order;
            task.UpdatedUtc = now;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return (await squads.GetSquadDetailAsync(squadId, cancellationToken))!;
    }
}

public sealed class AddSquadTaskRequestValidator : AbstractValidator<AddSquadTaskRequest>
{
    public AddSquadTaskRequestValidator()
    {
        RuleFor(x => x.Title).Must(v => !string.IsNullOrWhiteSpace(v) && v.Trim().Length <= 200).WithMessage("Write a title of up to 200 characters.");
        RuleFor(x => x.Description).MaximumLength(2000);
        RuleFor(x => x.StoryPoints).InclusiveBetween(1, 13).When(x => x.StoryPoints is not null);
    }
}

/// <summary>
/// The admin moves a student to another squad, or out of their squad (review notes of 25 Oct 2026). The old membership
/// is closed; a squad whose last seat is now taken reveals its project.
/// </summary>
public sealed class MoveStudentSquadHandler(IAdminSquadsRepository squads, IUnitOfWork unitOfWork, TimeProvider clock)
{
    public async Task<Result<MoveStudentSquadResult>> HandleAsync(Guid studentId, MoveStudentSquadRequest request, CancellationToken cancellationToken)
    {
        if (!await squads.StudentExistsAsync(studentId, cancellationToken)) return AdminErrors.StudentNotFound;
        var current = await squads.FindCurrentMembershipAsync(studentId, cancellationToken);
        var now = clock.GetUtcNow().UtcDateTime;

        if (request.SquadId is not { } targetId)
        {
            if (current is null) return SquadAdminErrors.NotInASquad;
            current.LeftUtc = now;
            await unitOfWork.SaveChangesAsync(cancellationToken);
            return new MoveStudentSquadResult(null);
        }

        var target = await squads.FindSquadAsync(targetId, cancellationToken);
        if (target is null) return AdminErrors.SquadNotFound;
        if (target.ProjectStatus == ProjectStatus.Completed) return SquadAdminErrors.SquadCompleted;
        if (current?.SquadId == targetId) return SquadAdminErrors.AlreadyInSquad;

        var role = request.Role ?? current?.Role ?? SquadRole.Frontend;
        if (current is not null)
        {
            current.LeftUtc = now;
            await unitOfWork.SaveChangesAsync(cancellationToken); // free the "one current squad" index first
        }
        squads.Add(new SquadMember { SquadId = targetId, StudentId = studentId, Role = role, JoinedUtc = now });
        squads.Add(new ActivityEvent(studentId, await squads.FindStudentSchoolAsync(studentId, cancellationToken),
            ActivityType.SquadJoined, $"Moved to the {target.Name} squad", targetId, now));

        // The last seat: reveal the project and start the first sprint, as when a student joins.
        var seats = target.SeatCounts();
        var members = target.Members.Where(m => m.LeftUtc == null).Select(m => m.Role).Append(role).ToList();
        if (!target.IsProjectRevealed && seats.Count > 0 && seats.All(s => members.Count(r => r == s.Key) >= s.Value))
        {
            target.ProjectRevealedUtc = now;
            var today = SchoolCalendar.Today(clock);
            squads.Add(Sprint.First(targetId, today));
        }
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return new MoveStudentSquadResult(await squads.GetSquadDetailAsync(targetId, cancellationToken));
    }
}

/// <summary>The squad's use cases for its members, once the project is revealed (GET /interns/project/use-cases).</summary>
public sealed class GetMyUseCasesHandler(ICurrentStudent currentStudent, IAdminSquadsRepository squads)
{
    public async Task<Result<IReadOnlyList<UseCaseDto>>> HandleAsync(CancellationToken cancellationToken)
    {
        var membership = await squads.FindCurrentMembershipAsync(currentStudent.Id, cancellationToken);
        if (membership is null) return Interns.InternsErrors.NoSquad;
        var squad = await squads.FindSquadAsync(membership.SquadId, cancellationToken);
        if (squad is null || !squad.IsProjectRevealed) return new List<UseCaseDto>();
        return (await squads.GetUseCasesAsync(squad.Id, cancellationToken)).Select(UseCaseDto.From).ToList();
    }
}


/// <summary>
/// Decision of 1 Dec 2026: the admin edits a squad's project (title, description, use cases) only while it is in
/// progress; once submitted for review or completed it is locked. The squad name stays editable.
/// </summary>
internal static class ProjectLock
{
    public static readonly Error Locked = new(
        "PROJECT_LOCKED", "The project cannot be changed after it was submitted for review or completed.", ErrorType.Conflict);

    public static bool IsLocked(Squad squad) => squad.ProjectStatus != ProjectStatus.InProgress;

    public static async Task<bool> IsLockedAsync(IAdminSquadsRepository squads, Guid squadId, CancellationToken cancellationToken) =>
        await squads.FindSquadAsync(squadId, cancellationToken) is { } squad && IsLocked(squad);
}


/// <summary>Deadlines of tasks (decision of 2 Dec 2026).</summary>
public static class TaskDeadlines
{
    public static readonly Error InThePast = Error.Validation(
        new Dictionary<string, string[]> { ["dueDate"] = ["Choose today or a later day."] });
}
