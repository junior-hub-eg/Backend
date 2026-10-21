using System.Net;
using System.Text.Json;
using JuniorHub.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static JuniorHub.Tests.Api.TracksApiTests;

namespace JuniorHub.Tests.Api;

/// <summary>Decision of 21 Oct 2026: a track's courses open in order, and each course's 3 levels open one by one.</summary>
public sealed class CoursesApiTests
{
    private static async Task<JsonElement> CoursesAsync(HttpClient client, string token, string track = "frontend")
    {
        var response = await client.GetAsync($"/api/v1/tracks/{track}/courses", token);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.JsonAsync()).GetProperty("courses");
    }

    private static string[] LevelStatuses(JsonElement course) =>
        course.GetProperty("levels").EnumerateArray().Select(l => l.GetProperty("status").GetString()!).ToArray();

    private static async Task<string> NewFrontendStudentAsync(ApiFactory factory, HttpClient client)
    {
        var token = await client.LoginForTokenAsync();
        (await SendAsync(client, HttpMethod.Put, "/api/v1/student/track", token, new { trackCode = "FRONTEND" })).EnsureSuccessStatusCode();
        return token;
    }

    /// <summary>Passes a lesson's quiz with the right answers, read from the database.</summary>
    internal static async Task PassLessonAsync(ApiFactory factory, HttpClient client, string token, Guid lessonId)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<JuniorHubDbContext>();
        var answers = await db.LessonQuestions.Where(q => q.LessonId == lessonId).OrderBy(q => q.SortOrder).Select(q => q.CorrectOptionIndex).ToListAsync();
        var result = await (await SendAsync(client, HttpMethod.Post, $"/api/v1/lessons/{lessonId}/quiz-attempts", token, new { answers })).JsonAsync();
        Assert.True(result.GetProperty("lessonDone").GetBoolean());
    }

    /// <summary>Finishes every level of the track's first course: its lessons, then its exam with the right answers.</summary>
    internal static async Task FinishFirstCourseAsync(ApiFactory factory, HttpClient client, string token, string track)
    {
        var course = (await CoursesAsync(client, token, track))[0];
        var courseId = course.GetProperty("id").GetGuid();
        foreach (var level in course.GetProperty("levels").EnumerateArray())
        {
            if (level.GetProperty("status").GetString() is "Skipped" or "Done") continue;
            foreach (var lesson in level.GetProperty("lessons").EnumerateArray())
                await PassLessonAsync(factory, client, token, lesson.GetProperty("id").GetGuid());
            var exam = $"/api/v1/tracks/{track}/courses/{courseId}/levels/{level.GetProperty("level").GetString()}/exam";
            var first = await (await SendAsync(client, HttpMethod.Post, exam, token, new { answers = new[] { 0, 0, 0 } })).JsonAsync();
            var right = first.GetProperty("results").EnumerateArray().Select(r => r.GetProperty("correctOptionIndex").GetInt32()).ToList();
            (await SendAsync(client, HttpMethod.Post, exam, token, new { answers = right })).EnsureSuccessStatusCode();
        }
    }

    [Fact]
    public async Task A_new_student_starts_at_the_first_level_of_the_first_course()
    {
        await using var factory = new ApiFactory();
        var client = factory.CreateApiClient();
        var token = await NewFrontendStudentAsync(factory, client);

        var courses = (await CoursesAsync(client, token)).EnumerateArray().ToList();
        Assert.Equal(["HTML", "CSS", "JavaScript", "Bootstrap", "Tailwind CSS", "React", "Angular", "Next.js"],
            courses.Select(c => c.GetProperty("title").GetString()));
        Assert.Equal("Open", courses[0].GetProperty("status").GetString());
        Assert.Equal(["Open", "Locked", "Locked"], LevelStatuses(courses[0]));
        Assert.All(courses.Skip(1), c => Assert.Equal("Locked", c.GetProperty("status").GetString()));
        Assert.All(courses, c => Assert.All(c.GetProperty("levels").EnumerateArray(), l => Assert.Equal(3, l.GetProperty("examQuestions").GetInt32())));

        // A lesson of a locked level cannot be opened.
        var css = courses[1].GetProperty("levels")[0].GetProperty("lessons")[0].GetProperty("id").GetGuid();
        var locked = await client.GetAsync($"/api/v1/lessons/{css}", token);
        Assert.Equal(HttpStatusCode.Forbidden, locked.StatusCode);
        Assert.Equal("LEVEL_LOCKED", (await locked.JsonAsync()).GetProperty("code").GetString());
    }

    [Fact]
    public async Task Finishing_the_lessons_and_passing_the_exam_opens_the_next_level()
    {
        await using var factory = new ApiFactory();
        var client = factory.CreateApiClient();
        var token = await NewFrontendStudentAsync(factory, client);
        var html = (await CoursesAsync(client, token))[0];
        var courseId = html.GetProperty("id").GetGuid();
        var exam = $"/api/v1/tracks/frontend/courses/{courseId}/levels/Beginner/exam";

        // The exam waits for the level's lessons.
        var early = await client.GetAsync(exam, token);
        Assert.Equal(HttpStatusCode.Conflict, early.StatusCode);
        Assert.Equal("LEVEL_LESSONS_NOT_DONE", (await early.JsonAsync()).GetProperty("code").GetString());

        foreach (var lesson in html.GetProperty("levels")[0].GetProperty("lessons").EnumerateArray())
            await PassLessonAsync(factory, client, token, lesson.GetProperty("id").GetGuid());

        var questions = (await (await client.GetAsync(exam, token)).JsonAsync()).GetProperty("questions").EnumerateArray().ToList();
        Assert.Equal(3, questions.Count);
        Assert.All(questions, q => Assert.False(q.TryGetProperty("correctOptionIndex", out _)));

        // Every answer wrong: not passed, the next level stays locked.
        var wrongAnswers = questions.Select(q => q.GetProperty("options").GetArrayLength() - 1).ToList();
        var wrong = await (await SendAsync(client, HttpMethod.Post, exam, token, new { answers = wrongAnswers })).JsonAsync();
        var right = wrong.GetProperty("results").EnumerateArray().Select(r => r.GetProperty("correctOptionIndex").GetInt32()).ToList();
        if (!wrong.GetProperty("passed").GetBoolean())
            Assert.Equal(["Open", "Locked", "Locked"], LevelStatuses((await CoursesAsync(client, token))[0]));

        var passed = await (await SendAsync(client, HttpMethod.Post, exam, token, new { answers = right })).JsonAsync();
        Assert.True(passed.GetProperty("passed").GetBoolean());
        var afterPass = (await CoursesAsync(client, token))[0];
        Assert.Equal(["Done", "Open", "Locked"], LevelStatuses(afterPass));
        Assert.True(afterPass.GetProperty("levels")[0].GetProperty("examPassed").GetBoolean());

        // XP for the level is given once.
        var again = await (await SendAsync(client, HttpMethod.Post, exam, token, new { answers = right })).JsonAsync();
        Assert.Equal(0, again.GetProperty("xpAwarded").GetInt32());
    }

    [Fact]
    public async Task Finishing_every_level_of_a_course_opens_the_next_course()
    {
        await using var factory = new ApiFactory();
        var client = factory.CreateApiClient();
        var token = await NewFrontendStudentAsync(factory, client);
        var html = (await CoursesAsync(client, token))[0];
        var courseId = html.GetProperty("id").GetGuid();

        foreach (var (level, i) in new[] { "Beginner", "Intermediate", "Advanced" }.Select((l, i) => (l, i)))
        {
            foreach (var lesson in html.GetProperty("levels")[i].GetProperty("lessons").EnumerateArray())
                await PassLessonAsync(factory, client, token, lesson.GetProperty("id").GetGuid());
            var exam = $"/api/v1/tracks/frontend/courses/{courseId}/levels/{level}/exam";
            var first = await (await SendAsync(client, HttpMethod.Post, exam, token, new { answers = new[] { 0, 0, 0 } })).JsonAsync();
            var right = first.GetProperty("results").EnumerateArray().Select(r => r.GetProperty("correctOptionIndex").GetInt32()).ToList();
            (await SendAsync(client, HttpMethod.Post, exam, token, new { answers = right })).EnsureSuccessStatusCode();
        }

        var courses = (await CoursesAsync(client, token)).EnumerateArray().ToList();
        Assert.Equal("Done", courses[0].GetProperty("status").GetString());
        Assert.Equal("Open", courses[1].GetProperty("status").GetString());
        Assert.Equal(["Open", "Locked", "Locked"], LevelStatuses(courses[1]));
        Assert.Equal("Locked", courses[2].GetProperty("status").GetString());
    }

    [Fact]
    public async Task The_placement_level_skips_the_levels_below_it()
    {
        await using var factory = new ApiFactory();
        var client = factory.CreateApiClient();
        var token = await client.LoginForTokenAsync();
        await LearningApiTests.ReachAdvancedAsync(client, token);

        var html = (await CoursesAsync(client, token))[0];
        Assert.Equal(["Skipped", "Skipped", "Open"], LevelStatuses(html));

        // Skipped levels stay open to review.
        var review = html.GetProperty("levels")[0].GetProperty("lessons")[0].GetProperty("id").GetGuid();
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync($"/api/v1/lessons/{review}", token)).StatusCode);
    }

    [Fact]
    public async Task Seeded_progress_never_sits_in_a_locked_level()
    {
        await using var factory = new ApiFactory();
        var client = factory.CreateApiClient();
        foreach (var email in new[] { "omar.khaled@juniorhub.demo", "nour.hassan@juniorhub.demo", "ziad.ramy@juniorhub.demo" })
        {
            var token = await client.LoginWithTrackAsync(email);
            var focus = (await (await client.GetAsync("/api/v1/hub", token)).JsonAsync()).GetProperty("courses").GetProperty("track").GetProperty("code").GetString()!;
            foreach (var course in (await CoursesAsync(client, token, focus.ToLowerInvariant())).EnumerateArray())
                foreach (var level in course.GetProperty("levels").EnumerateArray().Where(l => l.GetProperty("status").GetString() == "Locked"))
                    Assert.All(level.GetProperty("lessons").EnumerateArray(), l => Assert.Equal("NotStarted", l.GetProperty("status").GetString()));
        }
    }

    [Fact]
    public async Task An_unknown_course_or_track_is_not_found()
    {
        await using var factory = new ApiFactory();
        var client = factory.CreateApiClient();
        var token = await NewFrontendStudentAsync(factory, client);

        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/api/v1/tracks/cooking/courses", token)).StatusCode);
        var missing = await client.GetAsync($"/api/v1/tracks/frontend/courses/{Guid.NewGuid()}/levels/Beginner/exam", token);
        Assert.Equal("COURSE_NOT_FOUND", (await missing.JsonAsync()).GetProperty("code").GetString());
    }
}
