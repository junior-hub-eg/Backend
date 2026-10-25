using JuniorHub.Api.Http;
using JuniorHub.Domain.Administration;
using JuniorHub.Infrastructure.Auth;
using JuniorHub.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace JuniorHub.Api.Controllers;

public sealed record CreateAnnouncementRequest(string Title, string Body, DateTime? PublishFromUtc = null, DateTime? PublishUntilUtc = null);
public sealed record UpdateAnnouncementRequest(string Title, string Body, bool IsPublished, DateTime? PublishFromUtc = null, DateTime? PublishUntilUtc = null);
public sealed record AnnouncementDto(Guid Id, string Title, string Body, DateTime CreatedUtc, DateTime? PublishFromUtc, DateTime? PublishUntilUtc, bool IsPublished);

/// <summary>Admin-managed announcements, visible to signed-in users while published.</summary>
[ApiController]
[Route("api/v1/announcements")]
[Authorize(Roles = "Student,Mentor,Teacher,Admin")]
[AllowWithoutTrack]
public sealed class AnnouncementsController(JuniorHubDbContext db) : ControllerBase
{
    private Guid UserId => Guid.TryParse(User.FindFirst(JwtClaims.Subject)?.Value, out var id)
        ? id : throw new InvalidOperationException("Authenticated user id is missing.");

    /// <summary>Published announcements for the current time. Admins can include drafts with includeDrafts=true.</summary>
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<AnnouncementDto>>> List([FromQuery] bool includeDrafts = false, CancellationToken ct = default)
    {
        var now = DateTime.UtcNow;
        var query = db.Announcements.AsNoTracking();
        if (!(includeDrafts && User.IsInRole("Admin")))
            query = query.Where(x => x.IsPublished && (x.PublishFromUtc == null || x.PublishFromUtc <= now) && (x.PublishUntilUtc == null || x.PublishUntilUtc > now));
        var items = await query.OrderByDescending(x => x.CreatedUtc)
            .Select(x => new AnnouncementDto(x.Id, x.Title, x.Body, x.CreatedUtc, x.PublishFromUtc, x.PublishUntilUtc, x.IsPublished))
            .ToListAsync(ct);
        return Ok(items);
    }

    [HttpPost]
    [Authorize(Roles = "Admin")]
    public async Task<ActionResult<AnnouncementDto>> Create([FromBody] CreateAnnouncementRequest request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.Title) || request.Title.Trim().Length > 200)
            return BadRequest(new { code = "INVALID_TITLE", message = "Title is required and must be at most 200 characters." });
        if (string.IsNullOrWhiteSpace(request.Body) || request.Body.Trim().Length > 10000)
            return BadRequest(new { code = "INVALID_BODY", message = "Body is required and must be at most 10000 characters." });
        if (request.PublishFromUtc.HasValue && request.PublishUntilUtc.HasValue && request.PublishUntilUtc <= request.PublishFromUtc)
            return BadRequest(new { code = "INVALID_PUBLISH_WINDOW", message = "PublishUntilUtc must be later than PublishFromUtc." });
        var item = new Announcement(UserId, request.Title, request.Body, DateTime.UtcNow, request.PublishFromUtc, request.PublishUntilUtc);
        db.Announcements.Add(item);
        await db.SaveChangesAsync(ct);
        return CreatedAtAction(nameof(List), new { id = item.Id }, ToDto(item));
    }

    [HttpPut("{id:guid}")]
    [Authorize(Roles = "Admin")]
    public async Task<ActionResult<AnnouncementDto>> Update(Guid id, [FromBody] UpdateAnnouncementRequest request, CancellationToken ct)
    {
        var item = await db.Announcements.SingleOrDefaultAsync(x => x.Id == id, ct);
        if (item is null) return NotFound();
        try { item.Update(request.Title, request.Body, request.IsPublished, request.PublishFromUtc, request.PublishUntilUtc); }
        catch (ArgumentException ex) { return BadRequest(new { code = "INVALID_ANNOUNCEMENT", message = ex.Message }); }
        await db.SaveChangesAsync(ct);
        return Ok(ToDto(item));
    }

    [HttpDelete("{id:guid}")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        var item = await db.Announcements.SingleOrDefaultAsync(x => x.Id == id, ct);
        if (item is null) return NotFound();
        item.Update(item.Title, item.Body, false, item.PublishFromUtc, item.PublishUntilUtc);
        await db.SaveChangesAsync(ct);
        return NoContent();
    }

    private static AnnouncementDto ToDto(Announcement x) => new(x.Id, x.Title, x.Body, x.CreatedUtc, x.PublishFromUtc, x.PublishUntilUtc, x.IsPublished);
}
