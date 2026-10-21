using JuniorHub.Api.Http;
using JuniorHub.Application.Interns;
using Microsoft.AspNetCore.Mvc;

namespace JuniorHub.Api.Controllers;

/// <summary>Interns: the student's squad, its active sprint, the task board and the school leaderboard (US-31 to US-35).</summary>
[ApiController]
[Route("api/v1/interns")]
public sealed class InternsController : ControllerBase
{
    /// <summary>Whether the Internship is open: in a squad, or the level in focus is finished, with the progress to it.</summary>
    [HttpGet("access")]
    [ProducesResponseType<InternshipAccessDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Access([FromServices] GetInternshipAccessHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(cancellationToken)).ToActionResult(this);

    /// <summary>
    /// Join a squad of students of the same level from other tracks, or a new one with a random project for that level.
    /// 409 LEVEL_NOT_COMPLETE before the level is finished, ALREADY_IN_SQUAD in a squad.
    /// </summary>
    [HttpPost("squad/join")]
    [ProducesResponseType<SquadResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Join([FromServices] JoinSquadHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(cancellationToken)).ToActionResult(this);

    /// <summary>Your project: InProgress, InReview or Completed, who submitted, and the monitor's reviews.</summary>
    [HttpGet("project")]
    [ProducesResponseType<ProjectStatusDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Project([FromServices] GetProjectStatusHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(cancellationToken)).ToActionResult(this);

    /// <summary>"I submitted my work" (a link shared, every own task Done). The last member sends the project to the monitor.</summary>
    [HttpPost("project/submit")]
    [ProducesResponseType<ProjectStatusDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Submit([FromServices] SubmitWorkHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(cancellationToken)).ToActionResult(this);

    /// <summary>Take your submission back while the squad is still working.</summary>
    [HttpDelete("project/submit")]
    [ProducesResponseType<ProjectStatusDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Withdraw([FromServices] WithdrawSubmissionHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(cancellationToken)).ToActionResult(this);

    /// <summary>Write a task for yourself in the active sprint; it starts in To Do.</summary>
    [HttpPost("tasks")]
    [ProducesResponseType<TaskDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> CreateTask(
        [FromBody] CreateTaskRequest request, [FromServices] CreateTaskHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(request, cancellationToken)).ToActionResult(this);

    /// <summary>The squad, its project and members (first name, photo, role).</summary>
    [HttpGet("squad")]
    [ProducesResponseType<SquadResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Squad([FromServices] GetSquadHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(cancellationToken)).ToActionResult(this);

    /// <summary>The session page: every member with the links their role shares (Figma, GitHub, LiveSite, Api, Demo, TestReport, Standup, Grooming) and Ready.</summary>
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
