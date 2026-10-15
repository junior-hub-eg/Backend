using System.Security.Claims;
using JuniorHub.Api;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace JuniorHub.Api.Controllers;

[ApiController]
[Authorize]
[Route("api")]
public sealed class LearningController(AuthDbContext db) : ControllerBase
{
    [HttpGet("tracks")]
    public async Task<IActionResult> Tracks() => Ok(await db.LearningTracks.AsNoTracking().OrderBy(x => x.Name).ToListAsync());

    [HttpGet("tracks/{id:guid}")]
    public async Task<IActionResult> Track(Guid id)
    {
        var track = await db.LearningTracks.AsNoTracking().Where(x => x.Id == id)
            .Select(x => new { x.Id, x.Name, x.Category, x.Description, Lessons = db.LearningLessons.Where(l => l.TrackId == x.Id).OrderBy(l => l.Order) }).SingleOrDefaultAsync();
        return track is null ? NotFound() : Ok(track);
    }

    [HttpPut("tracks/{id:guid}/select")]
    public async Task<IActionResult> SelectTrack(Guid id)
    {
        if (!await db.LearningTracks.AnyAsync(x => x.Id == id)) return NotFound();
        var student = await ApiControllerHelpers.CurrentStudent(db, User);
        if (student is null) return NotFound(new { message = "ملف الطالب غير موجود." });
        student.ActiveTrackId = id;
        await db.SaveChangesAsync();
        return Ok(new { student.ActiveTrackId });
    }

    [HttpPost("tracks/{id:guid}/lessons/{lessonId:guid}/watch")]
    public async Task<IActionResult> WatchLesson(Guid id, Guid lessonId)
    {
        if (!await db.LearningLessons.AnyAsync(x => x.Id == lessonId && x.TrackId == id)) return NotFound();
        var student = await ApiControllerHelpers.CurrentStudent(db, User);
        if (student is null) return NotFound();
        await ApiControllerHelpers.RecordActivity(db, student, "VideoWatched", lessonId, 5);
        await db.SaveChangesAsync();
        return Ok(new { message = "تم تسجيل مشاهدة الدرس.", xpAwarded = 5 });
    }

    [HttpPost("tracks/{id:guid}/quiz")]
    public async Task<IActionResult> TrackQuiz(Guid id, TrackQuizRequest req)
    {
        var student = await ApiControllerHelpers.CurrentStudent(db, User);
        if (student is null) return NotFound();
        if (!await db.StudentActivities.AnyAsync(a => a.StudentId == student.Id && a.Kind == "VideoWatched" && db.LearningLessons.Any(l => l.Id == a.ItemId && l.TrackId == id)))
            return Conflict(new { message = "شاهد درسًا واحدًا على الأقل قبل الاختبار." });
        if (!await db.LearningTracks.AnyAsync(x => x.Id == id)) return NotFound();
        var passed = req.Answers is { Length: 3 } && req.Answers.SequenceEqual(new[] { 2, 1, 3 });
        if (passed) await ApiControllerHelpers.RecordActivity(db, student, "TrackQuizPassed", id, 10);
        await db.SaveChangesAsync();
        return Ok(new { passed, score = passed ? 100 : 0, xpAwarded = passed ? 10 : 0 });
    }

    [HttpPost("discovery/recommendations")]
    public async Task<IActionResult> Recommendations(DiscoveryRequest req)
    {
        var student = await ApiControllerHelpers.CurrentStudent(db, User);
        if (student is null) return NotFound();
        var allTracks = await db.LearningTracks.AsNoTracking().ToListAsync();
        var interests = (req.Interests ?? []).Where(x => !string.IsNullOrWhiteSpace(x)).Select(x => x.Trim()).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var recommendations = allTracks.Select(t => new { track = t, score = interests.Contains(t.Name) || interests.Contains(t.Category) ? 95 : 60 })
            .OrderByDescending(x => x.score).ThenBy(x => x.track.Name).Take(3)
            .Select(x => new { x.track.Id, x.track.Name, x.track.Category, matchPercent = x.score,
                reason = x.score == 95 ? "يتوافق مع اهتماماتك التي اخترتها." : "مسار مقترح لاستكشاف مجال جديد." }).ToArray();
        return Ok(new { source = "rule-based-demo", studentRef = student.StudentRef, recommendations });
    }
}

public sealed record DiscoveryRequest(string[]? Interests);
public sealed record TrackQuizRequest(int[]? Answers);
