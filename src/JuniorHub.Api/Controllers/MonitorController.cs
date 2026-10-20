using JuniorHub.Api.Http;
using JuniorHub.Application.Interns;
using JuniorHub.Application.Mentorship;
using JuniorHub.Application.Abstractions;
using JuniorHub.Infrastructure.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace JuniorHub.Api.Controllers;

/// <summary>Mentor accounts monitor their squads: see each project and review it when every member submitted (21 Oct 2026).</summary>
[ApiController]
[Route("api/v1/monitor")]
[Authorize(Roles = MentorRole)]
[AllowWithoutTrack]
public sealed class MonitorController : ControllerBase
{
    private const string MentorRole = "Mentor";

    /// <summary>The signed-in mentor.</summary>
    [HttpGet("me")]
    [ProducesResponseType<MentorProfileDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Me([FromServices] ICurrentMentor mentor, [FromServices] GetMentorHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(mentor.Id, cancellationToken)).ToActionResult(this);

    /// <summary>The squads you monitor: waiting for your review first.</summary>
    [HttpGet("squads")]
    [ProducesResponseType<IReadOnlyList<ProjectStatusDto>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Squads([FromServices] GetMonitoredSquadsHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(cancellationToken)).ToActionResult(this);

    /// <summary>One of your squads: the project, each member's links, tasks and submission, and your reviews.</summary>
    [HttpGet("squads/{id:guid}")]
    [ProducesResponseType<MonitoredSquadDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Squad(Guid id, [FromServices] GetMonitoredSquadHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(id, cancellationToken)).ToActionResult(this);

    /// <summary>Approve the submitted project (it is completed and the students move up a level) or request changes.</summary>
    [HttpPost("squads/{id:guid}/review")]
    [ProducesResponseType<ProjectStatusDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Review(
        Guid id, [FromBody] ReviewProjectRequest request, [FromServices] ReviewProjectHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(id, request, cancellationToken)).ToActionResult(this);
}
