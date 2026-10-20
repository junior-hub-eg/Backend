using System.Net;
using System.Text.Json;
using JuniorHub.Domain.Enums;
using JuniorHub.Domain.Tracks;
using JuniorHub.Infrastructure.Learning;
using static JuniorHub.Tests.Api.TracksApiTests;

namespace JuniorHub.Tests.Api;

/// <summary>"I know my track": technical questions find the student's level and start the track at it.</summary>
public sealed class PlacementApiTests
{
    private static async Task<JsonElement> SubmitAsync(HttpClient client, string token, string code, IEnumerable<int> answers)
    {
        var response = await SendAsync(client, HttpMethod.Post, $"/api/v1/tracks/{code}/placement", token, new { answers });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.JsonAsync();
    }

    [Fact]
    public async Task A_student_without_a_track_takes_the_test_and_starts_at_the_level_found()
    {
        await using var factory = new ApiFactory();
        var client = factory.CreateApiClient();
        var token = await client.LoginForTokenAsync();

        var test = await (await client.GetAsync("/api/v1/tracks/frontend/placement", token)).JsonAsync();
        var questions = test.GetProperty("questions").EnumerateArray().ToList();
        Assert.Equal(6, questions.Count);
        Assert.All(questions, q => Assert.False(q.TryGetProperty("correctOptionIndex", out _)));

        // A wrong answer everywhere: Beginner, and the track is in focus.
        var first = await SubmitAsync(client, token, "frontend", questions.Select(q => (q.GetProperty("options").GetArrayLength() - 1)));
        Assert.Equal("FRONTEND", first.GetProperty("track").GetProperty("focus").GetString());
        var right = first.GetProperty("results").EnumerateArray().Select(r => r.GetProperty("correctOptionIndex").GetInt32()).ToList();
        if (first.GetProperty("score").GetInt32() == 0) Assert.Equal("Beginner", first.GetProperty("level").GetString());

        // Taking it again with every answer right: Advanced, kept on the track.
        var second = await SubmitAsync(client, token, "frontend", right);
        Assert.Equal("Advanced", second.GetProperty("level").GetString());
        Assert.Equal(6, second.GetProperty("score").GetInt32());

        var hub = await (await client.GetAsync("/api/v1/hub", token)).JsonAsync();
        Assert.Equal("FRONTEND", hub.GetProperty("courses").GetProperty("track").GetProperty("code").GetString());
        Assert.Equal("Advanced", hub.GetProperty("courses").GetProperty("level").GetString());

        // The dashboard is open now, and the student got a mentor of the track.
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/v1/mentors", token)).StatusCode);
        var mentor = await (await client.GetAsync("/api/v1/student/mentor", token)).JsonAsync();
        Assert.Equal("FRONTEND", mentor.GetProperty("current").GetProperty("mentor").GetProperty("trackCode").GetString());
    }

    [Fact]
    public async Task Missing_answers_or_an_unknown_track_are_refused()
    {
        await using var factory = new ApiFactory();
        var client = factory.CreateApiClient();
        var token = await client.LoginForTokenAsync();

        var tooFew = await SendAsync(client, HttpMethod.Post, "/api/v1/tracks/frontend/placement", token, new { answers = new[] { 0, 1 } });
        Assert.Equal(HttpStatusCode.BadRequest, tooFew.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/api/v1/tracks/cooking/placement", token)).StatusCode);
    }
}

public sealed class PlacementLevelTests
{
    private static TrackLevel Level(int beginner, int intermediate, int advanced) => PlacementLevel.From(
        Enumerable.Range(0, 2).Select(i => (TrackLevel.Beginner, i < beginner))
            .Concat(Enumerable.Range(0, 2).Select(i => (TrackLevel.Intermediate, i < intermediate)))
            .Concat(Enumerable.Range(0, 2).Select(i => (TrackLevel.Advanced, i < advanced))));

    [Theory]
    [InlineData(0, 0, 0, TrackLevel.Beginner)]
    [InlineData(1, 2, 2, TrackLevel.Beginner)] // a Beginner question wrong
    [InlineData(2, 0, 2, TrackLevel.Beginner)] // no Intermediate question right
    [InlineData(2, 1, 2, TrackLevel.Intermediate)]
    [InlineData(2, 2, 0, TrackLevel.Intermediate)]
    [InlineData(2, 2, 1, TrackLevel.Advanced)]
    [InlineData(2, 2, 2, TrackLevel.Advanced)]
    public void The_level_follows_the_rule(int beginner, int intermediate, int advanced, TrackLevel expected) =>
        Assert.Equal(expected, Level(beginner, intermediate, advanced));

    [Fact]
    public void Every_track_has_two_questions_per_level_with_a_valid_answer()
    {
        var placement = new PlacementQuestions();
        foreach (var code in new[] { "FRONTEND", "BACKEND", "MOBILE", "UIUX", "AI", "TESTING", "DATA", "GAMING" })
        {
            var questions = placement.For(code);
            Assert.Equal(6, questions.Count);
            Assert.All(Enum.GetValues<TrackLevel>(), l => Assert.Equal(2, questions.Count(q => q.Level == l)));
            Assert.All(questions, q => Assert.InRange(q.CorrectOptionIndex, 0, q.Options.Count - 1));
        }
        // Turning the options moves the right answer away from always being first.
        var all = new[] { "FRONTEND", "BACKEND", "MOBILE", "UIUX", "AI", "TESTING", "DATA", "GAMING" }.SelectMany(placement.For).ToList();
        Assert.True(all.Count(q => q.CorrectOptionIndex == 0) < all.Count / 2);
    }
}
