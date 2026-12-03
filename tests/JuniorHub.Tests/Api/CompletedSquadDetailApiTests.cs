using System.Net;
using System.Text.Json;
using static JuniorHub.Tests.Api.TracksApiTests;

namespace JuniorHub.Tests.Api;

/// <summary>
/// 3 Dec 2026: a finished project keeps showing everything for the mentor and the admin: the members who did it (once
/// each, with their last role), their tasks and the leaderboard. A student who left before the end is not listed.
/// </summary>
public sealed class CompletedSquadDetailApiTests
{
    [Fact]
    public async Task A_completed_squad_shows_the_members_who_did_the_project()
    {
        await using var factory = new ApiFactory();
        var client = factory.CreateApiClient();
        var student = await client.LoginWithTrackAsync(trackCode: "FRONTEND");
        var (squadId, me, monitorId) = await InternTaskFlow.SquadAsync(client, student);
        var monitor = await InternTaskFlow.MonitorTokenAsync(factory, client, monitorId);
        var admin = await client.AdminTokenAsync();
        var mates = (await (await client.GetAsync("/api/v1/interns/squad", student)).JsonAsync()).GetProperty("members").EnumerateArray()
            .Where(m => !m.GetProperty("isMe").GetBoolean()).Select(m => m.GetProperty("studentId").GetGuid()).ToList();
        var switcher = mates[0];
        var otherSquad = (await (await client.GetAsync("/api/v1/admin/squads", admin)).JsonAsync()).EnumerateArray()
            .Select(x => x.GetProperty("id").GetGuid()).First(id => id != squadId);
        var leaver = (await (await client.GetAsync($"/api/v1/admin/squads/{otherSquad}/full", admin)).JsonAsync())
            .GetProperty("members").EnumerateArray().First().GetProperty("studentId").GetGuid();
        (await SendAsync(client, HttpMethod.Put, $"/api/v1/admin/students/{leaver}/move-squad", admin, new { squadId, role = "Backend" })).EnsureSuccessStatusCode();
        (await SendAsync(client, HttpMethod.Put, $"/api/v1/admin/students/{leaver}/move-squad", admin, new { squadId = (Guid?)null })).EnsureSuccessStatusCode();
        (await SendAsync(client, HttpMethod.Put, $"/api/v1/admin/students/{switcher}/move-squad", admin, new { squadId = (Guid?)null })).EnsureSuccessStatusCode();
        (await SendAsync(client, HttpMethod.Put, $"/api/v1/admin/students/{switcher}/move-squad", admin, new { squadId, role = "Testing" })).EnsureSuccessStatusCode();
        var before = (await (await client.GetAsync($"/api/v1/admin/squads/{squadId}/full", admin)).JsonAsync()).GetProperty("members")
            .EnumerateArray().Select(m => m.GetProperty("studentId").GetGuid()).OrderBy(x => x).ToList();

        (await SendAsync(client, HttpMethod.Post, $"/api/v1/admin/squads/{squadId}/finish", admin)).EnsureSuccessStatusCode();
        (await SendAsync(client, HttpMethod.Post, $"/api/v1/admin/squads/{squadId}/review", admin,
            new { decision = "Approved", feedback = "Well done." })).EnsureSuccessStatusCode();

        // The mentor's page opens, with each member once.
        var detail = await client.GetAsync($"/api/v1/monitor/squads/{squadId}/detail", monitor);
        Assert.True(detail.StatusCode == HttpStatusCode.OK, await detail.Content.ReadAsStringAsync());
        var mentorMembers = (await detail.JsonAsync()).GetProperty("members").EnumerateArray().Select(m => m.GetProperty("studentId").GetGuid()).ToList();
        Assert.Equal(before, mentorMembers.OrderBy(x => x).ToList());
        var listed = (await (await client.GetAsync("/api/v1/monitor/squads", monitor)).JsonAsync()).EnumerateArray()
            .Single(s => s.GetProperty("squadId").GetGuid() == squadId);
        Assert.Equal("Completed", listed.GetProperty("status").GetString());

        // The admin sees the same members, with the switcher's last role, and their tasks keep their names.
        var full = await (await client.GetAsync($"/api/v1/admin/squads/{squadId}/full", admin)).JsonAsync();
        var members = full.GetProperty("members").EnumerateArray().ToList();
        Assert.Equal(before, members.Select(m => m.GetProperty("studentId").GetGuid()).OrderBy(x => x).ToList());
        Assert.DoesNotContain(members, m => m.GetProperty("studentId").GetGuid() == leaver);
        Assert.Equal("Testing", members.Single(m => m.GetProperty("studentId").GetGuid() == switcher).GetProperty("role").GetString());
        Assert.Contains(members, m => m.GetProperty("studentId").GetGuid() == me);
        Assert.Contains(full.GetProperty("tasks").EnumerateArray(),
            t => t.TryGetProperty("assigneeName", out var n) && n.ValueKind == JsonValueKind.String);
    }
}
