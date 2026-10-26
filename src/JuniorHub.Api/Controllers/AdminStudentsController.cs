using JuniorHub.Api.Http;
using JuniorHub.Application.Admin;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace JuniorHub.Api.Controllers;

/// <summary>Student Management extras (26 Oct 2026). Same rules as <see cref="AdminController"/>: only the Admin account.</summary>
[ApiController]
[Route("api/v1/admin")]
[Authorize(Roles = "Admin")]
[AllowWithoutTrack]
public sealed class AdminStudentsController : ControllerBase
{
    /// <summary>Adds an independent student whose account is active right away.</summary>
    [HttpPost("students")]
    [ProducesResponseType<AdminStudentDetailDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> AddStudent(
        [FromBody] AddStudentRequest request, [FromServices] AddStudentHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(request, cancellationToken)).ToActionResult(this);
}
