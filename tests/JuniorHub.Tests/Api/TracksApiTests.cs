using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace JuniorHub.Tests.Api;

public sealed class TracksApiTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private readonly HttpClient _client = factory.CreateApiClient();

    internal static async Task<HttpResponseMessage> SendAsync(HttpClient client, HttpMethod method, string path, string token, object? body = null)
    {
        var request = new HttpRequestMessage(method, path) { Content = body is null ? null : JsonContent.Create(body) };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return await client.SendAsync(request);
    }

    private static async Task<JsonElement> OkAsync(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.JsonAsync();
    }

    [Fact]
    public async Task All_eight_tracks_are_listed_in_order_with_video_counts()
    {
        // FR-TRK-01
        var tracks = await OkAsync(await _client.GetAsync("/api/v1/tracks", await _client.LoginWithTrackAsync()));

        var list = tracks.EnumerateArray().ToList();
        Assert.Equal(["MOBILE", "FRONTEND", "BACKEND", "UIUX", "AI", "TESTING", "DATA", "GAMING"], list.Select(t => t.GetProperty("code").GetString()));
        var frontend = list[1];
        Assert.Equal(2, frontend.GetProperty("videoCount").GetInt32());
        Assert.True(frontend.GetProperty("hasLessons").GetBoolean());
        // The demo student has no interview and no track yet.
        Assert.Equal(JsonValueKind.Null, frontend.GetProperty("recommendation").ValueKind);
        Assert.False(frontend.GetProperty("isLearning").GetBoolean());
    }

    [Fact]
    public async Task A_student_with_an_interview_sees_rank_and_match_on_their_tracks()
    {
        var tracks = await OkAsync(await _client.GetAsync("/api/v1/tracks", await _client.LoginWithTrackAsync("omar.khaled@juniorhub.demo")));

        var recommended = tracks.EnumerateArray().Where(t => t.GetProperty("recommendation").ValueKind != JsonValueKind.Null).ToList();
        Assert.Equal([1, 2, 3], recommended.Select(t => t.GetProperty("recommendation").GetProperty("rank").GetInt32()).Order());
        var frontend = tracks.EnumerateArray().Single(t => t.GetProperty("code").GetString() == "FRONTEND");
        Assert.True(frontend.GetProperty("isLearning").GetBoolean());
        Assert.True(frontend.GetProperty("isFocus").GetBoolean());
    }

    [Fact]
    public async Task A_track_has_its_videos_and_a_locked_quiz_without_answers()
    {
        // FR-TRK-02
        var track = await OkAsync(await _client.GetAsync("/api/v1/tracks/frontend", await _client.LoginWithTrackAsync()));

        Assert.Equal("Frontend", track.GetProperty("name").GetString());
        Assert.Equal(2, track.GetProperty("videos").GetArrayLength());
        Assert.All(track.GetProperty("videos").EnumerateArray(), v => Assert.Equal(0, v.GetProperty("watchedPercent").GetInt32()));

        var quiz = track.GetProperty("quiz");
        Assert.False(quiz.GetProperty("unlocked").GetBoolean());
        Assert.Equal(3, quiz.GetProperty("questions").GetArrayLength());
        Assert.All(quiz.GetProperty("questions").EnumerateArray(), q => Assert.False(q.TryGetProperty("correctOptionIndex", out _)));
    }

    [Fact]
    public async Task An_unknown_track_is_not_found()
    {
        var response = await _client.GetAsync("/api/v1/tracks/cooking", await _client.LoginWithTrackAsync());

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("TRACK_NOT_FOUND", (await response.JsonAsync()).GetProperty("code").GetString());
    }

    [Fact]
    public async Task Watching_a_video_to_90_percent_completes_it_unlocks_the_quiz_and_awards_xp_once()
    {
        // FR-TRK-03, FR-TRK-04: own database because it changes progress.
        await using var own = new ApiFactory();
        var client = own.CreateApiClient();
        var token = await client.LoginWithTrackAsync();
        var track = await OkAsync(await client.GetAsync("/api/v1/tracks/FRONTEND", token));
        var videoId = track.GetProperty("videos")[0].GetProperty("id").GetGuid();
        var path = $"/api/v1/tracks/FRONTEND/videos/{videoId}/progress";

        var half = await OkAsync(await SendAsync(client, HttpMethod.Put, path, token, new { percent = 50 }));
        Assert.False(half.GetProperty("completed").GetBoolean());
        Assert.Equal(0, half.GetProperty("xpAwarded").GetInt32());

        var done = await OkAsync(await SendAsync(client, HttpMethod.Put, path, token, new { percent = 95 }));
        Assert.True(done.GetProperty("completed").GetBoolean());
        Assert.Equal(5, done.GetProperty("xpAwarded").GetInt32());

        // Lower progress never goes back, and no second award.
        var again = await OkAsync(await SendAsync(client, HttpMethod.Put, path, token, new { percent = 30 }));
        Assert.Equal(95, again.GetProperty("watchedPercent").GetInt32());
        Assert.Equal(0, again.GetProperty("xpAwarded").GetInt32());

        var unlocked = await OkAsync(await client.GetAsync("/api/v1/tracks/FRONTEND", token));
        Assert.True(unlocked.GetProperty("quiz").GetProperty("unlocked").GetBoolean());

        var hub = await OkAsync(await client.GetAsync("/api/v1/hub", token));
        Assert.Equal(45, hub.GetProperty("totalXp").GetInt32());
    }

    [Fact]
    public async Task The_quiz_is_locked_until_a_video_is_completed()
    {
        var response = await SendAsync(_client, HttpMethod.Post, "/api/v1/tracks/FRONTEND/quiz-attempts", await _client.LoginWithTrackAsync(),
            new { answers = new[] { 0, 1, 2 } });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("QUIZ_LOCKED", (await response.JsonAsync()).GetProperty("code").GetString());
    }

    [Fact]
    public async Task Passing_the_quiz_awards_xp_on_the_first_pass_and_returns_the_answers()
    {
        await using var own = new ApiFactory();
        var client = own.CreateApiClient();
        var token = await client.LoginWithTrackAsync();
        var track = await OkAsync(await client.GetAsync("/api/v1/tracks/FRONTEND", token));
        var videoId = track.GetProperty("videos")[0].GetProperty("id").GetGuid();
        await OkAsync(await SendAsync(client, HttpMethod.Put, $"/api/v1/tracks/FRONTEND/videos/{videoId}/progress", token, new { percent = 100 }));

        // Seeded answers: 0, 1, 2. Two of three is a pass.
        var pass = await OkAsync(await SendAsync(client, HttpMethod.Post, "/api/v1/tracks/FRONTEND/quiz-attempts", token, new { answers = new[] { 0, 1, 0 } }));
        Assert.Equal(2, pass.GetProperty("score").GetInt32());
        Assert.True(pass.GetProperty("passed").GetBoolean());
        Assert.Equal(10, pass.GetProperty("xpAwarded").GetInt32());
        var results = pass.GetProperty("results").EnumerateArray().ToList();
        Assert.Equal([true, true, false], results.Select(r => r.GetProperty("correct").GetBoolean()));
        Assert.Equal(2, results[2].GetProperty("correctOptionIndex").GetInt32());
        Assert.False(string.IsNullOrWhiteSpace(results[2].GetProperty("explanation").GetString()));

        var second = await OkAsync(await SendAsync(client, HttpMethod.Post, "/api/v1/tracks/FRONTEND/quiz-attempts", token, new { answers = new[] { 0, 1, 2 } }));
        Assert.Equal(3, second.GetProperty("score").GetInt32());
        Assert.Equal(0, second.GetProperty("xpAwarded").GetInt32());
    }

    [Fact]
    public async Task The_quiz_needs_one_answer_per_question()
    {
        var response = await SendAsync(_client, HttpMethod.Post, "/api/v1/tracks/FRONTEND/quiz-attempts", await _client.LoginWithTrackAsync("omar.khaled@juniorhub.demo"),
            new { answers = new[] { 0 } });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("QUIZ_ANSWERS_INVALID", (await response.JsonAsync()).GetProperty("code").GetString());
    }

    [Fact]
    public async Task Choosing_tracks_sets_the_focus_and_keeps_learning_the_others()
    {
        // FR-TRK-05 with several tracks at once (decision of 16 Oct 2026).
        await using var own = new ApiFactory();
        var client = own.CreateApiClient();
        var token = await client.LoginForTokenAsync();

        var first = await OkAsync(await SendAsync(client, HttpMethod.Put, "/api/v1/student/track", token, new { trackCode = "FRONTEND" }));
        Assert.Equal("FRONTEND", first.GetProperty("focus").GetString());
        Assert.True(first.GetProperty("changed").GetBoolean());
        Assert.Equal("Beginner", first.GetProperty("level").GetString());

        // Again: nothing changes.
        Assert.False((await OkAsync(await SendAsync(client, HttpMethod.Put, "/api/v1/student/track", token, new { trackCode = "FRONTEND" })))
            .GetProperty("changed").GetBoolean());

        // A new track while learning one is a request the admin decides on (26 Oct 2026): nothing changes until then.
        var asked = await OkAsync(await SendAsync(client, HttpMethod.Put, "/api/v1/student/track", token, new { trackCode = "uiux" }));
        Assert.Equal("FRONTEND", asked.GetProperty("focus").GetString());
        Assert.Equal("UIUX", asked.GetProperty("requestedTrack").GetString());
        Assert.Equal(["FRONTEND"], asked.GetProperty("learning").EnumerateArray().Select(t => t.GetString()));
        Assert.True((await OkAsync(await client.GetAsync("/api/v1/tracks/uiux", token))).GetProperty("changeRequested").GetBoolean());

        var admin = await client.AdminTokenAsync();
        var requests = await OkAsync(await client.GetAsync("/api/v1/admin/track-change-requests", admin));
        var request = requests.EnumerateArray().Single(r => r.GetProperty("requestedTrack").GetProperty("code").GetString() == "UIUX");
        Assert.Equal("FRONTEND", request.GetProperty("currentTrack").GetProperty("code").GetString());
        Assert.Equal(HttpStatusCode.NoContent,
            (await SendAsync(client, HttpMethod.Post, $"/api/v1/admin/track-change-requests/{request.GetProperty("id").GetGuid()}/approve", admin, new { })).StatusCode);

        var hub = await OkAsync(await client.GetAsync("/api/v1/hub", token));
        Assert.Equal("UIUX", hub.GetProperty("courses").GetProperty("track").GetProperty("code").GetString());
        Assert.Equal(2, hub.GetProperty("courses").GetProperty("trackCount").GetInt32());
        Assert.Contains((await OkAsync(await client.GetAsync("/api/v1/notifications", token))).EnumerateArray(),
            n => n.GetProperty("type").GetString() == "TrackChangeApproved");

        // Moving between the tracks they learn needs no request.
        var back = await OkAsync(await SendAsync(client, HttpMethod.Put, "/api/v1/student/track", token, new { trackCode = "FRONTEND" }));
        Assert.Equal("FRONTEND", back.GetProperty("focus").GetString());
        Assert.Equal(JsonValueKind.Null, back.GetProperty("requestedTrack").ValueKind);
    }

    [Fact]
    public async Task The_admin_rejects_a_track_change_and_the_student_keeps_their_track()
    {
        await using var own = new ApiFactory();
        var client = own.CreateApiClient();
        var token = await client.LoginForTokenAsync();
        await OkAsync(await SendAsync(client, HttpMethod.Put, "/api/v1/student/track", token, new { trackCode = "FRONTEND" }));
        await OkAsync(await SendAsync(client, HttpMethod.Put, "/api/v1/student/track", token, new { trackCode = "UIUX" }));
        // A newer request replaces the one before.
        await OkAsync(await SendAsync(client, HttpMethod.Put, "/api/v1/student/track", token, new { trackCode = "BACKEND" }));

        var admin = await client.AdminTokenAsync();
        var mine = (await OkAsync(await client.GetAsync("/api/v1/admin/track-change-requests", admin))).EnumerateArray()
            .Where(r => r.GetProperty("currentTrack").GetProperty("code").GetString() == "FRONTEND"
                && r.GetProperty("requestedTrack").GetProperty("code").GetString() is "UIUX" or "BACKEND").ToList();
        var request = Assert.Single(mine);
        Assert.Equal("BACKEND", request.GetProperty("requestedTrack").GetProperty("code").GetString());

        Assert.Equal(HttpStatusCode.NoContent, (await SendAsync(client, HttpMethod.Post,
            $"/api/v1/admin/track-change-requests/{request.GetProperty("id").GetGuid()}/reject", admin, new { reason = "Finish HTML first." })).StatusCode);
        var hub = await OkAsync(await client.GetAsync("/api/v1/hub", token));
        Assert.Equal("FRONTEND", hub.GetProperty("courses").GetProperty("track").GetProperty("code").GetString());
        Assert.False((await OkAsync(await client.GetAsync("/api/v1/tracks/backend", token))).GetProperty("changeRequested").GetBoolean());
    }

    [Fact]
    public async Task Choosing_an_unknown_track_is_not_found()
    {
        var response = await SendAsync(_client, HttpMethod.Put, "/api/v1/student/track", await _client.LoginWithTrackAsync(), new { trackCode = "COOKING" });

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }
}
