using JuniorHub.Api.Http;
using JuniorHub.Application.Interns;
using Microsoft.AspNetCore.Mvc;

namespace JuniorHub.Api.Controllers;

/// <summary>Interns: the student's squad, its active sprint, the task board and the school leaderboard (US-31 to US-35).</summary>
[ApiController]
[Route("api/v1/interns")]
public sealed class InternsController : ControllerBase
{
    /// <summary>The squad, its project and members (first name, photo, role).</summary>
    [HttpGet("squad")]
    [ProducesResponseType<SquadResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Squad([FromServices] GetSquadHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(cancellationToken)).ToActionResult(this);

    /// <summary>The session page: every member with the links their role shares (Figma, GitHub, LiveSite, Api, Demo, TestReport) and Ready.</summary>
    [HttpGet("squad/links")]
    [ProducesResponseType<SquadLinksResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Links([FromServices] GetWorkLinksHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(cancellationToken)).ToActionResult(this);

    /// <summary>Save your own links, one per kind of your role. An empty url removes it.</summary>
    [HttpPut("squad/links")]
    [ProducesResponseType<SquadLinksResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> SaveLinks(
        [FromBody] SaveWorkLinksRequest request, [FromServices] SaveWorkLinksHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(request, cancellationToken)).ToActionResult(this);

    /// <summary>The active sprint: dates, days left, progress %, tasks and story points done of total.</summary>
    [HttpGet("sprint")]
    [ProducesResponseType<SprintResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Sprint([FromServices] GetSprintHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(cancellationToken)).ToActionResult(this);

    /// <summary>The active sprint's tasks by status (ToDo, InProgress, Review, Done), with the student's own marked.</summary>
    [HttpGet("tasks")]
    [ProducesResponseType<TaskBoardResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Tasks([FromServices] GetTasksHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(cancellationToken)).ToActionResult(this);

    /// <summary>Move an own task one step. 403 NOT_TASK_OWNER for someone else's task, 409 INVALID_TRANSITION for a jump.</summary>
    [HttpPatch("tasks/{id:guid}")]
    [ProducesResponseType<MoveTaskResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> MoveTask(
        Guid id, [FromBody] MoveTaskRequest request, [FromServices] MoveTaskHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(id, request, cancellationToken)).ToActionResult(this);

    /// <summary>The school's top 5 squads by sprint progress, plus the student's squad when it is not among them.</summary>
    [HttpGet("leaderboard")]
    [ProducesResponseType<LeaderboardResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Leaderboard([FromServices] GetLeaderboardHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(cancellationToken)).ToActionResult(this);
}
