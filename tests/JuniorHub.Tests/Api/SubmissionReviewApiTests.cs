using System.Text.Json;

namespace JuniorHub.Tests.Api;

/// <summary>Review notes of 25 Oct 2026: the mentor reviews the squads' submissions; the admin sees each track's numbers.</summary>
public sealed class SubmissionReviewApiTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private readonly HttpClient _client = factory.CreateApiClient();

    private static async Task<JsonElement> OkAsync(HttpResponseMessage response)
    {
        Assert.True(response.IsSuccessStatusCode, $"{(int)response.StatusCode}: {await response.Content.ReadAsStringAsync()}");
        return await response.JsonAsync();
    }

    [Fact]
    public async Task The_monitor_sees_the_submissions_of_their_squads_and_the_admin_sees_them_by_track()
    {
        var admin = await _client.AdminTokenAsync();
        var squads = (await OkAsync(await _client.GetAsync("/api/v1/admin/squads", admin))).EnumerateArray().ToList();
        var reviewed = squads.First(s => s.GetProperty("status").GetString() == "Completed" && s.GetProperty("monitor").ValueKind == JsonValueKind.Object);
        var monitorId = reviewed.GetProperty("monitor").GetProperty("id").GetGuid();
        var email = (await OkAsync(await _client.GetAsync($"/api/v1/admin/mentors/{monitorId}", admin))).GetProperty("email").GetString()!;
        var mentor = await _client.LoginForTokenAsync(email);

        var mine = await OkAsync(await _client.GetAsync("/api/v1/monitor/submissions", mentor));
        var rows = mine.GetProperty("rows").EnumerateArray().ToList();
        Assert.Contains(rows, r => r.GetProperty("squadId").GetGuid() == reviewed.GetProperty("id").GetGuid() && r.GetProperty("status").GetString() == "Approved");
        Assert.Equal(rows.Count, mine.GetProperty("stats").GetProperty("total").GetInt32());
        Assert.All(rows, r => Assert.False(string.IsNullOrWhiteSpace(r.GetProperty("student").GetString())));

        var filtered = await OkAsync(await _client.GetAsync("/api/v1/monitor/submissions?status=Approved", mentor));
        Assert.All(filtered.GetProperty("rows").EnumerateArray(), r => Assert.Equal("Approved", r.GetProperty("status").GetString()));

        var byTrack = (await OkAsync(await _client.GetAsync("/api/v1/admin/submissions/by-track", admin))).EnumerateArray().ToList();
        Assert.Contains(byTrack, t => t.GetProperty("trackCode").GetString() == "FRONTEND");
        Assert.True(byTrack.Sum(t => t.GetProperty("approved").GetInt32()) > 0);
    }
}
