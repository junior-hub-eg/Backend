using JuniorHub.Api;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace JuniorHub.Api.Controllers;

[ApiController]
[Authorize]
[Route("api")]
public sealed class DashboardController(AuthDbContext db) : ControllerBase
{
    [HttpGet("dashboard")]
    public async Task<IActionResult> Dashboard()
    {
        var sid = ApiControllerHelpers.StudentId(User);
        var student = await db.Students.AsNoTracking().SingleOrDefaultAsync(x => x.Id == sid);
        if (student is null) return NotFound();
        var squadId = await db.SquadMembers.Where(x => x.StudentId == sid).Select(x => (Guid?)x.SquadId).SingleOrDefaultAsync();
        var mentor = await db.StudentMentors.Where(x => x.StudentId == sid && x.EndedUtc == null)
            .Join(db.Mentors, x => x.MentorId, m => m.Id, (_, m) => m).SingleOrDefaultAsync();
        var tasks = squadId is null ? new List<SprintTask>() : await db.SprintTasks.Where(x => x.SquadId == squadId).ToListAsync();
        var applications = await db.JobApplications.CountAsync(x => x.StudentId == sid);
        return Ok(new { student.TotalXp, student.StreakDays, student.ActiveTrackId, currentMentor = mentor, tasks, applications });
    }

    [HttpGet("progress")]
    public async Task<IActionResult> Progress()
    {
        var sid = ApiControllerHelpers.StudentId(User);
        var activities = await db.StudentActivities.Where(x => x.StudentId == sid).OrderByDescending(x => x.CompletedUtc).ToListAsync();
        var xp = await db.XpTransactions.Where(x => x.StudentId == sid).OrderByDescending(x => x.CreatedUtc).ToListAsync();
        return Ok(new { activities, xp, totalXp = xp.Sum(x => x.Points) });
    }
}

internal static class ApiControllerHelpers
{
    public static Guid StudentId(System.Security.Claims.ClaimsPrincipal principal) => Guid.Parse(principal.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)!.Value);
    public static Task<StudentProfile?> CurrentStudent(AuthDbContext db, System.Security.Claims.ClaimsPrincipal principal) =>
        db.Students.SingleOrDefaultAsync(x => x.Id == StudentId(principal));

    public static async Task RecordActivity(AuthDbContext db, StudentProfile student, string kind, Guid itemId, int points)
    {
        if (await db.StudentActivities.AnyAsync(x => x.StudentId == student.Id && x.Kind == kind && x.ItemId == itemId)) return;
        db.StudentActivities.Add(new StudentActivity { Id = Guid.NewGuid(), StudentId = student.Id, Kind = kind, ItemId = itemId, CompletedUtc = DateTimeOffset.UtcNow });
        if (points > 0)
        {
            db.XpTransactions.Add(new XpTransaction { Id = Guid.NewGuid(), StudentId = student.Id, Reason = kind, SourceId = itemId, Points = points, CreatedUtc = DateTimeOffset.UtcNow });
            student.TotalXp += points;
        }
    }
}
