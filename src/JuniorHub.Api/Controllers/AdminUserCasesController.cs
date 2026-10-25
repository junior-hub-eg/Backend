using JuniorHub.Api.Http;
using JuniorHub.Domain.Administration;
using JuniorHub.Infrastructure.Auth;
using JuniorHub.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace JuniorHub.Api.Controllers;

public sealed record SaveProjectUserCaseRequest(Guid? SquadId, string Title, string Description, string Actor, string? Preconditions, string Steps, string ExpectedResult, string Status = "Draft");
public sealed record ProjectUserCaseDto(Guid Id, Guid? SquadId, string Title, string Description, string Actor, string? Preconditions, string Steps, string ExpectedResult, string Status, Guid CreatedBy, DateTime CreatedUtc, DateTime UpdatedUtc);

/// <summary>Admin project-management CRUD for structured user cases.</summary>
[ApiController]
[Route("api/v1/admin/user-cases")]
[Authorize(Roles = "Admin")]
[AllowWithoutTrack]
public sealed class AdminUserCasesController(JuniorHubDbContext db) : ControllerBase
{
    private Guid UserId => Guid.TryParse(User.FindFirst(JwtClaims.Subject)?.Value, out var id)
        ? id : throw new InvalidOperationException("Authenticated admin id is missing.");

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<ProjectUserCaseDto>>> List([FromQuery] Guid? squadId, [FromQuery] string? status, CancellationToken ct)
    {
        var query = db.ProjectUserCases.AsNoTracking();
        if (squadId.HasValue) query = query.Where(x => x.SquadId == squadId.Value);
        if (!string.IsNullOrWhiteSpace(status) && !string.Equals(status, "all", StringComparison.OrdinalIgnoreCase)) query = query.Where(x => x.Status == status);
        return Ok(await query.OrderByDescending(x => x.UpdatedUtc).Select(ToDtoExpression()).ToListAsync(ct));
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<ProjectUserCaseDto>> Get(Guid id, CancellationToken ct)
    {
        var item = await db.ProjectUserCases.AsNoTracking().SingleOrDefaultAsync(x => x.Id == id, ct);
        if (item is null) return NotFound();
        return Ok(ToDto(item));
    }

    [HttpPost]
    public async Task<ActionResult<ProjectUserCaseDto>> Create([FromBody] SaveProjectUserCaseRequest request, CancellationToken ct)
    {
        if (request.SquadId.HasValue && !await db.Squads.AnyAsync(x => x.Id == request.SquadId.Value, ct)) return BadRequest(new { code = "SQUAD_NOT_FOUND" });
        ProjectUserCase item;
        try { item = new ProjectUserCase(UserId, request.SquadId, request.Title, request.Description, request.Actor, request.Preconditions, request.Steps, request.ExpectedResult, DateTime.UtcNow); item.Update(request.Title, request.Description, request.Actor, request.Preconditions, request.Steps, request.ExpectedResult, request.Status); }
        catch (ArgumentException ex) { return BadRequest(new { code = "INVALID_USER_CASE", message = ex.Message }); }
        db.ProjectUserCases.Add(item);
        await db.SaveChangesAsync(ct);
        return Ok(ToDto(item));
    }

    [HttpPut("{id:guid}")]
    public async Task<ActionResult<ProjectUserCaseDto>> Update(Guid id, [FromBody] SaveProjectUserCaseRequest request, CancellationToken ct)
    {
        var item = await db.ProjectUserCases.SingleOrDefaultAsync(x => x.Id == id, ct);
        if (item is null) return NotFound();
        if (request.SquadId.HasValue && !await db.Squads.AnyAsync(x => x.Id == request.SquadId.Value, ct)) return BadRequest(new { code = "SQUAD_NOT_FOUND" });
        try { item.Update(request.Title, request.Description, request.Actor, request.Preconditions, request.Steps, request.ExpectedResult, request.Status); item.SetSquad(request.SquadId); }
        catch (ArgumentException ex) { return BadRequest(new { code = "INVALID_USER_CASE", message = ex.Message }); }
        await db.SaveChangesAsync(ct);
        return Ok(ToDto(item));
    }

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        var item = await db.ProjectUserCases.SingleOrDefaultAsync(x => x.Id == id, ct);
        if (item is null) return NotFound();
        item.Update(item.Title, item.Description, item.Actor, item.Preconditions, item.Steps, item.ExpectedResult, "Archived");
        await db.SaveChangesAsync(ct);
        return NoContent();
    }

    private static ProjectUserCaseDto ToDto(ProjectUserCase x) => new(x.Id, x.SquadId, x.Title, x.Description, x.Actor, x.Preconditions, x.Steps, x.ExpectedResult, x.Status, x.CreatedBy, x.CreatedUtc, x.UpdatedUtc);
    private static System.Linq.Expressions.Expression<Func<ProjectUserCase, ProjectUserCaseDto>> ToDtoExpression() => x => new ProjectUserCaseDto(x.Id, x.SquadId, x.Title, x.Description, x.Actor, x.Preconditions, x.Steps, x.ExpectedResult, x.Status, x.CreatedBy, x.CreatedUtc, x.UpdatedUtc);
}
