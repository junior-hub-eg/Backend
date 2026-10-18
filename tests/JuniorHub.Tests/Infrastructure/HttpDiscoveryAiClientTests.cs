using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using JuniorHub.Application.Discovery;
using JuniorHub.Domain.Enums;
using JuniorHub.Infrastructure.DiscoveryAi;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace JuniorHub.Tests.Infrastructure;

/// <summary>The HTTP client against docs/discovery-ai-contract.md, with a fake AI service.</summary>
public sealed class HttpDiscoveryAiClientTests : IDisposable
{
    private readonly RSA _rsa = RSA.Create(2048);
    private readonly FakeAiService _service = new();

    public void Dispose() => _rsa.Dispose();

    private HttpDiscoveryAiClient Client(int timeoutSeconds = 20)
    {
        var options = Options.Create(new DiscoveryAiOptions
        {
            Mode = DiscoveryAiMode.Http,
            BaseUrl = "https://ai.test",
            SigningKeyPem = _rsa.ExportPkcs8PrivateKeyPem(),
            TurnTimeoutSeconds = timeoutSeconds,
            ResultTimeoutSeconds = timeoutSeconds,
        });
        return new HttpDiscoveryAiClient(new HttpClient(_service) { BaseAddress = new Uri("https://ai.test/") },
            new ServiceTokenSigner(options), options, TimeProvider.System, NullLogger<HttpDiscoveryAiClient>.Instance);
    }

    private static AiTurnRequest Turn(AiAnswer? answer) => new(
        Guid.NewGuid(), Guid.NewGuid(), 9, [new AiTrack("FRONTEND", "Frontend", "Builds screens.")],
        [new AiExchange(1, "What do you enjoy?", "Games.")], answer, 10, true);

    [Fact]
    public async Task A_turn_sends_the_contract_in_snake_case_with_a_valid_service_token()
    {
        _service.Respond("""{ "answered": { "order_index": 2, "transcript": "I fix phones." }, "next_question": { "order_index": 3, "question_text": "How?", "audio_base64": "UklG", "audio_mime_type": "audio/wav" }, "finished": false, "meta": { "prompt_version": "discovery_turn@v1", "model_id": "m", "latency_ms": 900 } }""");

        var result = await Client().TurnAsync(Turn(new AiAnswer(2, "Q2?", [1, 2, 3], "audio/webm", null)), default);

        Assert.True(result.Succeeded);
        Assert.Equal("I fix phones.", result.Value!.AnsweredTranscript);
        Assert.Equal("How?", result.Value.NextQuestion!.Text);

        Assert.Equal("/v1/discovery/turns", _service.Path);
        var body = JsonDocument.Parse(_service.Body!).RootElement;
        foreach (var field in new[] { "interview_id", "student_ref", "grade", "tracks", "history", "answer", "max_questions", "speak", "path", "chosen_track_code" })
            Assert.True(body.TryGetProperty(field, out _), field);
        Assert.Equal("AQID", body.GetProperty("answer").GetProperty("audio_base64").GetString());
        Assert.Equal("audio/webm", body.GetProperty("answer").GetProperty("audio_mime_type").GetString());

        // BR-15: nothing personal leaves the backend.
        foreach (var personal in new[] { "name\":\"Mohammed", "email", "phone", "school" })
            Assert.DoesNotContain(personal, _service.Body!, StringComparison.OrdinalIgnoreCase);

        Assert.False(string.IsNullOrEmpty(_service.RequestId));
        var validation = await new JsonWebTokenHandler().ValidateTokenAsync(_service.Token, new TokenValidationParameters
        {
            ValidIssuer = "JuniorHub.Api",
            ValidAudience = "discovery-ai",
            IssuerSigningKey = new RsaSecurityKey(RSA.Create(_rsa.ExportParameters(false))),
            ValidAlgorithms = [SecurityAlgorithms.RsaSha256],
        });
        Assert.True(validation.IsValid, validation.Exception?.Message);
        var token = (JsonWebToken)validation.SecurityToken;
        Assert.InRange((token.ValidTo - token.ValidFrom).TotalMinutes, 4.9, 5.1);
    }

    [Fact]
    public async Task A_result_with_levels_is_read()
    {
        _service.Respond("""{ "recommendations": [ { "rank": 1, "track_code": "FRONTEND", "match_percent": 86, "reason": "r", "level": "Intermediate", "level_reason": "lr" } ], "summary": "s", "meta": { "prompt_version": "discovery_result@v2" } }""");

        var result = await Client().ResultAsync(new AiResultRequest(Guid.NewGuid(), Guid.NewGuid(), 9, [], []), default);

        Assert.Equal(TrackLevel.Intermediate, result.Value!.Recommendations[0].Level);
        Assert.Equal("lr", result.Value.Recommendations[0].LevelReason);
        Assert.Equal("/v1/discovery/results", _service.Path);
    }

    [Fact]
    public async Task A_result_without_a_level_starts_at_beginner()
    {
        // The AI service's english-switch-and-api-docs contract returns no level yet.
        _service.Respond("""{ "recommendations": [ { "rank": 1, "track_code": "FRONTEND", "match_percent": 86, "reason": "r" } ], "summary": "s" }""");

        var result = await Client().ResultAsync(new AiResultRequest(Guid.NewGuid(), Guid.NewGuid(), 9, [], []), default);

        Assert.True(result.Succeeded);
        Assert.Equal(TrackLevel.Beginner, result.Value!.Recommendations[0].Level);
        Assert.Equal("", result.Value.Recommendations[0].LevelReason);
    }

    [Fact]
    public async Task A_result_without_a_track_code_is_a_failure()
    {
        _service.Respond("""{ "recommendations": [ { "rank": 1, "match_percent": 86, "reason": "r", "level": "Beginner" } ], "summary": "s" }""");

        Assert.False((await Client().ResultAsync(new AiResultRequest(Guid.NewGuid(), Guid.NewGuid(), 9, [], []), default)).Succeeded);
    }

    [Fact]
    public async Task A_student_without_a_grade_is_sent_as_grade_9()
    {
        // The AI service requires a grade; students who registered alone have none.
        _service.Respond("""{ "answered": null, "next_question": { "order_index": 1, "question_text": "Hi?" }, "finished": false, "meta": {} }""");

        await Client().TurnAsync(Turn(null) with { Grade = null }, default);

        Assert.Equal(9, JsonDocument.Parse(_service.Body!).RootElement.GetProperty("grade").GetInt32());
    }

    [Fact]
    public async Task An_error_status_is_a_failure_not_an_exception()
    {
        _service.Respond("""{ "error": { "code": "PROVIDER_UNAVAILABLE" } }""", HttpStatusCode.ServiceUnavailable);

        var result = await Client().TurnAsync(Turn(null), default);

        Assert.False(result.Succeeded);
        Assert.Equal("status 503", result.FailureReason);
    }

    [Fact]
    public async Task A_slow_service_times_out()
    {
        _service.Respond("{}", delay: TimeSpan.FromSeconds(10));

        var result = await Client(timeoutSeconds: 1).TurnAsync(Turn(null), default);

        Assert.Equal("timeout", result.FailureReason);
    }

    private sealed class FakeAiService : HttpMessageHandler
    {
        private string _response = "{}";
        private HttpStatusCode _status = HttpStatusCode.OK;
        private TimeSpan _delay = TimeSpan.Zero;

        public string? Path { get; private set; }
        public string? Body { get; private set; }
        public string? Token { get; private set; }
        public string? RequestId { get; private set; }

        public void Respond(string json, HttpStatusCode status = HttpStatusCode.OK, TimeSpan delay = default) =>
            (_response, _status, _delay) = (json, status, delay);

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Path = request.RequestUri!.AbsolutePath;
            Body = await request.Content!.ReadAsStringAsync(cancellationToken);
            Token = request.Headers.Authorization?.Parameter;
            RequestId = request.Headers.TryGetValues("X-Request-Id", out var ids) ? ids.First() : null;
            await Task.Delay(_delay, cancellationToken);
            return new HttpResponseMessage(_status) { Content = new StringContent(_response, Encoding.UTF8, "application/json") };
        }
    }
}
