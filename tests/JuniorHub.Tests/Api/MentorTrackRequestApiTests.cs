using System.Net;
using System.Text.Json;
using static JuniorHub.Tests.Api.TracksApiTests;

namespace JuniorHub.Tests.Api;

/// <summary>Review notes of 25 Oct 2026: a mentor asks for another track; once the admin approves, they mentor in it too.</summary>
public sealed class MentorTrackRequestApiTests
{
    private const string Sara = "sara.elmasry@mentors.juniorhub.demo";

    private static async Task<JsonElement> OkAsync(HttpResponseMessage response)
    {
        Assert.True(response.IsSuccessStatusCode, $"{(int)response.StatusCode}: {await response.Content.ReadAsStringAsync()}");
        return await response.JsonAsync();
    }

    [Fact]
    public async Task An_approved_track_is_added_to_the_mentor()
    {
        await using var factory = new ApiFactory();
        var client = factory.CreateApiClient();
        var mentor = await client.LoginForTokenAsync(Sara);

        var me = await OkAsync(await client.GetAsync("/api/v1/monitor/me", mentor));
        Assert.Equal(["FRONTEND"], me.GetProperty("trackCodes").EnumerateArray().Select(t => t.GetString()));

        var own = await SendAsync(client, HttpMethod.Post, "/api/v1/monitor/track-requests", mentor, new { trackCode = "frontend" });
        Assert.Equal("ALREADY_YOUR_TRACK", (await own.JsonAsync()).GetProperty("code").GetString());
        var sent = await OkAsync(await SendAsync(client, HttpMethod.Post, "/api/v1/monitor/track-requests", mentor,
            new { trackCode = "uiux", note = "I design all my projects" }));
        Assert.Equal("Pending", sent.GetProperty("status").GetString());
        var twice = await SendAsync(client, HttpMethod.Post, "/api/v1/monitor/track-requests", mentor, new { trackCode = "UIUX" });
        Assert.Equal("REQUEST_ALREADY_PENDING", (await twice.JsonAsync()).GetProperty("code").GetString());

        var admin = await client.AdminTokenAsync();
        Assert.True((await OkAsync(await client.GetAsync("/api/v1/notifications/unread-count", admin))).GetProperty("count").GetInt32() > 0);
        var request = Assert.Single((await OkAsync(await client.GetAsync("/api/v1/admin/mentor-track-requests", admin))).EnumerateArray());
        Assert.Equal("Sara El-Masry", request.GetProperty("mentor").GetProperty("fullName").GetString());
        Assert.Equal("FRONTEND", request.GetProperty("currentTrackCode").GetString());
        Assert.Equal(HttpStatusCode.NoContent,
            (await SendAsync(client, HttpMethod.Post, $"/api/v1/admin/mentor-track-requests/{request.GetProperty("id").GetGuid()}/approve", admin)).StatusCode);

        me = await OkAsync(await client.GetAsync("/api/v1/monitor/me", mentor));
        Assert.Equal(["FRONTEND", "UIUX"], me.GetProperty("trackCodes").EnumerateArray().Select(t => t.GetString()));
        var mine = await OkAsync(await client.GetAsync("/api/v1/monitor/track-requests", mentor));
        Assert.Equal("Approved", Assert.Single(mine.EnumerateArray()).GetProperty("status").GetString());

        // A UI/UX student finds Sara among the UI/UX mentors, shown in that track, and can ask for her.
        var student = await client.LoginWithTrackAsync("omar.khaled@juniorhub.demo", "UIUX");
        var uiux = await OkAsync(await client.GetAsync("/api/v1/mentors?track=uiux", student));
        var sara = uiux.EnumerateArray().Single(m => m.GetProperty("fullName").GetString() == "Sara El-Masry");
        Assert.Equal("UIUX", sara.GetProperty("trackCode").GetString());
        // Starting UI/UX may already give Sara to him (the mentor with the fewest students); otherwise he can ask for her.
        if (!sara.GetProperty("isMyMentor").GetBoolean())
        {
            var chosen = await SendAsync(client, HttpMethod.Put, "/api/v1/student/mentor", student, new { mentorId = sara.GetProperty("id").GetGuid() });
            Assert.True(chosen.StatusCode == HttpStatusCode.OK, await chosen.Content.ReadAsStringAsync());
        }
    }

    [Fact]
    public async Task A_rejected_track_is_not_added()
    {
        await using var factory = new ApiFactory();
        var client = factory.CreateApiClient();
        var mentor = await client.LoginForTokenAsync(Sara);
        await OkAsync(await SendAsync(client, HttpMethod.Post, "/api/v1/monitor/track-requests", mentor, new { trackCode = "DATA" }));

        var admin = await client.AdminTokenAsync();
        var request = Assert.Single((await OkAsync(await client.GetAsync("/api/v1/admin/mentor-track-requests", admin))).EnumerateArray());
        await SendAsync(client, HttpMethod.Post, $"/api/v1/admin/mentor-track-requests/{request.GetProperty("id").GetGuid()}/reject", admin, new { reason = "Not now" });

        var me = await OkAsync(await client.GetAsync("/api/v1/monitor/me", mentor));
        Assert.Equal(["FRONTEND"], me.GetProperty("trackCodes").EnumerateArray().Select(t => t.GetString()));
        var mine = Assert.Single((await OkAsync(await client.GetAsync("/api/v1/monitor/track-requests", mentor))).EnumerateArray());
        Assert.Equal("Rejected", mine.GetProperty("status").GetString());
        Assert.Equal("Not now", mine.GetProperty("reason").GetString());
    }
}
