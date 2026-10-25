using System.Net;
using System.Text.Json;
using static JuniorHub.Tests.Api.TracksApiTests;

namespace JuniorHub.Tests.Api;

/// <summary>Review notes of 25 Oct 2026: the admin adds an announcement and a student finds it.</summary>
public sealed class AnnouncementsApiTests
{
    private static async Task<JsonElement> OkAsync(HttpResponseMessage response)
    {
        Assert.True(response.IsSuccessStatusCode, $"{(int)response.StatusCode}: {await response.Content.ReadAsStringAsync()}");
        return await response.JsonAsync();
    }

    private static List<string> Titles(JsonElement list) => list.EnumerateArray().Select(a => a.GetProperty("title").GetString()!).ToList();

    [Fact]
    public async Task Each_role_sees_the_announcements_meant_for_it()
    {
        await using var factory = new ApiFactory();
        var client = factory.CreateApiClient();
        var admin = await client.AdminTokenAsync();

        async Task<JsonElement> Add(object body) =>
            await OkAsync(await SendAsync(client, HttpMethod.Post, "/api/v1/admin/announcements", admin, body));
        await Add(new { title = "Welcome week", body = "Say hello!", audience = "Everyone" });
        await Add(new { title = "Frontend workshop", body = "Saturday at 5", audience = "Students", trackCode = "FRONTEND" });
        await Add(new { title = "Gaming jam", body = "Make a game", audience = "Students", trackCode = "GAMING" });
        var pinned = await Add(new { title = "Mentor meeting", body = "Sunday", audience = "Mentors", isPinned = true });
        await Add(new { title = "Old news", body = "Gone", audience = "Everyone", expiresUtc = DateTime.UtcNow.AddDays(-1) });

        var invalid = await SendAsync(client, HttpMethod.Post, "/api/v1/admin/announcements", admin, new { title = "x", body = "y", audience = "Mentors", trackCode = "FRONTEND" });
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);

        var student = await client.LoginWithTrackAsync("omar.khaled@juniorhub.demo", "FRONTEND");
        var seen = Titles(await OkAsync(await client.GetAsync("/api/v1/announcements", student)));
        Assert.Contains("Welcome week", seen);
        Assert.Contains("Frontend workshop", seen);
        Assert.DoesNotContain("Gaming jam", seen);
        Assert.DoesNotContain("Mentor meeting", seen);
        Assert.DoesNotContain("Old news", seen);

        var mentor = await client.LoginForTokenAsync("sara.elmasry@mentors.juniorhub.demo");
        var mentorSees = Titles(await OkAsync(await client.GetAsync("/api/v1/announcements", mentor)));
        Assert.Equal("Mentor meeting", mentorSees[0]); // pinned first
        Assert.DoesNotContain("Frontend workshop", mentorSees);

        // The admin edits and deletes.
        var id = pinned.GetProperty("id").GetGuid();
        var edited = await OkAsync(await SendAsync(client, HttpMethod.Put, $"/api/v1/admin/announcements/{id}", admin,
            new { title = "Mentor meeting moved", body = "Monday", audience = "Mentors" }));
        Assert.False(edited.GetProperty("isPinned").GetBoolean());
        Assert.Equal(HttpStatusCode.NoContent, (await SendAsync(client, HttpMethod.Delete, $"/api/v1/admin/announcements/{id}", admin)).StatusCode);
        Assert.Equal(5 - 1, (await OkAsync(await client.GetAsync("/api/v1/admin/announcements", admin))).GetArrayLength());
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/v1/admin/announcements", student)).StatusCode);
    }

    [Fact]
    public async Task Drafts_and_scheduled_announcements_wait_and_the_admin_sees_their_reach()
    {
        await using var factory = new ApiFactory();
        var client = factory.CreateApiClient();
        var admin = await client.AdminTokenAsync();

        async Task<JsonElement> Add(object body) =>
            await OkAsync(await SendAsync(client, HttpMethod.Post, "/api/v1/admin/announcements", admin, body));
        var draft = await Add(new { title = "Draft notes", body = "Not yet", audience = "Students", isDraft = true });
        var later = await Add(new { title = "Next week", body = "Soon", audience = "Everyone", publishAtUtc = DateTime.UtcNow.AddDays(3) });
        await Add(new { title = "Right now", body = "Hi", audience = "Students", publishAtUtc = DateTime.UtcNow.AddMinutes(-5) });
        await Add(new { title = "Frontend only", body = "Hi", audience = "Students", trackCode = "FRONTEND" });
        Assert.True(draft.GetProperty("isDraft").GetBoolean());
        Assert.NotEqual(JsonValueKind.Null, later.GetProperty("publishAtUtc").ValueKind);

        var bad = await SendAsync(client, HttpMethod.Post, "/api/v1/admin/announcements", admin,
            new { title = "x", body = "y", audience = "Everyone", publishAtUtc = DateTime.UtcNow.AddDays(3), expiresUtc = DateTime.UtcNow.AddDays(1) });
        Assert.Equal(HttpStatusCode.BadRequest, bad.StatusCode);

        var student = await client.LoginWithTrackAsync("omar.khaled@juniorhub.demo", "FRONTEND");
        var seen = Titles(await OkAsync(await client.GetAsync("/api/v1/announcements", student)));
        Assert.Contains("Right now", seen);
        Assert.DoesNotContain("Draft notes", seen);
        Assert.DoesNotContain("Next week", seen);

        var all = (await OkAsync(await client.GetAsync("/api/v1/admin/announcements", admin))).EnumerateArray().ToList();
        int Reach(string title) => all.Single(a => a.GetProperty("title").GetString() == title).GetProperty("reach").GetInt32();
        Assert.True(Reach("Right now") > 0);
        Assert.True(Reach("Next week") > Reach("Right now")); // everyone is more than the students
        Assert.InRange(Reach("Frontend only"), 1, Reach("Right now"));

        // Publishing the draft shows it.
        await OkAsync(await SendAsync(client, HttpMethod.Put, $"/api/v1/admin/announcements/{draft.GetProperty("id").GetGuid()}", admin,
            new { title = "Draft notes", body = "Now", audience = "Students", isDraft = false }));
        Assert.Contains("Draft notes", Titles(await OkAsync(await client.GetAsync("/api/v1/announcements", student))));
    }
}
