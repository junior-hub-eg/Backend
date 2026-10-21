using JuniorHub.Domain.Enums;
using System.Net;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using static JuniorHub.Tests.Api.TracksApiTests;

namespace JuniorHub.Tests.Api;

public sealed class LearningApiTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private const string Omar = "omar.khaled@juniorhub.demo";
    private readonly HttpClient _client = factory.CreateApiClient();

    private static async Task<JsonElement> OkAsync(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.JsonAsync();
    }

    private static IEnumerable<JsonElement> Lessons(JsonElement track) =>
        track.GetProperty("modules").EnumerateArray().SelectMany(m => m.GetProperty("lessons").EnumerateArray());

    /// <summary>Takes the Frontend placement test with every answer right: Advanced, so every earlier level is open (Skipped).</summary>
    internal static async Task ReachAdvancedAsync(HttpClient client, string token)
    {
        var test = await (await client.GetAsync("/api/v1/tracks/frontend/placement", token)).JsonAsync();
        var first = await (await SendAsync(client, HttpMethod.Post, "/api/v1/tracks/frontend/placement", token,
            new { answers = test.GetProperty("questions").EnumerateArray().Select(_ => 0) })).JsonAsync();
        var right = first.GetProperty("results").EnumerateArray().Select(r => r.GetProperty("correctOptionIndex").GetInt32()).ToList();
        (await SendAsync(client, HttpMethod.Post, "/api/v1/tracks/frontend/placement", token, new { answers = right })).EnsureSuccessStatusCode();
    }

    private static async Task<Guid> LessonIdAsync(HttpClient client, string token, string title) =>
        Lessons(await OkAsync(await client.GetAsync("/api/v1/student/track/lessons", token)))
            .Single(l => l.GetProperty("title").GetString() == title).GetProperty("id").GetGuid();

    [Fact]
    public async Task The_active_track_lists_its_courses_and_lessons_with_status()
    {
        // FR-LRN-01 with courses (21 Oct 2026): Omar finished HTML and CSS and is in JavaScript with Variables passed.
        var track = await OkAsync(await _client.GetAsync("/api/v1/student/track/lessons", await _client.LoginWithTrackAsync(Omar)));

        Assert.Equal("FRONTEND", track.GetProperty("trackCode").GetString());
        Assert.True(track.GetProperty("hasLessons").GetBoolean());
        var modules = track.GetProperty("modules").EnumerateArray().ToList();
        Assert.Equal(["HTML", "CSS", "JavaScript", "Bootstrap", "Tailwind CSS", "React", "Angular", "Next.js"],
            modules.Select(m => m.GetProperty("title").GetString()));

        var level = Enum.Parse<TrackLevel>(track.GetProperty("level").GetString()!);
        Assert.All(modules.Take(2).SelectMany(m => m.GetProperty("lessons").EnumerateArray())
            .Where(l => Enum.Parse<TrackLevel>(l.GetProperty("level").GetString()!) >= level),
            l => Assert.Equal("Done", l.GetProperty("status").GetString()));

        var javascript = modules[2].GetProperty("lessons").EnumerateArray().ToList();
        Assert.Equal(["Variables", "Functions", "Conditions", "Functions with two inputs"], javascript.Select(l => l.GetProperty("title").GetString()));
        Assert.Equal("Done", javascript[0].GetProperty("status").GetString());
        Assert.Equal("InProgress", javascript[1].GetProperty("status").GetString());
        // The four JavaScript lessons link to a Grade 9 lesson, and Omar is in Grade 9.
        Assert.All(javascript, l => Assert.True(l.GetProperty("hasSchoolLink").GetBoolean()));
        Assert.Equal(javascript[1].GetProperty("id").GetGuid(), track.GetProperty("nextLessonId").GetGuid());
    }

    [Fact]
    public async Task Every_track_has_courses()
    {
        // Nour is seeded on UI/UX, which has courses now too.
        var track = await OkAsync(await _client.GetAsync("/api/v1/student/track/lessons", await _client.LoginWithTrackAsync("nour.hassan@juniorhub.demo")));

        Assert.Equal("UIUX", track.GetProperty("trackCode").GetString());
        Assert.True(track.GetProperty("hasLessons").GetBoolean());
        Assert.Equal(5, track.GetProperty("modules").GetArrayLength());
    }

    [Fact]
    public async Task Any_track_can_be_previewed_by_code_before_it_is_chosen()
    {
        // The demo student learns Testing: Frontend is shown from Beginner with nothing started.
        var track = await OkAsync(await _client.GetAsync("/api/v1/tracks/frontend/lessons", await _client.LoginWithTrackAsync()));

        Assert.Equal("FRONTEND", track.GetProperty("trackCode").GetString());
        Assert.Equal("Beginner", track.GetProperty("level").GetString());
        Assert.Equal(25, Lessons(track).Count());
        Assert.All(Lessons(track), l => Assert.Equal("NotStarted", l.GetProperty("status").GetString()));
        Assert.Equal(Lessons(track).First().GetProperty("id").GetGuid(), track.GetProperty("nextLessonId").GetGuid());

        var mine = await OkAsync(await _client.GetAsync("/api/v1/tracks/FRONTEND/lessons", await _client.LoginWithTrackAsync(Omar)));
        Assert.Equal("Done", Lessons(mine).First().GetProperty("status").GetString());

        var missing = await _client.GetAsync("/api/v1/tracks/cooking/lessons", await _client.LoginWithTrackAsync());
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
        Assert.Equal("TRACK_NOT_FOUND", (await missing.JsonAsync()).GetProperty("code").GetString());
    }

    [Fact]
    public async Task A_lesson_has_its_steps_school_link_and_quiz_without_answers()
    {
        // FR-LRN-02: own database, because the first open creates the student's progress.
        await using var own = new ApiFactory();
        var client = own.CreateApiClient();
        var token = await client.LoginWithTrackAsync(Omar);
        await ReachAdvancedAsync(client, token); // Conditions is an Intermediate lesson.
        var lesson = await OkAsync(await client.GetAsync($"/api/v1/lessons/{await LessonIdAsync(client, token, "Conditions")}", token));

        Assert.Equal("Conditions", lesson.GetProperty("title").GetString());
        Assert.Equal("SchoolLink", lesson.GetProperty("currentStep").GetString());
        Assert.False(string.IsNullOrWhiteSpace(lesson.GetProperty("tryIt").GetProperty("starterCode").GetString()));
        Assert.False(string.IsNullOrWhiteSpace(lesson.GetProperty("tryIt").GetProperty("expectedOutput").GetString()));
        var link = lesson.GetProperty("schoolLink");
        Assert.Equal("Math", link.GetProperty("subject").GetString());
        Assert.False(string.IsNullOrWhiteSpace(link.GetProperty("bridgeText").GetString()));
        Assert.Equal(3, lesson.GetProperty("questions").GetArrayLength());
        Assert.All(lesson.GetProperty("questions").EnumerateArray(), q =>
        {
            Assert.False(q.TryGetProperty("correctOptionIndex", out _));
            Assert.False(q.TryGetProperty("helpIfWrong", out _));
        });
    }

    [Fact]
    public async Task An_unknown_lesson_is_not_found()
    {
        var response = await _client.GetAsync($"/api/v1/lessons/{Guid.NewGuid()}", await _client.LoginWithTrackAsync(Omar));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("LESSON_NOT_FOUND", (await response.JsonAsync()).GetProperty("code").GetString());
    }

    [Fact]
    public async Task Steps_move_the_lesson_forward_and_repeating_one_changes_nothing()
    {
        // FR-LRN-03: own database because it changes progress. Conditions was never opened in the seed.
        await using var own = new ApiFactory();
        var client = own.CreateApiClient();
        var token = await client.LoginWithTrackAsync(Omar);
        await ReachAdvancedAsync(client, token); // Conditions is an Intermediate lesson.
        var id = await LessonIdAsync(client, token, "Conditions");
        await OkAsync(await client.GetAsync($"/api/v1/lessons/{id}", token));

        Assert.Equal("Video", (await OkAsync(await SendAsync(client, HttpMethod.Put, $"/api/v1/lessons/{id}/steps/SchoolLink", token))).GetProperty("currentStep").GetString());
        Assert.Equal("TryIt", (await OkAsync(await SendAsync(client, HttpMethod.Put, $"/api/v1/lessons/{id}/steps/Video", token))).GetProperty("currentStep").GetString());
        Assert.Equal("TryIt", (await OkAsync(await SendAsync(client, HttpMethod.Put, $"/api/v1/lessons/{id}/steps/Video", token))).GetProperty("currentStep").GetString());
        Assert.Equal("Quiz", (await OkAsync(await SendAsync(client, HttpMethod.Put, $"/api/v1/lessons/{id}/steps/TryIt", token))).GetProperty("currentStep").GetString());

        var bad = await SendAsync(client, HttpMethod.Put, $"/api/v1/lessons/{id}/steps/Quiz", token);
        Assert.Equal(HttpStatusCode.Conflict, bad.StatusCode);
        Assert.Equal("INVALID_STEP", (await bad.JsonAsync()).GetProperty("code").GetString());
    }

    [Fact]
    public async Task Passing_the_lesson_quiz_finishes_the_lesson_awards_xp_and_the_badge_once()
    {
        // FR-LRN-04
        await using var own = new ApiFactory();
        var client = own.CreateApiClient();
        var token = await client.LoginWithTrackAsync(Omar);
        var id = await LessonIdAsync(client, token, "Functions");
        var before = (await OkAsync(await client.GetAsync("/api/v1/student/achievements", token)));

        // A wrong answer comes back with its help text and the lesson stays open.
        var wrong = await OkAsync(await SendAsync(client, HttpMethod.Post, $"/api/v1/lessons/{id}/quiz-attempts", token, new { answers = new[] { 9, 9, 9 } }));
        Assert.False(wrong.GetProperty("lessonDone").GetBoolean());
        Assert.All(wrong.GetProperty("results").EnumerateArray(), r =>
        {
            Assert.False(r.GetProperty("correct").GetBoolean());
            Assert.False(string.IsNullOrWhiteSpace(r.GetProperty("helpIfWrong").GetString()));
        });

        var answers = await CorrectAnswersAsync(own, id);
        var pass = await OkAsync(await SendAsync(client, HttpMethod.Post, $"/api/v1/lessons/{id}/quiz-attempts", token, new { answers }));
        Assert.True(pass.GetProperty("lessonDone").GetBoolean());
        Assert.Equal(40, pass.GetProperty("xpAwarded").GetInt32());
        Assert.Equal("LINK_MATH_FUNCTIONS", pass.GetProperty("badge").GetProperty("code").GetString());
        Assert.Equal(before.GetProperty("totalXp").GetInt32() + 40, pass.GetProperty("totalXp").GetInt32());

        var again = await OkAsync(await SendAsync(client, HttpMethod.Post, $"/api/v1/lessons/{id}/quiz-attempts", token, new { answers }));
        Assert.Equal(0, again.GetProperty("xpAwarded").GetInt32());
        Assert.Equal(JsonValueKind.Null, again.GetProperty("badge").ValueKind);

        var achievements = await OkAsync(await client.GetAsync("/api/v1/student/achievements", token));
        Assert.Contains(achievements.GetProperty("badges").EnumerateArray(), b => b.GetProperty("code").GetString() == "LINK_MATH_FUNCTIONS");
        Assert.True(achievements.GetProperty("streakDays").GetInt32() >= 1);

        var lessons = await OkAsync(await client.GetAsync("/api/v1/student/track/lessons", token));
        Assert.Equal("Done", Lessons(lessons).Single(l => l.GetProperty("title").GetString() == "Functions").GetProperty("status").GetString());
    }

    [Fact]
    public async Task Achievements_show_xp_streak_and_badges()
    {
        // FR-LRN-06: Omar passed Variables in the seed.
        var achievements = await OkAsync(await _client.GetAsync("/api/v1/student/achievements", await _client.LoginWithTrackAsync(Omar)));

        Assert.True(achievements.GetProperty("totalXp").GetInt32() > 0);
        var badge = Assert.Single(achievements.GetProperty("badges").EnumerateArray());
        Assert.Equal("LINK_MATH_VARIABLES", badge.GetProperty("code").GetString());
        Assert.True(badge.TryGetProperty("earnedUtc", out _));
    }

    /// <summary>The correct options straight from the database (the API never sends them).</summary>
    private static async Task<int[]> CorrectAnswersAsync(ApiFactory api, Guid lessonId)
    {
        using var scope = api.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<JuniorHub.Infrastructure.Persistence.JuniorHubDbContext>();
        return await Task.FromResult(db.LessonQuestions.Where(q => q.LessonId == lessonId).OrderBy(q => q.SortOrder)
            .Select(q => q.CorrectOptionIndex).ToArray());
    }
}
