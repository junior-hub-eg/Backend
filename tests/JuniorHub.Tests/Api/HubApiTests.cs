using System.Net;
using System.Text.Json;

namespace JuniorHub.Tests.Api;

public sealed class HubApiTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private readonly HttpClient _client = factory.CreateApiClient();

    private async Task<JsonElement> HubAsync(string email)
    {
        var response = await _client.GetAsync("/api/v1/hub", await _client.LoginForTokenAsync(email));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.JsonAsync();
    }

    [Fact]
    public async Task The_demo_student_starts_with_no_track_no_mentor_and_the_code_hunters_squad()
    {
        var hub = await HubAsync(ApiFactory.DemoEmail);

        Assert.Equal("Mohammed", hub.GetProperty("firstName").GetString());
        Assert.Equal(40, hub.GetProperty("totalXp").GetInt32());

        // US-04: "Find your track" when there is no track.
        Assert.False(hub.GetProperty("courses").GetProperty("hasTrack").GetBoolean());
        Assert.Equal(JsonValueKind.Null, hub.GetProperty("mentorship").GetProperty("mentor").ValueKind);

        var interns = hub.GetProperty("interns");
        Assert.Equal("Code Hunters", interns.GetProperty("squad").GetProperty("name").GetString());
        Assert.Equal(62.5m, interns.GetProperty("sprint").GetProperty("progressPercent").GetDecimal());
        Assert.Equal(5, interns.GetProperty("sprint").GetProperty("tasksDone").GetInt32());

        // BR-12
        var recruitment = hub.GetProperty("recruitment");
        Assert.True(recruitment.GetProperty("isSimulation").GetBoolean());
        Assert.Equal("Simulation", recruitment.GetProperty("label").GetString());
        Assert.Equal("NotStarted", recruitment.GetProperty("status").GetString());

        // US-06: hidden without an active track.
        Assert.Equal(JsonValueKind.Null, hub.GetProperty("thisWeekAtSchool").ValueKind);
    }

    [Fact]
    public async Task A_frontend_student_sees_track_progress_mentor_and_the_next_linked_lesson()
    {
        // Seeded with Frontend, the first lesson (Variables) passed and Sara El-Masry as mentor.
        var hub = await HubAsync("omar.khaled@juniorhub.demo");

        var courses = hub.GetProperty("courses");
        Assert.True(courses.GetProperty("hasTrack").GetBoolean());
        Assert.Equal("FRONTEND", courses.GetProperty("track").GetProperty("code").GetString());
        Assert.Equal("Beginner", courses.GetProperty("level").GetString());
        // Omar finished HTML and CSS (6 lessons) and Variables: 7 of Frontend's 25 lessons.
        Assert.Equal(28m, courses.GetProperty("progressPercent").GetDecimal());

        Assert.Equal("Sara El-Masry", hub.GetProperty("mentorship").GetProperty("mentor").GetProperty("fullName").GetString());

        var school = hub.GetProperty("thisWeekAtSchool");
        Assert.Equal("Functions", school.GetProperty("lessonTitle").GetString());
        Assert.Equal("Math · Linear functions", school.GetProperty("label").GetString());
    }

    [Fact]
    public async Task An_intermediate_student_is_sent_to_the_first_lesson_of_their_level()
    {
        // Seeded with Frontend at Intermediate: starts at Conditions (passed), so Variables and Functions are skipped
        // and the next linked lesson is the Advanced one.
        var hub = await HubAsync("hamza.ayman@juniorhub.demo");

        Assert.Equal("Intermediate", hub.GetProperty("courses").GetProperty("level").GetString());
        var school = hub.GetProperty("thisWeekAtSchool");
        Assert.Equal("Functions with two inputs", school.GetProperty("lessonTitle").GetString());
        Assert.Equal("Science · Speed, distance and time", school.GetProperty("label").GetString());
    }

    [Fact]
    public async Task A_track_without_school_links_has_progress_but_no_school_card()
    {
        // Seeded with UI/UX: it has courses now (21 Oct 2026), but none of its lessons links to school.
        var hub = await HubAsync("nour.hassan@juniorhub.demo");

        Assert.Equal("UIUX", hub.GetProperty("courses").GetProperty("track").GetProperty("code").GetString());
        Assert.Equal(JsonValueKind.Number, hub.GetProperty("courses").GetProperty("progressPercent").ValueKind);
        Assert.Equal(JsonValueKind.Null, hub.GetProperty("thisWeekAtSchool").ValueKind);
    }
}
