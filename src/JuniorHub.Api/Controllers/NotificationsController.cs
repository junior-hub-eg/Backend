using JuniorHub.Api.Http;
using JuniorHub.Application.Platform;
using JuniorHub.Infrastructure.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace JuniorHub.Api.Controllers;

[ApiController]
[Route("api/v1/notifications")]
[Authorize(Roles = "Student,Mentor,Teacher,Admin")]
[AllowWithoutTrack]
public sealed class NotificationsController : ControllerBase
{
    private Guid GetUserId() =>
        Guid.TryParse(User.FindFirst(JwtClaims.Subject)?.Value, out var id)
            ? id
            : throw new InvalidOperationException("User is not authenticated.");

    [HttpGet]
    [ProducesResponseType<IReadOnlyList<NotificationDto>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetNotifications(
        [FromQuery] bool unread = false,
        [FromQuery] int limit = 20,
        [FromServices] GetNotificationsHandler handler = null!,
        CancellationToken cancellationToken = default)
    {
        var result = await handler.HandleAsync(GetUserId(), unread, limit, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("unread-count")]
    [ProducesResponseType<int>(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetUnreadCount(
        [FromServices] GetNotificationCountHandler handler = null!,
        CancellationToken cancellationToken = default)
    {
        var count = await handler.HandleAsync(GetUserId(), cancellationToken);
        return Ok(new { count });
    }

    [HttpPost("{id:guid}/read")]
    [ProducesResponseType<NotificationDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> MarkRead(
        Guid id,
        [FromServices] MarkNotificationReadHandler handler = null!,
        CancellationToken cancellationToken = default)
    {
        var result = await handler.HandleAsync(id, GetUserId(), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost("all-read")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> MarkAllRead(
        [FromServices] MarkAllNotificationsReadHandler handler = null!,
        CancellationToken cancellationToken = default)
    {
        await handler.HandleAsync(GetUserId(), cancellationToken);
        return NoContent();
    }
}
