using System.Net;
using static JuniorHub.Tests.Api.TracksApiTests;

namespace JuniorHub.Tests.Api;

/// <summary>A new student starts with Find your track: the rest of the API opens once they have a track.</summary>
public sealed class TrackLockApiTests
{
    // The demo student is seeded without a track.
    private static readonly string[] Locked =
    [
        "/api/v1/mentors", "/api/v1/student/mentor", "/api/v1/interns/squad", "/api/v1/interns/tasks", "/api/v1/tracks/frontend",
        "/api/v1/tracks/frontend/lessons", "/api/v1/student/track/lessons", "/api/v1/student/achievements",
    ];

    private static readonly string[] Open = ["/api/v1/me", "/api/v1/hub", "/api/v1/tracks", "/api/v1/discovery/interviews/current"];

    [Fact]
    public async Task Without_a_track_only_find_your_track_is_open()
    {
        await using var factory = new ApiFactory();
        var client = factory.CreateApiClient();
        var token = await client.LoginForTokenAsync();

        foreach (var path in Locked)
        {
            var response = await client.GetAsync(path, token);
            Assert.True(response.StatusCode == HttpStatusCode.Forbidden, $"{path} answered {(int)response.StatusCode}");
            Assert.Equal("TRACK_REQUIRED", (await response.JsonAsync()).GetProperty("code").GetString());
        }
        foreach (var path in Open)
            Assert.True((await client.GetAsync(path, token)).IsSuccessStatusCode, path);

        var start = await client.StartAsync(token, startAgain: true);
        Assert.True(start.IsSuccessStatusCode);
    }

    [Fact]
    public async Task Visitors_see_the_mentors_but_a_student_without_a_track_does_not()
    {
        await using var factory = new ApiFactory();
        var client = factory.CreateApiClient();

        // The public mentor pages work without signing in (24 Oct 2026)...
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/v1/mentors")).StatusCode);
        var mentors = await (await client.GetAsync("/api/v1/mentors")).JsonAsync();
        var id = mentors[0].GetProperty("id").GetGuid();
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync($"/api/v1/mentors/{id}")).StatusCode);

        // ...but a signed-in student still finds their track first.
        var token = await client.LoginForTokenAsync();
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync($"/api/v1/mentors/{id}", token)).StatusCode);
    }

    [Fact]
    public async Task Choosing_a_track_opens_the_rest()
    {
        await using var factory = new ApiFactory();
        var client = factory.CreateApiClient();
        var token = await client.LoginForTokenAsync();

        (await SendAsync(client, HttpMethod.Put, "/api/v1/student/track", token, new { trackCode = "FRONTEND" })).EnsureSuccessStatusCode();

        foreach (var path in Locked)
            Assert.True((await client.GetAsync(path, token)).IsSuccessStatusCode, path);
    }

    [Fact]
    public async Task A_student_with_a_track_is_not_locked()
    {
        await using var factory = new ApiFactory();
        var client = factory.CreateApiClient();

        var response = await client.GetAsync("/api/v1/mentors", await client.LoginForTokenAsync("omar.khaled@juniorhub.demo"));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }
}
