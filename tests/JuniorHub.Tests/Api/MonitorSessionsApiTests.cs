using System.Net;
using System.Text.Json;

namespace JuniorHub.Tests.Api;

/// <summary>The mentor's sessions page (24 Oct 2026): notes, no-show and undoing it.</summary>
public sealed class MonitorSessionsApiTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private const string MentorEmail = "sara.elmasry@mentors.juniorhub.demo";
    private readonly HttpClient _client = factory.CreateApiClient();

    private static async Task<JsonElement> OkAsync(HttpResponseMessage response)
    {
        Assert.True(response.IsSuccessStatusCode, $"{(int)response.StatusCode}: {await response.Content.ReadAsStringAsync()}");
        return await response.JsonAsync();
    }

    [Fact]
    public async Task A_past_session_is_marked_no_show_keeps_it_while_notes_are_saved_and_can_be_undone()
    {
        var mentor = await _client.LoginForTokenAsync(MentorEmail);
        var sessions = await OkAsync(await _client.GetAsync("/api/v1/monitor/sessions?status=Completed", mentor));
        var session = sessions.EnumerateArray().First();
        var id = session.GetProperty("id").GetGuid();
        var details = new
        {
            topic = "Flexbox", agenda = "Review the layout", meetingLink = "https://meet.example.com/abc",
            mentorNotes = "Good progress", followUpPoints = "Practice grid", learningGoals = "Responsive pages",
        };

        var noShow = await OkAsync(await TracksApiTests.SendAsync(_client, HttpMethod.Post, $"/api/v1/monitor/sessions/{id}/status?noShow=true", mentor, details));
        Assert.Equal("NoShow", noShow.GetProperty("status").GetString());

        // Saving notes does not change the status.
        var saved = await OkAsync(await TracksApiTests.SendAsync(_client, HttpMethod.Put, $"/api/v1/monitor/sessions/{id}/notes", mentor, details));
        Assert.Equal("NoShow", saved.GetProperty("status").GetString());
        Assert.Equal("Good progress", saved.GetProperty("mentorNotes").GetString());

        // Undo: the past session counts as completed again.
        var undone = await OkAsync(await TracksApiTests.SendAsync(_client, HttpMethod.Post, $"/api/v1/monitor/sessions/{id}/status?noShow=false", mentor, details));
        Assert.Equal("Completed", undone.GetProperty("status").GetString());
        Assert.Equal("Good progress", undone.GetProperty("mentorNotes").GetString());
    }

    [Fact]
    public async Task A_student_cannot_open_the_mentor_sessions()
    {
        var student = await _client.LoginWithTrackAsync();
        Assert.Equal(HttpStatusCode.Forbidden, (await _client.GetAsync("/api/v1/monitor/sessions", student)).StatusCode);
    }
}
