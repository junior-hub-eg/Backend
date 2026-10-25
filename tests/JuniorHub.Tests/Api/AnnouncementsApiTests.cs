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
}
