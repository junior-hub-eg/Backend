using JuniorHub.Api.Http;
using JuniorHub.Application.Admin;
using JuniorHub.Application.Common;
using JuniorHub.Application.Interns;
using JuniorHub.Application.MentorArea;
using JuniorHub.Infrastructure.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace JuniorHub.Api.Controllers;

/// <summary>
/// The mentor's control of their own squads (decision of 3 Dec 2026), the same as the admin's: the project and use
/// cases, tasks, sprints, project links and members. Another mentor's squad answers 403 NOT_YOUR_SQUAD. Creating or
/// deleting a squad, choosing its mentor and moving a student to another squad stay with the admin.
/// </summary>
[ApiController]
[Route("api/v1/monitor")]
[Authorize(Roles = "Mentor")]
[AllowWithoutTrack]
public sealed class MonitorSquadControlController(MonitorSquadGuard guard) : ControllerBase
{
    private async Task<IActionResult> GuardedAsync(Task<Error?> check, Func<Task<IActionResult>> action) =>
        await check is { } refused ? refused.ToProblem(HttpContext) : await action();

    /// <summary>The squad as the admin sees it (sprints, tasks and use cases with their ids), for the mentor's edit forms.</summary>
    [HttpGet("squads/{id:guid}/full")]
    [ProducesResponseType<AdminSquadFullDto>(StatusCodes.Status200OK)]
    public Task<IActionResult> Full(Guid id, [FromServices] GetAdminSquadDetailHandler handler, CancellationToken cancellationToken) =>
        GuardedAsync(guard.CheckSquadAsync(id, cancellationToken),
            async () => (await handler.HandleAsync(id, cancellationToken)).ToActionResult(this));

    /// <summary>Edits the squad's name, project title and description (null keeps a field).</summary>
    [HttpPut("squads/{id:guid}/project")]
    [ProducesResponseType<AdminSquadFullDto>(StatusCodes.Status200OK)]
    public Task<IActionResult> UpdateProject(
        Guid id, [FromBody] UpdateSquadProjectRequest request, [FromServices] UpdateSquadProjectHandler handler, CancellationToken cancellationToken) =>
        GuardedAsync(guard.CheckSquadAsync(id, cancellationToken),
            async () => (await handler.HandleAsync(id, request, cancellationToken)).ToActionResult(this));

    [HttpPost("squads/{id:guid}/use-cases")]
    [ProducesResponseType<UseCaseDto>(StatusCodes.Status200OK)]
    public Task<IActionResult> AddUseCase(
        Guid id, [FromBody] UseCaseRequest request, [FromServices] AddUseCaseHandler handler, CancellationToken cancellationToken) =>
        GuardedAsync(guard.CheckSquadAsync(id, cancellationToken),
            async () => (await handler.HandleAsync(id, request, cancellationToken)).ToActionResult(this));

    /// <summary>Adds the active sprint's tasks from an Excel or CSV sheet, as the admin does (save=false only reads it).</summary>
    [HttpPost("squads/{id:guid}/tasks/import")]
    [RequestSizeLimit(TaskSheetUpload.MaxBytes)]
    [ProducesResponseType<TaskImportDto>(StatusCodes.Status200OK)]
    public Task<IActionResult> ImportTasks(Guid id, [FromQuery] bool save, [FromServices] ImportSquadTasksHandler handler, CancellationToken cancellationToken) =>
        GuardedAsync(guard.CheckSquadAsync(id, cancellationToken),
            () => TaskSheetUpload.ImportAsync(this, id, save, handler, cancellationToken));

    /// <summary>"Finish project", as the admin does: no new sprint, the project goes straight to review.</summary>
    [HttpPost("squads/{id:guid}/finish")]
    [ProducesResponseType<AdminSquadFullDto>(StatusCodes.Status200OK)]
    public Task<IActionResult> FinishProject(Guid id, [FromServices] FinishSquadProjectHandler handler, CancellationToken cancellationToken) =>
        GuardedAsync(guard.CheckSquadAsync(id, cancellationToken),
            async () => (await handler.HandleAsync(id, cancellationToken)).ToActionResult(this));

    [HttpPut("use-cases/{id:guid}")]
    [ProducesResponseType<UseCaseDto>(StatusCodes.Status200OK)]
    public Task<IActionResult> UpdateUseCase(
        Guid id, [FromBody] UseCaseRequest request, [FromServices] UpdateUseCaseHandler handler, CancellationToken cancellationToken) =>
        GuardedAsync(guard.CheckUseCaseAsync(id, cancellationToken),
            async () => (await handler.HandleAsync(id, request, cancellationToken)).ToActionResult(this));

    [HttpDelete("use-cases/{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public Task<IActionResult> DeleteUseCase(Guid id, [FromServices] DeleteUseCaseHandler handler, CancellationToken cancellationToken) =>
        GuardedAsync(guard.CheckUseCaseAsync(id, cancellationToken),
            async () => (await handler.HandleAsync(id, cancellationToken)).ToNoContent(this));

    /// <summary>Edits or reassigns a task of the squad.</summary>
    [HttpPut("tasks/{id:guid}")]
    [ProducesResponseType<AdminSquadFullDto>(StatusCodes.Status200OK)]
    public Task<IActionResult> UpdateTask(
        Guid id, [FromBody] UpdateAdminTaskRequest request, [FromServices] UpdateAdminTaskHandler handler, CancellationToken cancellationToken) =>
        GuardedAsync(guard.CheckTaskAsync(id, cancellationToken),
            async () => (await handler.HandleAsync(id, request, cancellationToken)).ToActionResult(this));

    [HttpDelete("tasks/{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public Task<IActionResult> DeleteTask(Guid id, [FromServices] DeleteAdminTaskHandler handler, CancellationToken cancellationToken) =>
        GuardedAsync(guard.CheckTaskAsync(id, cancellationToken),
            async () => (await handler.HandleAsync(id, cancellationToken)).ToNoContent(this));

    /// <summary>Closes the active sprint today and starts the next one; open tasks move to it.</summary>
    [HttpPost("squads/{id:guid}/sprints/complete")]
    [ProducesResponseType<AdminSquadFullDto>(StatusCodes.Status200OK)]
    public Task<IActionResult> CompleteSprint(Guid id, [FromServices] CompleteSquadSprintHandler handler, CancellationToken cancellationToken) =>
        GuardedAsync(guard.CheckSquadAsync(id, cancellationToken),
            async () => (await handler.HandleAsync(id, cancellationToken)).ToActionResult(this));

    /// <summary>Renames a sprint or changes its dates.</summary>
    [HttpPut("sprints/{id:guid}")]
    [ProducesResponseType<AdminSquadFullDto>(StatusCodes.Status200OK)]
    public Task<IActionResult> UpdateSprint(
        Guid id, [FromBody] UpdateSprintRequest request, [FromServices] UpdateSprintHandler handler, CancellationToken cancellationToken) =>
        GuardedAsync(guard.CheckSprintAsync(id, cancellationToken),
            async () => (await handler.HandleAsync(id, request, cancellationToken)).ToActionResult(this));

    /// <summary>The squad's project links for each member, with their GitHub and Figma accounts and access.</summary>
    [HttpGet("squads/{id:guid}/links")]
    [ProducesResponseType<AdminSquadLinksDto>(StatusCodes.Status200OK)]
    public Task<IActionResult> ProjectLinks(Guid id, [FromServices] GetProjectLinksHandler handler, CancellationToken cancellationToken) =>
        GuardedAsync(guard.CheckSquadAsync(id, cancellationToken),
            async () => (await handler.HandleAsync(id, cancellationToken)).ToActionResult(this));

    /// <summary>Replaces the squad's links (each for one member). GitHub links send the member a repository invite.</summary>
    [HttpPut("squads/{id:guid}/links")]
    [ProducesResponseType<AdminSquadLinksDto>(StatusCodes.Status200OK)]
    public Task<IActionResult> SaveProjectLinks(
        Guid id, [FromBody] SaveProjectLinksRequest request, [FromServices] SaveProjectLinksHandler handler, CancellationToken cancellationToken) =>
        GuardedAsync(guard.CheckSquadAsync(id, cancellationToken),
            async () => (await handler.HandleAsync(id, request, cancellationToken)).ToActionResult(this));

    /// <summary>Sends the squad's GitHub invites again.</summary>
    [HttpPost("squads/{id:guid}/links/sync")]
    [ProducesResponseType<AdminSquadLinksDto>(StatusCodes.Status200OK)]
    public Task<IActionResult> SyncProjectLinks(Guid id, [FromServices] SyncProjectAccessHandler handler, CancellationToken cancellationToken) =>
        GuardedAsync(guard.CheckSquadAsync(id, cancellationToken),
            async () => (await handler.HandleAsync(id, cancellationToken)).ToActionResult(this));

    /// <summary>Marks a link (the Figma file) as shared with its member, or not.</summary>
    [HttpPut("links/{id:guid}/access")]
    [ProducesResponseType<AdminSquadLinksDto>(StatusCodes.Status200OK)]
    public Task<IActionResult> MarkLinkAccess(
        Guid id, [FromBody] MarkLinkAccessRequest request, [FromServices] MarkLinkAccessHandler handler, CancellationToken cancellationToken) =>
        GuardedAsync(guard.CheckLinkAsync(id, cancellationToken),
            async () => (await handler.HandleAsync(id, request, cancellationToken)).ToActionResult(this));

    /// <summary>Takes a student out of the squad (the admin moves them to another squad).</summary>
    [HttpDelete("squads/{id:guid}/students/{studentId:guid}")]
    [ProducesResponseType<AdminSquadDetailDto>(StatusCodes.Status200OK)]
    public Task<IActionResult> RemoveStudent(
        Guid id, Guid studentId, [FromServices] RemoveAdminSquadStudentHandler handler, CancellationToken cancellationToken) =>
        GuardedAsync(guard.CheckSquadAsync(id, cancellationToken),
            async () => (await handler.HandleAsync(id, studentId, cancellationToken)).ToActionResult(this));
}
