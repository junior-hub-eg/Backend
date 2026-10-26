using JuniorHub.Api.Http;
using JuniorHub.Application.Admin;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace JuniorHub.Api.Controllers;

/// <summary>
/// The project catalog on the admin Projects page (27 Oct 2026): projects apart from the squads, each with its name,
/// description, logo, level, team by role and duration. New squads get one of their level at random.
/// </summary>
[ApiController]
[Route("api/v1/admin/projects")]
[Authorize(Roles = "Admin")]
[AllowWithoutTrack]
public sealed class AdminProjectsController : ControllerBase
{
    /// <summary>Every project, by level, with how many squads got it.</summary>
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<AdminProjectDto>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Projects([FromServices] GetAdminProjectsHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(cancellationToken)).ToActionResult(this);

    [HttpGet("{id:guid}")]
    [ProducesResponseType<AdminProjectDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Project(Guid id, [FromServices] GetAdminProjectHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(id, cancellationToken)).ToActionResult(this);

    [HttpPost]
    [ProducesResponseType<AdminProjectDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Create(
        [FromBody] SaveProjectRequest request, [FromServices] CreateAdminProjectHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(request, cancellationToken)).ToActionResult(this);

    /// <summary>Edits a project; its squads in progress get the new title and description.</summary>
    [HttpPut("{id:guid}")]
    [ProducesResponseType<AdminProjectDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Update(
        Guid id, [FromBody] SaveProjectRequest request, [FromServices] UpdateAdminProjectHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(id, request, cancellationToken)).ToActionResult(this);

    /// <summary>Deletes a project no squad has got yet.</summary>
    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Delete(Guid id, [FromServices] DeleteAdminProjectHandler handler, CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(id, cancellationToken);
        return result.IsSuccess ? NoContent() : result.Error!.ToProblem(HttpContext);
    }
}
