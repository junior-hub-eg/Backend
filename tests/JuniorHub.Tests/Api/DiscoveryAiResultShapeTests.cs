using JuniorHub.Application.Discovery;
using JuniorHub.Domain.Enums;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace JuniorHub.Tests.Api;

/// <summary>
/// The AI service as it answers today (english-switch-and-api-docs): it ignores the path and the chosen track, and
/// returns a level without the reason for it.
/// </summary>
public sealed class CurrentAiApiFactory : ApiFactory
{
    public const string Summary = "You love making games and drawing characters.";

    protected override void ConfigureTestServices(IServiceCollection services)
    {
        services.RemoveAll<IDiscoveryAiClient>();
        services.AddSingleton<IDiscoveryAiClient, CurrentAiClient>();
    }

    private sealed class CurrentAiClient : IDiscoveryAiClient
    {
        public Task<AiCallResult<AiTurn>> TurnAsync(AiTurnRequest request, CancellationToken cancellationToken)
        {
            var next = (request.Answer?.OrderIndex ?? 0) + 1;
            return Task.FromResult(AiCallResult<AiTurn>.Ok(new AiTurn(
                request.Answer?.Transcript, new AiQuestion(next, $"AI question {next}", null, null), false, "discovery_turn@v1", "test")));
        }

        public Task<AiCallResult<AiResult>> ResultAsync(AiResultRequest request, CancellationToken cancellationToken) =>
            Task.FromResult(AiCallResult<AiResult>.Ok(new AiResult(
                [
                    new AiRecommendation(1, "GAMING", 88, "You talk about games a lot.", TrackLevel.Beginner, ""),
                    new AiRecommendation(2, "FRONTEND", 80, "You like building things people see.", TrackLevel.Beginner, ""),
                    new AiRecommendation(3, "MOBILE", 70, "You like apps.", TrackLevel.Beginner, ""),
                ],
                Summary, "discovery_result@v1", "test")));
    }
}

public sealed class DiscoveryAiResultShapeTests(CurrentAiApiFactory factory) : IClassFixture<CurrentAiApiFactory>
{
    private readonly HttpClient _client = factory.CreateApiClient();

    private static string[] Codes(System.Text.Json.JsonElement result) =>
        result.GetProperty("recommendations").EnumerateArray().Select(r => r.GetProperty("trackCode").GetString()!).ToArray();

    [Fact]
    public async Task The_ai_result_is_kept_even_without_level_reasons()
    {
        var token = await _client.LoginForTokenAsync("omar.khaled@juniorhub.demo");
        var id = await _client.InterviewWithAnswersAsync(token, 5);

        var result = await (await _client.FinishAsync(token, id)).JsonAsync();

        Assert.Equal(CurrentAiApiFactory.Summary, result.GetProperty("summary").GetString());
        Assert.Equal(["GAMING", "FRONTEND", "MOBILE"], Codes(result));
        Assert.All(result.GetProperty("recommendations").EnumerateArray(),
            r => Assert.False(string.IsNullOrWhiteSpace(r.GetProperty("levelReason").GetString())));
    }

    [Fact]
    public async Task A_chosen_track_the_ai_left_out_comes_first_with_the_ai_suggestions_after_it()
    {
        var token = await _client.LoginForTokenAsync("ziad.ramy@juniorhub.demo");
        var id = await _client.InterviewWithAnswersAsync(token, 5, path: "KnowsTrack", trackCode: "uiux");

        var result = await (await _client.FinishAsync(token, id)).JsonAsync();

        Assert.Equal(CurrentAiApiFactory.Summary, result.GetProperty("summary").GetString());
        Assert.Equal(["UIUX", "GAMING", "FRONTEND"], Codes(result));
        Assert.Equal(88, result.GetProperty("recommendations")[0].GetProperty("matchPercent").GetInt32());
    }

    [Fact]
    public async Task A_chosen_track_the_ai_ranked_lower_moves_to_the_top()
    {
        var token = await _client.LoginForTokenAsync("nour.hassan@juniorhub.demo");
        var id = await _client.InterviewWithAnswersAsync(token, 5, path: "KnowsTrack", trackCode: "frontend");

        var result = await (await _client.FinishAsync(token, id)).JsonAsync();

        Assert.Equal(["FRONTEND", "GAMING", "MOBILE"], Codes(result));
        Assert.Equal("You like building things people see.", result.GetProperty("recommendations")[0].GetProperty("reason").GetString());
    }
}
