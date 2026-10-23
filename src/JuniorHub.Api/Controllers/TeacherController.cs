using JuniorHub.Api.Http;
using JuniorHub.Application.Teachers;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace JuniorHub.Api.Controllers;

/// <summary>School teachers (23 Oct 2026). The teacher dashboard endpoints are added with the dashboard.</summary>
[ApiController]
[Route("api/v1/teacher")]
[Authorize(Roles = TeacherRole)]
[AllowWithoutTrack]
public sealed class TeacherController : ControllerBase
{
    private const string TeacherRole = "Teacher";

    /// <summary>The signed-in teacher: school, subjects and grades.</summary>
    [HttpGet("me")]
    [ProducesResponseType<TeacherProfileDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Me([FromServices] GetTeacherHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(cancellationToken)).ToActionResult(this);
}
