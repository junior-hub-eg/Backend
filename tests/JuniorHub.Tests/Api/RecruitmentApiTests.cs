using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using JuniorHub.Infrastructure.Persistence;
using JuniorHub.Infrastructure.Seeding;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static JuniorHub.Tests.Api.TracksApiTests;

namespace JuniorHub.Tests.Api;

/// <summary>Recruitment Practice (US-36 to US-40): practice jobs, the 5-question interview and certificates.</summary>
public sealed class RecruitmentApiTests
{
    private static async Task<JsonElement> OkAsync(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.JsonAsync();
    }

    private static async Task<string> CodeAsync(HttpResponseMessage response) => (await response.JsonAsync()).GetProperty("code").GetString()!;

    [Fact]
    public async Task Only_the_jobs_of_the_students_tracks_are_listed_and_open()
    {
        await using var factory = new ApiFactory();
        var client = factory.CreateApiClient();
        var token = await client.LoginWithTrackAsync(trackCode: "GAMING");

        var list = await OkAsync(await client.GetAsync("/api/v1/recruitment/jobs", token));

        Assert.True(list.GetProperty("isSimulation").GetBoolean());
        Assert.Equal("Simulation", list.GetProperty("label").GetString());
        var job = Assert.Single(list.GetProperty("jobs").EnumerateArray());
        Assert.Equal("GAMING", job.GetProperty("trackCode").GetString());
        Assert.True(job.GetProperty("isSimulation").GetBoolean());
        Assert.Equal(JsonValueKind.Null, job.GetProperty("myApplication").ValueKind);

        // A job of another track cannot be opened or applied to.
        using var scope = factory.Services.CreateScope();
        var other = await scope.ServiceProvider.GetRequiredService<JuniorHubDbContext>().JobPostings
            .Where(j => j.Role == "Junior Frontend Developer").Select(j => j.Id).SingleAsync();
        var view = await client.GetAsync($"/api/v1/recruitment/jobs/{other}", token);
        Assert.Equal(HttpStatusCode.Forbidden, view.StatusCode);
        Assert.Equal("JOB_NOT_IN_YOUR_TRACKS", await CodeAsync(view));
        var apply = await SendAsync(client, HttpMethod.Post, $"/api/v1/recruitment/jobs/{other}/apply", token);
        Assert.Equal("JOB_NOT_IN_YOUR_TRACKS", await CodeAsync(apply));

        // Starting the track opens its job.
        (await SendAsync(client, HttpMethod.Put, "/api/v1/student/track", token, new { trackCode = "FRONTEND" })).EnsureSuccessStatusCode();
        Assert.Equal(2, (await OkAsync(await client.GetAsync("/api/v1/recruitment/jobs", token))).GetProperty("jobs").GetArrayLength());
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync($"/api/v1/recruitment/jobs/{other}", token)).StatusCode);
    }

    [Fact]
    public async Task Apply_once_answer_the_interview_try_again_and_get_a_certificate()
    {
        await using var factory = new ApiFactory();
        var client = factory.CreateApiClient();
        var token = await client.LoginWithTrackAsync(trackCode: "FRONTEND");
        var jobs = await OkAsync(await client.GetAsync("/api/v1/recruitment/jobs", token));
        var id = jobs.GetProperty("jobs").EnumerateArray().First(j => j.GetProperty("trackCode").GetString() == "FRONTEND").GetProperty("id").GetGuid();
        var path = $"/api/v1/recruitment/jobs/{id}";

        // No questions and no interview before applying.
        Assert.Empty((await OkAsync(await client.GetAsync(path, token))).GetProperty("questions").EnumerateArray());
        var early = await SendAsync(client, HttpMethod.Post, $"{path}/interview", token, new { answers = new[] { 0, 0, 0, 0, 0 } });
        Assert.Equal(HttpStatusCode.Conflict, early.StatusCode);
        Assert.Equal("NOT_APPLIED", await CodeAsync(early));

        var applied = await OkAsync(await SendAsync(client, HttpMethod.Post, $"{path}/apply", token));
        Assert.Equal("Applied", applied.GetProperty("job").GetProperty("myApplication").GetProperty("status").GetString());
        var questions = applied.GetProperty("questions").EnumerateArray().ToList();
        Assert.Equal(5, questions.Count);
        Assert.All(questions, q => Assert.False(q.TryGetProperty("correctOptionIndex", out _)));
        var again = await SendAsync(client, HttpMethod.Post, $"{path}/apply", token);
        Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);
        Assert.Equal("ALREADY_APPLIED", await CodeAsync(again));

        var invalid = await SendAsync(client, HttpMethod.Post, $"{path}/interview", token, new { answers = new[] { 0, 0, 0, 0 } });
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        Assert.Equal("ANSWERS_INVALID", await CodeAsync(invalid));

        // Frontend: 2 of 5 right with all first options (40%), not passed, but the first completion gives 30 XP.
        var first = await OkAsync(await SendAsync(client, HttpMethod.Post, $"{path}/interview", token, new { answers = new[] { 0, 0, 0, 0, 0 } }));
        Assert.Equal(40, first.GetProperty("scorePercent").GetInt32());
        Assert.False(first.GetProperty("passed").GetBoolean());
        Assert.Equal(30, first.GetProperty("xpAwarded").GetInt32());
        Assert.Equal(JsonValueKind.Null, first.GetProperty("certificate").ValueKind);
        var right = first.GetProperty("results").EnumerateArray().Select(r => r.GetProperty("correctOptionIndex").GetInt32()).ToArray();

        var second = await OkAsync(await SendAsync(client, HttpMethod.Post, $"{path}/interview", token, new { answers = right }));
        Assert.Equal(100, second.GetProperty("scorePercent").GetInt32());
        Assert.True(second.GetProperty("passed").GetBoolean());
        Assert.Equal(0, second.GetProperty("xpAwarded").GetInt32());
        Assert.Equal("Simulation completed. This is not a job offer.", second.GetProperty("disclaimer").GetString());
        var code = second.GetProperty("certificate").GetProperty("code").GetString()!;
        Assert.Matches(new Regex("^JH-SIM-[A-Z0-9]{6}$"), code);

        var passedAgain = await SendAsync(client, HttpMethod.Post, $"{path}/interview", token, new { answers = right });
        Assert.Equal("ALREADY_PASSED", await CodeAsync(passedAgain));

        var mine = (await OkAsync(await client.GetAsync(path, token))).GetProperty("job").GetProperty("myApplication");
        Assert.Equal("InterviewPassed", mine.GetProperty("status").GetString());
        Assert.Equal(2, mine.GetProperty("attempts").GetInt32());
        Assert.Equal(100, mine.GetProperty("bestScorePercent").GetInt32());
        Assert.Equal(code, mine.GetProperty("certificate").GetProperty("code").GetString());

        var certificates = await OkAsync(await client.GetAsync("/api/v1/student/certificates", token));
        Assert.Equal(code, certificates.EnumerateArray().Single().GetProperty("code").GetString());

        // Anyone can check the code, and it always says it is not a job offer.
        var anonymous = factory.CreateApiClient();
        var checkedCode = await OkAsync(await anonymous.GetAsync($"/api/v1/recruitment/certificates/{code.ToLowerInvariant()}"));
        Assert.Equal("Junior Frontend Developer", checkedCode.GetProperty("role").GetString());
        Assert.Equal(100, checkedCode.GetProperty("scorePercent").GetInt32());
        Assert.Equal("Simulation completed. This is not a job offer.", checkedCode.GetProperty("disclaimer").GetString());
        Assert.Equal(HttpStatusCode.NotFound, (await anonymous.GetAsync("/api/v1/recruitment/certificates/JH-SIM-000000")).StatusCode);

        var hub = await OkAsync(await client.GetAsync("/api/v1/hub", token));
        Assert.True(hub.GetProperty("recruitment").GetProperty("lastResult").GetProperty("passed").GetBoolean());
    }

    [Fact]
    public async Task Jobs_added_to_the_content_after_the_first_load_are_added_on_startup()
    {
        await using var factory = new ApiFactory();
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<JuniorHubDbContext>();
        var gaming = await db.JobPostings.Include(j => j.Questions).SingleAsync(j => j.Role == "Junior Game Developer");
        db.RecruitmentQuestions.RemoveRange(gaming.Questions);
        db.JobPostings.Remove(gaming);
        await db.SaveChangesAsync();

        await ActivatorUtilities.CreateInstance<DemoDataService>(scope.ServiceProvider).AddNewJobsAsync(CancellationToken.None);

        Assert.Equal(8, await db.JobPostings.CountAsync());
        Assert.Equal(5, await db.RecruitmentQuestions.CountAsync(q => q.JobPostingId == gaming.Id));
    }
}
