using JuniorHub.Api.Http;
using JuniorHub.Application.Platform;
using JuniorHub.Domain.Enums;
using JuniorHub.Infrastructure.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace JuniorHub.Api.Controllers;

/// <summary>The admin's announcements for the signed-in person (review notes of 25 Oct 2026).</summary>
[ApiController]
[Route("api/v1/announcements")]
[Authorize(Roles = "Student,Mentor,Teacher,Admin")]
[AllowWithoutTrack]
public sealed class AnnouncementsController : ControllerBase
{
    /// <summary>For everyone and for the person's role; a student sees those of their tracks too. Pinned first, newest first.</summary>
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<AnnouncementDto>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Mine([FromServices] GetMyAnnouncementsHandler handler, CancellationToken cancellationToken)
    {
        if (!Guid.TryParse(User.FindFirst(JwtClaims.Subject)?.Value, out var userId)) return Unauthorized();
        var role = Enum.TryParse<UserRole>(User.FindFirst(JwtClaims.Role)?.Value, out var r) ? r : UserRole.Student;
        return (await handler.HandleAsync(userId, role, cancellationToken)).ToActionResult(this);
    }
}
