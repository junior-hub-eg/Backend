using System.Net;
using System.Text.Json;
using static JuniorHub.Tests.Api.TracksApiTests;

namespace JuniorHub.Tests.Api;

/// <summary>
/// The mentor-student chat (26 Oct 2026): a mentor can message any student, a student only their own mentor; the
/// recipient gets a notification that links to the conversation.
/// </summary>
public sealed class MentorStudentChatApiTests
{
    private const string Omar = "omar.khaled@juniorhub.demo";
    private const string Sara = "sara.elmasry@mentors.juniorhub.demo";
    private const string OmarFawzy = "omar.fawzy@mentors.juniorhub.demo";

    private static async Task<JsonElement> OkAsync(HttpResponseMessage response)
    {
        Assert.True(response.IsSuccessStatusCode, $"{(int)response.StatusCode}: {await response.Content.ReadAsStringAsync()}");
        return await response.JsonAsync();
    }

    private static async Task<Guid> MentorIdAsync(HttpClient client, string token, string name) =>
        (await OkAsync(await client.GetAsync("/api/v1/mentors", token))).EnumerateArray()
            .Single(m => m.GetProperty("fullName").GetString() == name).GetProperty("id").GetGuid();

    [Fact]
    public async Task A_student_messages_only_their_own_mentor()
    {
        await using var factory = new ApiFactory();
        var client = factory.CreateApiClient();
        var student = await client.LoginWithTrackAsync(Omar);
        var sara = await MentorIdAsync(client, student, "Sara El-Masry");
        var other = await MentorIdAsync(client, student, "Omar Fawzy");

        var sent = await OkAsync(await SendAsync(client, HttpMethod.Post, $"/api/v1/student/conversations/{sara}/messages", student, new { text = " Hi Sara " }));
        Assert.Equal("Hi Sara", sent.GetProperty("text").GetString());

        var refused = await SendAsync(client, HttpMethod.Post, $"/api/v1/student/conversations/{other}/messages", student, new { text = "Hi" });
        Assert.Equal(HttpStatusCode.Forbidden, refused.StatusCode);
        Assert.Equal("NOT_YOUR_MENTOR", (await refused.JsonAsync()).GetProperty("code").GetString());

        var mentor = await client.LoginForTokenAsync(Sara);
        var thread = await OkAsync(await client.GetAsync($"/api/v1/monitor/conversations/{sent.GetProperty("senderId").GetGuid()}/messages", mentor));
        Assert.Contains(thread.EnumerateArray(), m => m.GetProperty("text").GetString() == "Hi Sara");
        var note = (await OkAsync(await client.GetAsync("/api/v1/notifications", mentor))).EnumerateArray()
            .First(n => n.GetProperty("type").GetString() == "DirectMessage");
        Assert.StartsWith("/mentor/students/", note.GetProperty("link").GetString());
    }

    [Fact]
    public async Task A_mentor_messages_a_student_who_is_not_theirs_and_the_student_answers_only_their_own_mentor()
    {
        await using var factory = new ApiFactory();
        var client = factory.CreateApiClient();
        var student = await client.LoginWithTrackAsync(Omar);
        var studentId = (await OkAsync(await SendAsync(client, HttpMethod.Post,
            $"/api/v1/student/conversations/{await MentorIdAsync(client, student, "Sara El-Masry")}/messages", student, new { text = "Hello" })))
            .GetProperty("senderId").GetGuid();

        var mentor = await client.LoginForTokenAsync(OmarFawzy);
        await OkAsync(await SendAsync(client, HttpMethod.Post, $"/api/v1/monitor/conversations/{studentId}/messages", mentor, new { text = "Need help?" }));
        await OkAsync(await SendAsync(client, HttpMethod.Post, $"/api/v1/monitor/conversations/{studentId}/messages", mentor, new { text = "Ping" }));
        Assert.Contains((await OkAsync(await client.GetAsync("/api/v1/monitor/conversations", mentor))).EnumerateArray(),
            c => c.GetProperty("partnerId").GetGuid() == studentId);

        // Two messages in a row make one notification, linking to the student's mentor page.
        var notes = (await OkAsync(await client.GetAsync("/api/v1/notifications", student))).EnumerateArray()
            .Where(n => n.GetProperty("type").GetString() == "DirectMessage").ToList();
        Assert.Single(notes);
        Assert.Equal("/learner/mentorship?chat=1", notes[0].GetProperty("link").GetString());

        var missing = await SendAsync(client, HttpMethod.Post, $"/api/v1/monitor/conversations/{Guid.NewGuid()}/messages", mentor, new { text = "Hi" });
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
    }
}
