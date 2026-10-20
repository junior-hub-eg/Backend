using System.Net;
using System.Text.Json;
using static JuniorHub.Tests.Api.TracksApiTests;

namespace JuniorHub.Tests.Api;

public sealed class MentorshipApiTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private const string Omar = "omar.khaled@juniorhub.demo";
    private readonly HttpClient _client = factory.CreateApiClient();

    private static async Task<JsonElement> OkAsync(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.JsonAsync();
    }

    private static string[] Names(JsonElement mentors) => mentors.EnumerateArray().Select(m => m.GetProperty("fullName").GetString()!).ToArray();

    [Fact]
    public async Task Mentors_are_filtered_by_the_track_in_focus_by_default()
    {
        // FR-MEN-01: Omar learns Frontend.
        var mentors = await OkAsync(await _client.GetAsync("/api/v1/mentors", await _client.LoginWithTrackAsync(Omar)));

        Assert.Equal(["Omar Fawzy", "Sara El-Masry"], Names(mentors).Order());
        var sara = mentors.EnumerateArray().Single(m => m.GetProperty("fullName").GetString() == "Sara El-Masry");
        Assert.Equal("FRONTEND", sara.GetProperty("trackCode").GetString());
        Assert.Equal(["JavaScript", "React", "CSS", "Accessibility"], sara.GetProperty("skills").EnumerateArray().Select(s => s.GetString()));
        Assert.True(sara.GetProperty("isMyMentor").GetBoolean());
    }

    [Fact]
    public async Task All_mentors_or_another_track_on_request()
    {
        var token = await _client.LoginWithTrackAsync(Omar);

        Assert.Equal(7, (await OkAsync(await _client.GetAsync("/api/v1/mentors?all=true", token))).GetArrayLength());
        Assert.Equal(["Nadia Hassan"], Names(await OkAsync(await _client.GetAsync("/api/v1/mentors?track=backend", token))));
    }

    [Fact]
    public async Task A_mentor_profile_counts_their_current_students()
    {
        // FR-MEN-02
        var token = await _client.LoginWithTrackAsync(Omar);
        var list = await OkAsync(await _client.GetAsync("/api/v1/mentors", token));
        var id = list.EnumerateArray().Single(m => m.GetProperty("fullName").GetString() == "Sara El-Masry").GetProperty("id").GetGuid();

        var sara = await OkAsync(await _client.GetAsync($"/api/v1/mentors/{id}", token));

        Assert.True(sara.GetProperty("currentStudents").GetInt32() >= 1);
        Assert.False(string.IsNullOrWhiteSpace(sara.GetProperty("bio").GetString()));

        var missing = await _client.GetAsync($"/api/v1/mentors/{Guid.NewGuid()}", token);
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
        Assert.Equal("MENTOR_NOT_FOUND", (await missing.JsonAsync()).GetProperty("code").GetString());
    }

    [Fact]
    public async Task The_current_mentor_and_history()
    {
        // FR-MEN-04
        var mine = await OkAsync(await _client.GetAsync("/api/v1/student/mentor", await _client.LoginWithTrackAsync(Omar)));

        Assert.Equal("Sara El-Masry", mine.GetProperty("current").GetProperty("mentor").GetProperty("fullName").GetString());
        Assert.Equal(1, mine.GetProperty("history").GetArrayLength());

        var none = await OkAsync(await _client.GetAsync("/api/v1/student/mentor", await _client.LoginWithTrackAsync()));
        Assert.Equal(JsonValueKind.Null, none.GetProperty("current").ValueKind);
    }

    [Fact]
    public async Task Choosing_a_mentor_closes_the_open_assignment_and_choosing_them_again_is_a_conflict()
    {
        // FR-MEN-03: own database because it changes the assignment.
        await using var own = new ApiFactory();
        var client = own.CreateApiClient();
        var token = await client.LoginWithTrackAsync(Omar);
        var list = await OkAsync(await client.GetAsync("/api/v1/mentors", token));
        var omarFawzy = list.EnumerateArray().Single(m => m.GetProperty("fullName").GetString() == "Omar Fawzy").GetProperty("id").GetGuid();

        var chosen = await OkAsync(await SendAsync(client, HttpMethod.Put, "/api/v1/student/mentor", token, new { mentorId = omarFawzy }));
        Assert.Equal("Omar Fawzy", chosen.GetProperty("current").GetProperty("mentor").GetProperty("fullName").GetString());
        var history = chosen.GetProperty("history").EnumerateArray().ToList();
        Assert.Equal(2, history.Count);
        Assert.Single(history, h => h.GetProperty("endedUtc").ValueKind == JsonValueKind.Null);

        var again = await SendAsync(client, HttpMethod.Put, "/api/v1/student/mentor", token, new { mentorId = omarFawzy });
        Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);
        Assert.Equal("ALREADY_YOUR_MENTOR", (await again.JsonAsync()).GetProperty("code").GetString());

        var hub = await OkAsync(await client.GetAsync("/api/v1/hub", token));
        Assert.Equal("Omar Fawzy", hub.GetProperty("mentorship").GetProperty("mentor").GetProperty("fullName").GetString());
    }

    [Fact]
    public async Task Choosing_an_unknown_mentor_is_not_found()
    {
        var response = await SendAsync(_client, HttpMethod.Put, "/api/v1/student/mentor", await _client.LoginWithTrackAsync(), new { mentorId = Guid.NewGuid() });

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }
}

/// <summary>Decision of 20 Oct 2026: choosing a track gives a student without a mentor one of that track's mentors.</summary>
public sealed class MentorAutoAssignApiTests
{
    [Fact]
    public async Task Choosing_a_track_assigns_a_mentor_of_that_track_once()
    {
        await using var factory = new ApiFactory();
        var client = factory.CreateApiClient();
        var token = await client.LoginForTokenAsync();

        var chosen = await (await SendAsync(client, HttpMethod.Put, "/api/v1/student/track", token, new { trackCode = "FRONTEND" })).JsonAsync();
        var assigned = chosen.GetProperty("assignedMentor");
        Assert.Equal("FRONTEND", assigned.GetProperty("trackCode").GetString());

        var mine = await (await client.GetAsync("/api/v1/student/mentor", token)).JsonAsync();
        Assert.Equal(assigned.GetProperty("id").GetGuid(), mine.GetProperty("current").GetProperty("mentor").GetProperty("id").GetGuid());

        // Another track later keeps the mentor: the student changes them on the mentor page if they want.
        var switched = await (await SendAsync(client, HttpMethod.Put, "/api/v1/student/track", token, new { trackCode = "BACKEND" })).JsonAsync();
        Assert.Equal(JsonValueKind.Null, switched.GetProperty("assignedMentor").ValueKind);
        var still = await (await client.GetAsync("/api/v1/student/mentor", token)).JsonAsync();
        Assert.Equal(assigned.GetProperty("id").GetGuid(), still.GetProperty("current").GetProperty("mentor").GetProperty("id").GetGuid());
    }

    [Fact]
    public async Task A_track_without_mentors_assigns_none()
    {
        await using var factory = new ApiFactory();
        var client = factory.CreateApiClient();
        var token = await client.LoginForTokenAsync();

        var chosen = await (await SendAsync(client, HttpMethod.Put, "/api/v1/student/track", token, new { trackCode = "GAMING" })).JsonAsync();

        Assert.Equal(JsonValueKind.Null, chosen.GetProperty("assignedMentor").ValueKind);
    }
}
