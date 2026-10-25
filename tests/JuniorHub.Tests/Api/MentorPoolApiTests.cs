using System.Net;
using static JuniorHub.Tests.Api.TracksApiTests;

namespace JuniorHub.Tests.Api;

/// <summary>Review notes of 25 Oct 2026: students without a mentor, seen by the admin and taken on by a mentor of their track.</summary>
public sealed class MentorPoolApiTests
{
    private const string Sara = "sara.elmasry@mentors.juniorhub.demo";

    [Fact]
    public async Task A_mentor_sees_the_students_of_their_track_without_a_mentor_and_takes_one_on()
    {
        await using var factory = new ApiFactory();
        var client = factory.CreateApiClient();
        // A student who starts Frontend while every Frontend mentor is inactive gets no mentor.
        var admin = await client.AdminTokenAsync();
        var mentors = (await (await client.GetAsync("/api/v1/admin/mentors", admin)).JsonAsync()).GetProperty("mentors").EnumerateArray()
            .Where(m => m.GetProperty("trackCode").GetString() == "FRONTEND").Select(m => m.GetProperty("id").GetGuid()).ToList();
        foreach (var id in mentors)
            (await SendAsync(client, HttpMethod.Patch, $"/api/v1/admin/mentors/{id}", admin, new { isActive = false })).EnsureSuccessStatusCode();
        var token = await client.LoginWithTrackAsync("omar.khaled@juniorhub.demo", "TESTING");
        (await SendAsync(client, HttpMethod.Put, "/api/v1/student/track", token, new { trackCode = "FRONTEND" })).EnsureSuccessStatusCode();
        foreach (var id in mentors)
            (await SendAsync(client, HttpMethod.Patch, $"/api/v1/admin/mentors/{id}", admin, new { isActive = true })).EnsureSuccessStatusCode();

        var all = await (await client.GetAsync("/api/v1/admin/students/without-mentor", admin)).JsonAsync();
        var waiting = all.EnumerateArray().Where(s => s.GetProperty("trackCode").GetString() == "FRONTEND").ToList();
        Assert.NotEmpty(waiting);
        Assert.All(all.EnumerateArray(), s => Assert.False(string.IsNullOrWhiteSpace(s.GetProperty("fullName").GetString())));

        var mentor = await client.LoginForTokenAsync(Sara);
        var mine = await (await client.GetAsync("/api/v1/monitor/unassigned-students?limit=2", mentor)).JsonAsync();
        Assert.InRange(mine.GetArrayLength(), 1, 2);
        Assert.All(mine.EnumerateArray(), s => Assert.Equal("FRONTEND", s.GetProperty("trackCode").GetString()));

        var studentId = waiting[0].GetProperty("studentId").GetGuid();
        var claimed = await SendAsync(client, HttpMethod.Post, $"/api/v1/monitor/unassigned-students/{studentId}/claim", mentor);
        Assert.Equal(HttpStatusCode.OK, claimed.StatusCode);
        var after = await (await client.GetAsync("/api/v1/admin/students/without-mentor", admin)).JsonAsync();
        Assert.DoesNotContain(after.EnumerateArray(), s => s.GetProperty("studentId").GetGuid() == studentId && s.GetProperty("trackCode").GetString() == "FRONTEND");

        var again = await SendAsync(client, HttpMethod.Post, $"/api/v1/monitor/unassigned-students/{studentId}/claim", mentor);
        Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);
        Assert.Equal("STUDENT_HAS_MENTOR", (await again.JsonAsync()).GetProperty("code").GetString());

        var stranger = await SendAsync(client, HttpMethod.Post, $"/api/v1/monitor/unassigned-students/{Guid.NewGuid()}/claim", mentor);
        Assert.Equal("STUDENT_NOT_IN_YOUR_TRACK", (await stranger.JsonAsync()).GetProperty("code").GetString());
    }
}
