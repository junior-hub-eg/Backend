using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using JuniorHub.Application.Discovery;
using JuniorHub.Domain.Enums;
using JuniorHub.Infrastructure.DiscoveryAi;
using JuniorHub.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace JuniorHub.Tests.Api;

internal static class DiscoveryTestClient
{
    public static async Task<HttpResponseMessage> SendAsync(this HttpClient client, HttpMethod method, string path, string token, HttpContent? content = null)
    {
        var request = new HttpRequestMessage(method, path) { Content = content };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return await client.SendAsync(request);
    }

    public static Task<HttpResponseMessage> StartAsync(this HttpClient client, string token, bool startAgain = false, string path = "Unsure", string? trackCode = null) =>
        client.SendAsync(HttpMethod.Post, "/api/v1/discovery/interviews", token, JsonContent.Create(new { startAgain, path, trackCode }));

    public static Task<HttpResponseMessage> AnswerAsync(this HttpClient client, string token, string id, int orderIndex, string text) =>
        client.SendAsync(HttpMethod.Post, $"/api/v1/discovery/interviews/{id}/answers", token, JsonContent.Create(new { orderIndex, text }));

    public static Task<HttpResponseMessage> VoiceAnswerAsync(this HttpClient client, string token, string id, int orderIndex, string mime = "audio/webm")
    {
        var form = new MultipartFormDataContent { { new StringContent(orderIndex.ToString()), "orderIndex" } };
        var audio = new ByteArrayContent(new byte[2048]);
        audio.Headers.ContentType = MediaTypeHeaderValue.Parse(mime);
        form.Add(audio, "audio", "answer.webm");
        return client.SendAsync(HttpMethod.Post, $"/api/v1/discovery/interviews/{id}/answers", token, form);
    }

    public static Task<HttpResponseMessage> FinishAsync(this HttpClient client, string token, string id) =>
        client.SendAsync(HttpMethod.Post, $"/api/v1/discovery/interviews/{id}/finish", token);

    /// <summary>Starts an interview and answers <paramref name="count"/> questions with the given text.</summary>
    public static async Task<string> InterviewWithAnswersAsync(
        this HttpClient client, string token, int count, string text = "I like playing games with my friends.", string path = "Unsure", string? trackCode = null)
    {
        var start = await (await client.StartAsync(token, startAgain: true, path, trackCode)).JsonAsync();
        var id = start.GetProperty("interviewId").GetString()!;
        for (var i = 1; i <= count; i++)
            (await client.AnswerAsync(token, id, i, text)).EnsureSuccessStatusCode();
        return id;
    }
}

/// <summary>Track Discovery against the in-process mock AI.</summary>
public sealed class DiscoveryApiTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private readonly HttpClient _client = factory.CreateApiClient();

    [Fact]
    public async Task Starting_gives_question_one_and_starting_again_resumes_it()
    {
        var token = await _client.LoginForTokenAsync("nour.hassan@juniorhub.demo");

        var first = await _client.StartAsync(token);
        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        var started = await first.JsonAsync();
        Assert.Equal(1, started.GetProperty("question").GetProperty("orderIndex").GetInt32());
        Assert.Equal(10, started.GetProperty("maxQuestions").GetInt32());
        Assert.Equal(15, started.GetProperty("maxMinutes").GetInt32());

        var again = await _client.StartAsync(token);
        Assert.Equal(HttpStatusCode.OK, again.StatusCode);
        var resumed = await again.JsonAsync();
        Assert.True(resumed.GetProperty("resumed").GetBoolean());
        Assert.Equal(started.GetProperty("interviewId").GetString(), resumed.GetProperty("interviewId").GetString());

        var fresh = await (await _client.StartAsync(token, startAgain: true)).JsonAsync();
        Assert.NotEqual(started.GetProperty("interviewId").GetString(), fresh.GetProperty("interviewId").GetString());
    }

    [Fact]
    public async Task Five_answers_allow_finishing_with_three_tracks_and_a_level_each()
    {
        var token = await _client.LoginForTokenAsync(ApiFactory.DemoEmail);
        var id = await _client.InterviewWithAnswersAsync(token, 4, "I love making a website and I made a page with html at school.");

        await AssertCodeAsync(await _client.FinishAsync(token, id), HttpStatusCode.Conflict, "NOT_ENOUGH_ANSWERS");

        var fifth = await (await _client.AnswerAsync(token, id, 5, "I like websites.")).JsonAsync();
        Assert.True(fifth.GetProperty("canFinishNow").GetBoolean());

        var finish = await _client.FinishAsync(token, id);
        Assert.Equal(HttpStatusCode.OK, finish.StatusCode);
        var recommendations = (await finish.JsonAsync()).GetProperty("recommendations").EnumerateArray().ToList();
        Assert.Equal(3, recommendations.Count);
        Assert.Equal("FRONTEND", recommendations[0].GetProperty("trackCode").GetString());
        Assert.Equal("Frontend", recommendations[0].GetProperty("trackName").GetString());
        Assert.Equal("Intermediate", recommendations[0].GetProperty("level").GetString()); // "I made a page"
        Assert.All(recommendations, r => Assert.False(string.IsNullOrEmpty(r.GetProperty("levelReason").GetString())));

        var current = await (await _client.SendAsync(HttpMethod.Get, "/api/v1/discovery/interviews/current", token)).JsonAsync();
        Assert.Equal("Completed", current.GetProperty("status").GetString());

        // FR-DISC-10: the parent and school views get the activity.
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<JuniorHubDbContext>();
        Assert.True(await db.ActivityEvents.AnyAsync(e => e.RelatedId == Guid.Parse(id) && e.Type == ActivityType.DiscoveryCompleted));
    }

    [Fact]
    public async Task A_student_who_does_not_know_explores_and_starts_every_track_at_beginner()
    {
        var token = await _client.LoginForTokenAsync("habiba.ehab@juniorhub.demo");
        var start = await (await _client.StartAsync(token, startAgain: true, path: "Exploring")).JsonAsync();
        Assert.Equal("Exploring", start.GetProperty("path").GetString());
        Assert.StartsWith("No problem, let's find out together!", start.GetProperty("question").GetProperty("text").GetString());

        var id = start.GetProperty("interviewId").GetString()!;
        for (var i = 1; i <= 5; i++)
            (await _client.AnswerAsync(token, id, i, "I made my own website for years and I love games.")).EnsureSuccessStatusCode();
        var result = await (await _client.FinishAsync(token, id)).JsonAsync();

        Assert.All(result.GetProperty("recommendations").EnumerateArray(), r => Assert.Equal("Beginner", r.GetProperty("level").GetString()));
    }

    [Fact]
    public async Task A_student_who_knows_the_track_gets_it_first_with_a_level()
    {
        var token = await _client.LoginForTokenAsync("ziad.ramy@juniorhub.demo");
        var id = await _client.InterviewWithAnswersAsync(token, 5, "I made a design in Figma with a tutorial.", path: "KnowsTrack", trackCode: "uiux");

        var first = (await (await _client.FinishAsync(token, id)).JsonAsync()).GetProperty("recommendations")[0];

        Assert.Equal("UIUX", first.GetProperty("trackCode").GetString());
        Assert.Equal("Intermediate", first.GetProperty("level").GetString());
    }

    [Fact]
    public async Task Knowing_the_track_needs_a_real_track()
    {
        var token = await _client.LoginForTokenAsync("malak.osama@juniorhub.demo");

        await AssertCodeAsync(await _client.StartAsync(token, startAgain: true, path: "KnowsTrack", trackCode: "COOKING"), HttpStatusCode.BadRequest, "VALIDATION_FAILED");
    }

    [Fact]
    public async Task The_tenth_answer_finishes_the_questions()
    {
        var token = await _client.LoginForTokenAsync("mariam.tarek@juniorhub.demo");
        var id = await _client.InterviewWithAnswersAsync(token, 9);

        var tenth = await (await _client.AnswerAsync(token, id, 10, "A game about space.")).JsonAsync();

        Assert.True(tenth.GetProperty("finished").GetBoolean());
        Assert.Equal(JsonValueKind.Null, tenth.GetProperty("nextQuestion").ValueKind);
    }

    [Fact]
    public async Task A_voice_answer_is_transcribed_and_not_stored()
    {
        var token = await _client.LoginForTokenAsync("ahmed.samir@juniorhub.demo");
        var id = (await (await _client.StartAsync(token, startAgain: true)).JsonAsync()).GetProperty("interviewId").GetString()!;

        var response = await _client.VoiceAnswerAsync(token, id, 1, "audio/webm;codecs=opus");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(MockDiscoveryAiClient.VoiceTranscript, (await response.JsonAsync()).GetProperty("answered").GetProperty("transcript").GetString());

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<JuniorHubDbContext>();
        var answer = await db.DiscoveryAnswers.SingleAsync(a => a.InterviewId == Guid.Parse(id) && a.OrderIndex == 1);
        Assert.Equal(AnswerMode.Voice, answer.AnswerMode);
    }

    [Fact]
    public async Task Answers_are_checked_before_anything_is_sent()
    {
        var token = await _client.LoginForTokenAsync("salma.wael@juniorhub.demo");
        var id = (await (await _client.StartAsync(token, startAgain: true)).JsonAsync()).GetProperty("interviewId").GetString()!;

        await AssertCodeAsync(await _client.AnswerAsync(token, id, 1, new string('a', 1001)), HttpStatusCode.BadRequest, "VALIDATION_FAILED");
        await AssertCodeAsync(await _client.VoiceAnswerAsync(token, id, 1, "video/avi"), HttpStatusCode.BadRequest, "VALIDATION_FAILED");
        await AssertCodeAsync(await _client.AnswerAsync(token, id, 3, "Wrong question"), HttpStatusCode.Conflict, "WRONG_QUESTION");
    }

    [Fact]
    public async Task A_student_cannot_open_another_students_interview()
    {
        var owner = await _client.LoginForTokenAsync("karim.ashraf@juniorhub.demo");
        var id = (await (await _client.StartAsync(owner, startAgain: true)).JsonAsync()).GetProperty("interviewId").GetString()!;
        var other = await _client.LoginForTokenAsync("laila.hesham@juniorhub.demo");

        await AssertCodeAsync(await _client.AnswerAsync(other, id, 1, "Hello"), HttpStatusCode.NotFound, "DISCOVERY_NOT_FOUND");
    }

    private static async Task AssertCodeAsync(HttpResponseMessage response, HttpStatusCode status, string code)
    {
        Assert.Equal(status, response.StatusCode);
        Assert.Equal(code, (await response.JsonAsync()).GetProperty("code").GetString());
    }
}

/// <summary>The AI service is down: every call fails.</summary>
public sealed class AiDownApiFactory : ApiFactory
{
    protected override void ConfigureTestServices(IServiceCollection services)
    {
        services.RemoveAll<IDiscoveryAiClient>();
        services.AddSingleton<IDiscoveryAiClient, FailingAiClient>();
    }

    private sealed class FailingAiClient : IDiscoveryAiClient
    {
        public Task<AiCallResult<AiTurn>> TurnAsync(AiTurnRequest request, CancellationToken cancellationToken) =>
            Task.FromResult(AiCallResult<AiTurn>.Failed("timeout"));

        public Task<AiCallResult<AiResult>> ResultAsync(AiResultRequest request, CancellationToken cancellationToken) =>
            Task.FromResult(AiCallResult<AiResult>.Failed("timeout"));
    }
}

/// <summary>US-13, FR-DISC-06, FR-DISC-09: the demo keeps going when the AI service is unavailable.</summary>
public sealed class DiscoveryAiDownApiTests(AiDownApiFactory factory) : IClassFixture<AiDownApiFactory>
{
    private readonly HttpClient _client = factory.CreateApiClient();

    [Fact]
    public async Task Questions_come_from_the_fixed_list_and_a_voice_answer_is_typed_again()
    {
        var token = await _client.LoginForTokenAsync("omar.khaled@juniorhub.demo");
        var start = await (await _client.StartAsync(token, startAgain: true)).JsonAsync();
        var id = start.GetProperty("interviewId").GetString()!;
        Assert.Equal(new DiscoveryOptions().FixedQuestions[0], start.GetProperty("question").GetProperty("text").GetString());

        var voice = await (await _client.VoiceAnswerAsync(token, id, 1)).JsonAsync();
        Assert.True(voice.GetProperty("retryAsText").GetBoolean());

        var typed = await (await _client.AnswerAsync(token, id, 1, "I like drawing.")).JsonAsync();
        Assert.Equal("I like drawing.", typed.GetProperty("answered").GetProperty("transcript").GetString());
        Assert.Equal(new DiscoveryOptions().FixedQuestions[1], typed.GetProperty("nextQuestion").GetProperty("text").GetString());
    }

    [Fact]
    public async Task The_prepared_result_still_puts_the_chosen_track_first()
    {
        var token = await _client.LoginForTokenAsync("adam.walid@juniorhub.demo");
        var id = await _client.InterviewWithAnswersAsync(token, 5, path: "KnowsTrack", trackCode: "GAMING");

        var first = (await (await _client.FinishAsync(token, id)).JsonAsync()).GetProperty("recommendations")[0];

        Assert.Equal("GAMING", first.GetProperty("trackCode").GetString());
    }

    [Fact]
    public async Task The_prepared_result_is_shown_in_the_same_shape()
    {
        var token = await _client.LoginForTokenAsync(ApiFactory.DemoEmail);
        var id = await _client.InterviewWithAnswersAsync(token, 5);

        var result = await (await _client.FinishAsync(token, id)).JsonAsync();

        var first = result.GetProperty("recommendations")[0];
        Assert.Equal("FRONTEND", first.GetProperty("trackCode").GetString());
        Assert.Equal(86, first.GetProperty("matchPercent").GetInt32());
        Assert.Equal("Beginner", first.GetProperty("level").GetString()); // keeps the demo script on the Functions lesson

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<JuniorHubDbContext>();
        Assert.Equal(ResultSource.Fallback, (await db.DiscoveryInterviews.SingleAsync(i => i.Id == Guid.Parse(id))).ResultSource);
    }
}
