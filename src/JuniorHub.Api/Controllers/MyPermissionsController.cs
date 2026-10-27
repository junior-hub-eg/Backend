using JuniorHub.Api.Http;
using JuniorHub.Application.Admin;
using JuniorHub.Domain.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace JuniorHub.Api.Controllers;

/// <summary>What the signed-in mentor, teacher or student may use (Roles &amp; Permissions, 27 Oct 2026); the dashboard hides the rest.</summary>
[ApiController]
[Route("api/v1/me/permissions")]
[Authorize(Roles = "Student,Mentor,Teacher")]
[AllowWithoutTrack]
public sealed class MyPermissionsController : ControllerBase
{
    [HttpGet]
    [ProducesResponseType<MyDashboardPermissionsDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Get([FromServices] GetMyDashboardPermissionsHandler handler, CancellationToken ct)
    {
        var role = User.IsInRole(nameof(UserRole.Mentor)) ? UserRole.Mentor : User.IsInRole(nameof(UserRole.Teacher)) ? UserRole.Teacher : UserRole.Student;
        return (await handler.HandleAsync(role, ct)).ToActionResult(this);
    }
}
