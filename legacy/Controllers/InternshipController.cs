using JuniorHub.Api;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace JuniorHub.Api.Controllers;

[ApiController]
[Authorize]
[Route("api")]
public sealed class InternshipController(AuthDbContext db) : ControllerBase
{
    [HttpGet("squads/current")]
    public async Task<IActionResult> CurrentSquad()
    {
        var sid = ApiControllerHelpers.StudentId(User);
        var squad = await db.SquadMembers.Where(m => m.StudentId == sid).Join(db.Squads, m => m.SquadId, s => s.Id, (_, s) => s).SingleOrDefaultAsync();
        if (squad is null) return NotFound();
        var tasks = await db.SprintTasks.Where(t => t.SquadId == squad.Id).OrderBy(t => t.Status).ToListAsync();
        return Ok(new { squad, members = await db.SquadMembers.CountAsync(m => m.SquadId == squad.Id), tasks });
    }

    [HttpGet("tasks")]
    public async Task<IActionResult> Tasks()
    {
        var sid = ApiControllerHelpers.StudentId(User);
        var squadId = await db.SquadMembers.Where(m => m.StudentId == sid).Select(m => (Guid?)m.SquadId).SingleOrDefaultAsync();
        return squadId is null ? NotFound() : Ok(await db.SprintTasks.Where(t => t.SquadId == squadId).OrderBy(t => t.Status).ToListAsync());
    }

    [HttpPut("tasks/{id:guid}/status")]
    public async Task<IActionResult> UpdateTask(Guid id, TaskStatusRequest req)
    {
        if (req.Status is not ("ToDo" or "InProgress" or "Review" or "Done")) return BadRequest(new { message = "الحالة غير صالحة." });
        var sid = ApiControllerHelpers.StudentId(User);
        var task = await db.SprintTasks.SingleOrDefaultAsync(t => t.Id == id && db.SquadMembers.Any(m => m.StudentId == sid && m.SquadId == t.SquadId));
        if (task is null) return NotFound();
        var wasDone = task.Status == "Done";
        task.Status = req.Status;
        if (req.Status == "Done" && !wasDone)
        {
            var student = await ApiControllerHelpers.CurrentStudent(db, User);
            if (student is null) return NotFound();
            await ApiControllerHelpers.RecordActivity(db, student, "TaskDone", task.Id, 20);
        }
        await db.SaveChangesAsync();
        return Ok(task);
    }

    [HttpGet("leaderboard")]
    public async Task<IActionResult> Leaderboard()
    {
        var sid = ApiControllerHelpers.StudentId(User);
        var ownSquad = await db.SquadMembers.Where(x => x.StudentId == sid).Select(x => (Guid?)x.SquadId).SingleOrDefaultAsync();
        var ranks = await db.SquadMembers.Join(db.Students, m => m.StudentId, s => s.Id, (m, s) => new { m.SquadId, s.TotalXp })
            .GroupBy(x => x.SquadId).Select(g => new { squadId = g.Key, totalXp = g.Sum(x => x.TotalXp), learners = g.Count() })
            .OrderByDescending(x => x.totalXp).ToListAsync();
        var rankIndex = ownSquad is null ? -1 : ranks.FindIndex(x => x.squadId == ownSquad);
        int? ownRank = rankIndex < 0 ? null : rankIndex + 1;
        return Ok(new { topSquads = ranks.Take(5), mySquadId = ownSquad, myRank = ownRank });
    }
}

public sealed record TaskStatusRequest(string Status);
