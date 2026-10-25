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

        Assert.Equal(16, (await OkAsync(await _client.GetAsync("/api/v1/mentors?all=true", token))).GetArrayLength());
        Assert.Equal(["Ahmed Fathy", "Nadia Hassan"], Names(await OkAsync(await _client.GetAsync("/api/v1/mentors?track=backend", token))).Order());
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

        // The demo student chose Testing for these tests, so they got its mentor.
        var tester = await OkAsync(await _client.GetAsync("/api/v1/student/mentor", await _client.LoginWithTrackAsync()));
        Assert.Equal("TESTING", tester.GetProperty("current").GetProperty("mentor").GetProperty("trackCode").GetString());
    }

    [Fact]
    public async Task Changing_the_mentor_is_a_request_the_admin_approves()
    {
        // Review notes of 25 Oct 2026: the student does not change the mentor alone; the admin accepts the request.
        await using var own = new ApiFactory();
        var client = own.CreateApiClient();
        var token = await client.LoginWithTrackAsync(Omar);
        var list = await OkAsync(await client.GetAsync("/api/v1/mentors", token));
        var omarFawzy = list.EnumerateArray().Single(m => m.GetProperty("fullName").GetString() == "Omar Fawzy").GetProperty("id").GetGuid();

        var requested = await OkAsync(await SendAsync(client, HttpMethod.Put, "/api/v1/student/mentor", token, new { mentorId = omarFawzy }));
        Assert.Equal("Sara El-Masry", requested.GetProperty("current").GetProperty("mentor").GetProperty("fullName").GetString());
        var pending = Assert.Single(requested.GetProperty("pendingRequests").EnumerateArray());
        Assert.Equal("Omar Fawzy", pending.GetProperty("requestedMentor").GetProperty("fullName").GetString());

        // The admin sees it with both mentors and accepts it.
        var admin = await client.AdminTokenAsync();
        var requests = await OkAsync(await client.GetAsync("/api/v1/admin/mentor-requests", admin));
        var request = Assert.Single(requests.EnumerateArray());
        Assert.Equal("Sara El-Masry", request.GetProperty("currentMentor").GetProperty("fullName").GetString());
        Assert.Equal("Omar Fawzy", request.GetProperty("requestedMentor").GetProperty("fullName").GetString());
        Assert.Equal("Omar Khaled", request.GetProperty("student").GetProperty("fullName").GetString());
        var approve = await SendAsync(client, HttpMethod.Post, $"/api/v1/admin/mentor-requests/{request.GetProperty("id").GetGuid()}/approve", admin);
        Assert.Equal(HttpStatusCode.NoContent, approve.StatusCode);
        Assert.Equal(0, (await OkAsync(await client.GetAsync("/api/v1/admin/mentor-requests", admin))).GetArrayLength());

        var mine = await OkAsync(await client.GetAsync("/api/v1/student/mentor", token));
        Assert.Equal("Omar Fawzy", mine.GetProperty("current").GetProperty("mentor").GetProperty("fullName").GetString());
        Assert.Equal(0, mine.GetProperty("pendingRequests").GetArrayLength());
        var history = mine.GetProperty("history").EnumerateArray().ToList();
        Assert.Equal(2, history.Count);
        Assert.Single(history, h => h.GetProperty("endedUtc").ValueKind == JsonValueKind.Null);

        var again = await SendAsync(client, HttpMethod.Put, "/api/v1/student/mentor", token, new { mentorId = omarFawzy });
        Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);
        Assert.Equal("ALREADY_YOUR_MENTOR", (await again.JsonAsync()).GetProperty("code").GetString());

        var hub = await OkAsync(await client.GetAsync("/api/v1/hub", token));
        Assert.Equal("Omar Fawzy", hub.GetProperty("mentorship").GetProperty("mentor").GetProperty("fullName").GetString());
    }

    [Fact]
    public async Task A_rejected_request_keeps_the_mentor_and_a_new_request_replaces_the_pending_one()
    {
        await using var own = new ApiFactory();
        var client = own.CreateApiClient();
        var token = await client.LoginWithTrackAsync(Omar);
        var list = await OkAsync(await client.GetAsync("/api/v1/mentors?all=true", token));
        var omarFawzy = list.EnumerateArray().Single(m => m.GetProperty("fullName").GetString() == "Omar Fawzy").GetProperty("id").GetGuid();

        await OkAsync(await SendAsync(client, HttpMethod.Put, "/api/v1/student/mentor", token, new { mentorId = omarFawzy }));
        var second = await OkAsync(await SendAsync(client, HttpMethod.Put, "/api/v1/student/mentor", token, new { mentorId = omarFawzy }));
        Assert.Single(second.GetProperty("pendingRequests").EnumerateArray());

        var admin = await client.AdminTokenAsync();
        var request = Assert.Single((await OkAsync(await client.GetAsync("/api/v1/admin/mentor-requests", admin))).EnumerateArray());
        var reject = await SendAsync(client, HttpMethod.Post, $"/api/v1/admin/mentor-requests/{request.GetProperty("id").GetGuid()}/reject", admin, new { reason = "Sara knows your work" });
        Assert.Equal(HttpStatusCode.NoContent, reject.StatusCode);

        var mine = await OkAsync(await client.GetAsync("/api/v1/student/mentor", token));
        Assert.Equal("Sara El-Masry", mine.GetProperty("current").GetProperty("mentor").GetProperty("fullName").GetString());
        Assert.Equal(0, mine.GetProperty("pendingRequests").GetArrayLength());

        var twice = await SendAsync(client, HttpMethod.Post, $"/api/v1/admin/mentor-requests/{request.GetProperty("id").GetGuid()}/approve", admin);
        Assert.Equal(HttpStatusCode.Conflict, twice.StatusCode);
        Assert.Equal("REQUEST_ALREADY_DECIDED", (await twice.JsonAsync()).GetProperty("code").GetString());
    }

    [Fact]
    public async Task Choosing_an_unknown_mentor_is_not_found()
    {
        var response = await SendAsync(_client, HttpMethod.Put, "/api/v1/student/mentor", await _client.LoginWithTrackAsync(), new { mentorId = Guid.NewGuid() });

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }
}

/// <summary>Decisions of 20 and 21 Oct 2026: the student gets a mentor in each track they start, and sees only those tracks' mentors.</summary>
public sealed class MentorAutoAssignApiTests
{
    [Fact]
    public async Task Each_track_gets_its_own_mentor_and_keeps_it()
    {
        await using var factory = new ApiFactory();
        var client = factory.CreateApiClient();
        var token = await client.LoginForTokenAsync();

        var frontend = (await (await SendAsync(client, HttpMethod.Put, "/api/v1/student/track", token, new { trackCode = "FRONTEND" })).JsonAsync())
            .GetProperty("assignedMentor");
        Assert.Equal("FRONTEND", frontend.GetProperty("trackCode").GetString());

        // A second track gets a mentor of its own; the Frontend mentor stays.
        var backend = (await (await SendAsync(client, HttpMethod.Put, "/api/v1/student/track", token, new { trackCode = "BACKEND" })).JsonAsync())
            .GetProperty("assignedMentor");
        Assert.Equal("BACKEND", backend.GetProperty("trackCode").GetString());

        var mine = await (await client.GetAsync("/api/v1/student/mentor", token)).JsonAsync();
        Assert.Equal(backend.GetProperty("id").GetGuid(), mine.GetProperty("current").GetProperty("mentor").GetProperty("id").GetGuid()); // the track in focus
        Assert.Equal(["BACKEND", "FRONTEND"],
            mine.GetProperty("currents").EnumerateArray().Select(c => c.GetProperty("mentor").GetProperty("trackCode").GetString()).Order());

        // Back to Frontend: no new mentor, the hub shows the Frontend one.
        var again = await (await SendAsync(client, HttpMethod.Put, "/api/v1/student/track", token, new { trackCode = "FRONTEND" })).JsonAsync();
        Assert.Equal(JsonValueKind.Null, again.GetProperty("assignedMentor").ValueKind);
        var hub = await (await client.GetAsync("/api/v1/hub", token)).JsonAsync();
        Assert.Equal(frontend.GetProperty("id").GetGuid(), hub.GetProperty("mentorship").GetProperty("mentor").GetProperty("id").GetGuid());

        // Only the mentors of the student's tracks are listed, and changing one keeps the other.
        var listed = await (await client.GetAsync("/api/v1/mentors", token)).JsonAsync();
        Assert.All(listed.EnumerateArray(), m => Assert.Contains(m.GetProperty("trackCode").GetString(), new[] { "FRONTEND", "BACKEND" }));
        var otherFrontend = listed.EnumerateArray().First(m => m.GetProperty("trackCode").GetString() == "FRONTEND" && !m.GetProperty("isMyMentor").GetBoolean());
        var changed = await (await SendAsync(client, HttpMethod.Put, "/api/v1/student/mentor", token, new { mentorId = otherFrontend.GetProperty("id").GetGuid() })).JsonAsync();
        Assert.Equal(2, changed.GetProperty("currents").GetArrayLength());
        Assert.Equal(1, changed.GetProperty("pendingRequests").GetArrayLength());
    }

    [Fact]
    public async Task A_mentor_of_a_track_the_student_does_not_learn_cannot_be_chosen()
    {
        await using var factory = new ApiFactory();
        var client = factory.CreateApiClient();
        var token = await client.LoginWithTrackAsync(trackCode: "GAMING");
        Assert.Equal("GAMING", (await (await client.GetAsync("/api/v1/student/mentor", token)).JsonAsync())
            .GetProperty("current").GetProperty("mentor").GetProperty("trackCode").GetString());

        var all = await (await client.GetAsync("/api/v1/mentors?all=true", token)).JsonAsync();
        var frontendMentor = all.EnumerateArray().First(m => m.GetProperty("trackCode").GetString() == "FRONTEND").GetProperty("id").GetGuid();
        var response = await SendAsync(client, HttpMethod.Put, "/api/v1/student/mentor", token, new { mentorId = frontendMentor });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("MENTOR_NOT_IN_YOUR_TRACKS", (await response.JsonAsync()).GetProperty("code").GetString());
    }
}
