using JuniorHub.Api.Http;
using JuniorHub.Application.Interns;
using Microsoft.AspNetCore.Mvc;

namespace JuniorHub.Api.Controllers;

/// <summary>My Projects: the student's current and past squad projects.</summary>
[ApiController]
[Route("api/v1/student/projects")]
public sealed class ProjectsController : ControllerBase
{
    /// <summary>Every project, the current one first: squad, role, dates, progress, tasks done, own links and the monitor.</summary>
    [HttpGet]
    [ProducesResponseType<MyProjectsDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> List([FromServices] GetMyProjectsHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(cancellationToken)).ToActionResult(this);

    /// <summary>One of the student's projects (its squad id): the sprint and the student's tasks. 404 PROJECT_NOT_FOUND otherwise.</summary>
    [HttpGet("{id:guid}")]
    [ProducesResponseType<ProjectDetailDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Get(Guid id, [FromServices] GetMyProjectHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(id, cancellationToken)).ToActionResult(this);
}
