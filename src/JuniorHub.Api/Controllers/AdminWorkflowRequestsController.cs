using JuniorHub.Api.Http;
using JuniorHub.Domain.Administration;
using JuniorHub.Domain.Interns;
using JuniorHub.Infrastructure.Auth;
using JuniorHub.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace JuniorHub.Api.Controllers;

public sealed record CreateSquadChangeRequest(Guid TargetSquadId, string? Reason = null);
public sealed record CreateMentorTrackRequest(Guid TrackId, string? Reason = null);
public sealed record ReviewRequest(bool Approve, string? Note = null);
public sealed record SquadChangeRequestDto(Guid Id, Guid StudentId, Guid TargetSquadId, string? Reason, string Status, DateTime CreatedUtc, Guid? ReviewedBy, DateTime? ReviewedUtc, string? ReviewNote);
public sealed record MentorTrackRequestDto(Guid Id, Guid MentorId, Guid TrackId, string? TrackName, string? Reason, string Status, DateTime CreatedUtc, Guid? ReviewedBy, DateTime? ReviewedUtc, string? ReviewNote);

/// <summary>Student squad-change requests and mentor track requests, both reviewed by an admin.</summary>
[ApiController]
[Route("api/v1")]
[AllowWithoutTrack]
public sealed class AdminWorkflowRequestsController(JuniorHubDbContext db) : ControllerBase
{
    private Guid UserId => Guid.TryParse(User.FindFirst(JwtClaims.Subject)?.Value, out var id)
        ? id : throw new InvalidOperationException("Authenticated user id is missing.");

    [HttpPost("student/squad-change-requests")]
    [Authorize(Roles = "Student")]
    public async Task<ActionResult<SquadChangeRequestDto>> CreateSquadChange([FromBody] CreateSquadChangeRequest request, CancellationToken ct)
    {
        var targetExists = await db.Squads.AnyAsync(x => x.Id == request.TargetSquadId, ct);
        if (!targetExists) return NotFound(new { code = "SQUAD_NOT_FOUND" });
        var currentMember = await db.SquadMembers.AnyAsync(x => x.StudentId == UserId && x.LeftUtc == null, ct);
        if (!currentMember) return Conflict(new { code = "NO_CURRENT_SQUAD", message = "Only a student in an active squad can request a squad change." });
        var alreadyPending = await db.SquadChangeRequests.AnyAsync(x => x.StudentId == UserId && x.Status == "Pending", ct);
        if (alreadyPending) return Conflict(new { code = "REQUEST_ALREADY_PENDING" });
        var currentSquadId = await db.SquadMembers.Where(x => x.StudentId == UserId && x.LeftUtc == null).Select(x => x.SquadId).FirstAsync(ct);
        if (currentSquadId == request.TargetSquadId) return BadRequest(new { code = "SAME_SQUAD" });
        var entity = new SquadChangeRequest(UserId, request.TargetSquadId, request.Reason, DateTime.UtcNow);
        db.SquadChangeRequests.Add(entity);
        await db.SaveChangesAsync(ct);
        return Ok(ToDto(entity));
    }

    [HttpGet("student/squad-change-requests/mine")]
    [Authorize(Roles = "Student")]
    public async Task<ActionResult<IReadOnlyList<SquadChangeRequestDto>>> MySquadChanges(CancellationToken ct) =>
        Ok(await db.SquadChangeRequests.AsNoTracking().Where(x => x.StudentId == UserId).OrderByDescending(x => x.CreatedUtc)
            .Select(x => new SquadChangeRequestDto(x.Id, x.StudentId, x.TargetSquadId, x.Reason, x.Status, x.CreatedUtc, x.ReviewedBy, x.ReviewedUtc, x.ReviewNote)).ToListAsync(ct));

    [HttpGet("admin/squad-change-requests")]
    [Authorize(Roles = "Admin")]
    public async Task<ActionResult<IReadOnlyList<SquadChangeRequestDto>>> SquadChanges([FromQuery] string status = "Pending", CancellationToken ct = default)
    {
        var query = db.SquadChangeRequests.AsNoTracking();
        if (!string.Equals(status, "all", StringComparison.OrdinalIgnoreCase)) query = query.Where(x => x.Status == status);
        return Ok(await query.OrderByDescending(x => x.CreatedUtc).Select(x => new SquadChangeRequestDto(x.Id, x.StudentId, x.TargetSquadId, x.Reason, x.Status, x.CreatedUtc, x.ReviewedBy, x.ReviewedUtc, x.ReviewNote)).ToListAsync(ct));
    }

    [HttpPost("admin/squad-change-requests/{id:guid}/review")]
    [Authorize(Roles = "Admin")]
    public async Task<ActionResult<SquadChangeRequestDto>> ReviewSquadChange(Guid id, [FromBody] ReviewRequest request, CancellationToken ct)
    {
        var entity = await db.SquadChangeRequests.SingleOrDefaultAsync(x => x.Id == id, ct);
        if (entity is null) return NotFound();
        if (entity.Status != "Pending") return Conflict(new { code = "REQUEST_ALREADY_REVIEWED" });
        if (request.Approve)
        {
            var targetExists = await db.Squads.AnyAsync(x => x.Id == entity.TargetSquadId, ct);
            if (!targetExists) return Conflict(new { code = "TARGET_SQUAD_NO_LONGER_EXISTS" });
            var member = await db.SquadMembers.SingleOrDefaultAsync(x => x.StudentId == entity.StudentId && x.LeftUtc == null, ct);
            if (member is null) return Conflict(new { code = "ACTIVE_MEMBERSHIP_NOT_FOUND" });
            var role = member.Role;
            member.LeftUtc = DateTime.UtcNow;
            db.SquadMembers.Add(new SquadMember { SquadId = entity.TargetSquadId, StudentId = entity.StudentId, Role = role, JoinedUtc = DateTime.UtcNow });
        }
        try { entity.Review(UserId, request.Approve, request.Note, DateTime.UtcNow); }
        catch (InvalidOperationException ex) { return Conflict(new { code = "REQUEST_ALREADY_REVIEWED", message = ex.Message }); }
        await db.SaveChangesAsync(ct);
        return Ok(ToDto(entity));
    }

    [HttpPost("mentor/track-requests")]
    [Authorize(Roles = "Mentor")]
    public async Task<ActionResult<MentorTrackRequestDto>> CreateTrackRequest([FromBody] CreateMentorTrackRequest request, CancellationToken ct)
    {
        var track = await db.Tracks.AsNoTracking().SingleOrDefaultAsync(x => x.Id == request.TrackId, ct);
        if (track is null) return NotFound(new { code = "TRACK_NOT_FOUND" });
        var mentor = await db.Mentors.SingleOrDefaultAsync(x => x.Id == UserId, ct);
        if (mentor is null) return Conflict(new { code = "MENTOR_PROFILE_NOT_FOUND" });
        if (mentor.TrackId == request.TrackId || await db.MentorTrackAssignments.AnyAsync(x => x.MentorId == UserId && x.TrackId == request.TrackId, ct))
            return BadRequest(new { code = "TRACK_ALREADY_ASSIGNED" });
        var pending = await db.MentorTrackRequests.AnyAsync(x => x.MentorId == UserId && x.Status == "Pending" && x.TrackId == request.TrackId, ct);
        if (pending) return Conflict(new { code = "REQUEST_ALREADY_PENDING" });
        var entity = new MentorTrackRequest(UserId, request.TrackId, request.Reason, DateTime.UtcNow);
        db.MentorTrackRequests.Add(entity);
        await db.SaveChangesAsync(ct);
        return Ok(ToDto(entity, track.Name));
    }

    [HttpGet("mentor/tracks")]
    [Authorize(Roles = "Mentor")]
    public async Task<IActionResult> MyTracks(CancellationToken ct)
    {
        var mentor = await db.Mentors.AsNoTracking().SingleOrDefaultAsync(x => x.Id == UserId, ct);
        if (mentor is null) return NotFound(new { code = "MENTOR_PROFILE_NOT_FOUND" });
        var tracks = await db.Tracks.AsNoTracking()
            .Where(t => t.Id == mentor.TrackId || db.MentorTrackAssignments.Any(a => a.MentorId == UserId && a.TrackId == t.Id))
            .OrderBy(t => t.Name).Select(t => new { t.Id, t.Code, t.Name, t.ShortDescription }).ToListAsync(ct);
        return Ok(tracks);
    }

    [HttpGet("mentor/track-requests/mine")]
    [Authorize(Roles = "Mentor")]
    public async Task<ActionResult<IReadOnlyList<MentorTrackRequestDto>>> MyTrackRequests(CancellationToken ct) =>
        Ok(await db.MentorTrackRequests.AsNoTracking().Where(x => x.MentorId == UserId).OrderByDescending(x => x.CreatedUtc)
            .Join(db.Tracks.AsNoTracking(), r => r.TrackId, t => t.Id, (r, t) => new MentorTrackRequestDto(r.Id, r.MentorId, r.TrackId, t.Name, r.Reason, r.Status, r.CreatedUtc, r.ReviewedBy, r.ReviewedUtc, r.ReviewNote)).ToListAsync(ct));

    [HttpGet("admin/mentor-track-requests")]
    [Authorize(Roles = "Admin")]
    public async Task<ActionResult<IReadOnlyList<MentorTrackRequestDto>>> TrackRequests([FromQuery] string status = "Pending", CancellationToken ct = default)
    {
        var query = db.MentorTrackRequests.AsNoTracking();
        if (!string.Equals(status, "all", StringComparison.OrdinalIgnoreCase)) query = query.Where(x => x.Status == status);
        return Ok(await query.Join(db.Tracks.AsNoTracking(), r => r.TrackId, t => t.Id, (r, t) => new MentorTrackRequestDto(r.Id, r.MentorId, r.TrackId, t.Name, r.Reason, r.Status, r.CreatedUtc, r.ReviewedBy, r.ReviewedUtc, r.ReviewNote)).OrderByDescending(x => x.CreatedUtc).ToListAsync(ct));
    }

    [HttpPost("admin/mentor-track-requests/{id:guid}/review")]
    [Authorize(Roles = "Admin")]
    public async Task<ActionResult<MentorTrackRequestDto>> ReviewTrackRequest(Guid id, [FromBody] ReviewRequest request, CancellationToken ct)
    {
        var entity = await db.MentorTrackRequests.SingleOrDefaultAsync(x => x.Id == id, ct);
        if (entity is null) return NotFound();
        if (entity.Status != "Pending") return Conflict(new { code = "REQUEST_ALREADY_REVIEWED" });
        var mentor = await db.Mentors.SingleOrDefaultAsync(x => x.Id == entity.MentorId, ct);
        var track = await db.Tracks.AsNoTracking().SingleOrDefaultAsync(x => x.Id == entity.TrackId, ct);
        if (mentor is null || track is null) return Conflict(new { code = "MENTOR_OR_TRACK_NOT_FOUND" });
        if (request.Approve && mentor.TrackId != entity.TrackId && !await db.MentorTrackAssignments.AnyAsync(x => x.MentorId == entity.MentorId && x.TrackId == entity.TrackId, ct))
            db.MentorTrackAssignments.Add(new MentorTrackAssignment(entity.MentorId, entity.TrackId, DateTime.UtcNow));
        try { entity.Review(UserId, request.Approve, request.Note, DateTime.UtcNow); }
        catch (InvalidOperationException ex) { return Conflict(new { code = "REQUEST_ALREADY_REVIEWED", message = ex.Message }); }
        await db.SaveChangesAsync(ct);
        return Ok(ToDto(entity, track.Name));
    }

    private static SquadChangeRequestDto ToDto(SquadChangeRequest x) => new(x.Id, x.StudentId, x.TargetSquadId, x.Reason, x.Status, x.CreatedUtc, x.ReviewedBy, x.ReviewedUtc, x.ReviewNote);
    private static MentorTrackRequestDto ToDto(MentorTrackRequest x, string? trackName) => new(x.Id, x.MentorId, x.TrackId, trackName, x.Reason, x.Status, x.CreatedUtc, x.ReviewedBy, x.ReviewedUtc, x.ReviewNote);
}
