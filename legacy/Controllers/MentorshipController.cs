using JuniorHub.Api;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace JuniorHub.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/mentors")]
public sealed class MentorshipController(AuthDbContext db) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List() => Ok(await db.Mentors.AsNoTracking().OrderBy(x => x.FullName).ToListAsync());

    [HttpGet("current")]
    public async Task<IActionResult> Current()
    {
        var sid = ApiControllerHelpers.StudentId(User);
        var current = await db.StudentMentors.Where(x => x.StudentId == sid && x.EndedUtc == null)
            .Join(db.Mentors, x => x.MentorId, m => m.Id, (x, m) => new { x.Id, x.StartedUtc, mentor = m }).SingleOrDefaultAsync();
        return current is null ? NotFound() : Ok(current);
    }

    [HttpPut("current")]
    public async Task<IActionResult> Select(MentorSelection req)
    {
        if (!await db.Mentors.AnyAsync(x => x.Id == req.MentorId)) return NotFound(new { message = "المرشد غير موجود." });
        var sid = ApiControllerHelpers.StudentId(User);
        var current = await db.StudentMentors.SingleOrDefaultAsync(x => x.StudentId == sid && x.EndedUtc == null);
        if (current?.MentorId == req.MentorId) return Ok(current);
        if (current is not null) current.EndedUtc = DateTimeOffset.UtcNow;
        var next = new StudentMentor { Id = Guid.NewGuid(), StudentId = sid, MentorId = req.MentorId, StartedUtc = DateTimeOffset.UtcNow };
        db.StudentMentors.Add(next);
        await db.SaveChangesAsync();
        return Ok(next);
    }
}

public sealed record MentorSelection(Guid MentorId);
