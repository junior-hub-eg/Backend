using JuniorHub.Api;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace JuniorHub.Api.Controllers;

[ApiController]
[Authorize]
[Route("api")]
public sealed class RecruitmentController(AuthDbContext db) : ControllerBase
{
    private static readonly object[] Questions =
    [
        new { text = "ما أفضل طريقة لتقسيم مهمة كبيرة؟", choices = new[] { "تأجيلها", "خطوات صغيرة", "تجاهل المتطلبات", "العمل دون خطة" } },
        new { text = "كيف تتعامل مع ملاحظة على عملك؟", choices = new[] { "أراجعها وأحسّن العمل", "أرفضها دائمًا", "أتجاهلها", "أحذف العمل" } },
        new { text = "ما الذي يساعد الفريق على التسليم؟", choices = new[] { "إخفاء التقدم", "تواصل واضح", "تغيير الهدف يوميًا", "العمل منفردًا" } },
        new { text = "ماذا تفعل عند اكتشاف خطأ؟", choices = new[] { "أوثقه وأصلحه", "أخفيه", "ألوم الفريق", "أوقف المشروع" } },
        new { text = "كيف تتعلم أداة جديدة؟", choices = new[] { "تجربة وتطبيق", "تخمين فقط", "تجنبها", "انتظار غير محدد" } }
    ];
    private static readonly int[] CorrectAnswers = [2, 1, 3, 2, 4];

    [HttpGet("jobs")]
    public async Task<IActionResult> Jobs() => Ok(await db.DemoJobs.AsNoTracking().OrderBy(x => x.Company).ToListAsync());

    [HttpPost("jobs/{id:guid}/applications")]
    public async Task<IActionResult> Apply(Guid id)
    {
        if (!await db.DemoJobs.AnyAsync(x => x.Id == id)) return NotFound();
        var sid = ApiControllerHelpers.StudentId(User);
        if (await db.JobApplications.AnyAsync(x => x.StudentId == sid && x.JobId == id)) return Conflict(new { message = "سبق أن تقدمت لهذه الوظيفة." });
        var application = new JobApplication { Id = Guid.NewGuid(), StudentId = sid, JobId = id, AppliedUtc = DateTimeOffset.UtcNow };
        db.JobApplications.Add(application);
        await db.SaveChangesAsync();
        return Created($"/api/applications/{application.Id}", application);
    }

    [HttpGet("jobs/{id:guid}/interview")]
    public async Task<IActionResult> InterviewQuestions(Guid id)
    {
        if (!await db.DemoJobs.AnyAsync(x => x.Id == id)) return NotFound();
        return Ok(new { jobId = id, questions = Questions });
    }

    [HttpPost("applications/{id:guid}/interview")]
    public async Task<IActionResult> SubmitInterview(Guid id, InterviewRequest req)
    {
        if (req.Answers is not { Length: 5 } || req.Answers.Any(x => x is < 1 or > 4)) return BadRequest(new { message = "أرسل خمس إجابات من 1 إلى 4." });
        var sid = ApiControllerHelpers.StudentId(User);
        var application = await db.JobApplications.SingleOrDefaultAsync(x => x.Id == id && x.StudentId == sid);
        if (application is null) return NotFound();
        if (application.Score is not null) return Conflict(new { message = "تم إرسال المقابلة من قبل." });
        var score = (int)Math.Round(req.Answers.Zip(CorrectAnswers).Count(x => x.First == x.Second) * 20.0);
        application.Score = score;
        application.Status = score >= 60 ? "Passed" : "NotPassed";
        if (score >= 60)
        {
            var student = await ApiControllerHelpers.CurrentStudent(db, User);
            if (student is null) return NotFound();
            await ApiControllerHelpers.RecordActivity(db, student, "RecruitmentCompleted", application.Id, 30);
        }
        await db.SaveChangesAsync();
        return Ok(new { score, passed = score >= 60, certificateType = score >= 60 ? "Simulation" : null, application.Status });
    }

    [HttpGet("applications")]
    public async Task<IActionResult> Applications()
    {
        var sid = ApiControllerHelpers.StudentId(User);
        return Ok(await db.JobApplications.Where(x => x.StudentId == sid).Join(db.DemoJobs, a => a.JobId, j => j.Id,
            (a, j) => new { a.Id, a.Status, a.Score, a.AppliedUtc, job = j }).ToListAsync());
    }

    [HttpGet("certificates")]
    public async Task<IActionResult> Certificates()
    {
        var sid = ApiControllerHelpers.StudentId(User);
        return Ok(await db.JobApplications.Where(x => x.StudentId == sid && x.Score >= 60)
            .Join(db.DemoJobs, a => a.JobId, j => j.Id, (a, j) => new { id = a.Id, type = "Simulation", title = j.Title, issuedUtc = a.AppliedUtc }).ToListAsync());
    }
}

public sealed record InterviewRequest(int[]? Answers);
