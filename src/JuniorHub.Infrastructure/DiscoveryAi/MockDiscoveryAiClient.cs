using JuniorHub.Application.Discovery;
using JuniorHub.Domain.Enums;

namespace JuniorHub.Infrastructure.DiscoveryAi;

/// <summary>
/// Stands in for the Discovery AI service until it is ready, with the same contract: fixed friendly questions, typed
/// answers echoed as transcripts, and a result from simple keywords. It cannot transcribe speech, so a voice answer gets a
/// fixed sample transcript, and it has no voice, so questions come without audio. Never sends anything anywhere.
/// </summary>
internal sealed class MockDiscoveryAiClient : IDiscoveryAiClient
{
    public const string PromptVersion = "mock@v1";
    public const string VoiceTranscript = "I like building things on my laptop and I made a small web page at school.";

    private static readonly string[] Questions =
    [
        "Hi! When you have free time, what do you most enjoy doing?",
        "Which school subjects do you enjoy the most?",
        "Have you ever made something with code, a design tool or a game maker? What was it?",
        "Do you prefer making things look good, or making things work?",
        "When something you are making does not work, what do you do?",
        "Do you like working alone or with a team?",
        "Which app or game do you love, and what would you change in it?",
        "Have you ever worked with numbers or charts for fun?",
        "If you could build anything in one week, what would it be?",
        "What would you like to be able to make by the end of this year?",
    ];

    private static readonly Dictionary<string, string[]> Keywords = new()
    {
        ["MOBILE"] = ["phone", "mobile", "app", "tablet", "android", "iphone"],
        ["FRONTEND"] = ["website", "web", "page", "screen", "html", "css", "javascript", "browser"],
        ["BACKEND"] = ["logic", "server", "database", "puzzle", "system", "algorithm"],
        ["UIUX"] = ["design", "draw", "colour", "color", "look", "art", "figma"],
        ["AI"] = ["ai", "robot", "smart", "machine", "learn", "chatgpt"],
        ["TESTING"] = ["bug", "break", "test", "mistake", "check", "detail"],
        ["DATA"] = ["number", "chart", "math", "maths", "statistics", "pattern", "data"],
        ["GAMING"] = ["game", "play", "minecraft", "roblox", "level", "scratch"],
    };

    public Task<AiCallResult<AiTurn>> TurnAsync(AiTurnRequest request, CancellationToken cancellationToken)
    {
        var answered = request.Answer is { } a ? a.Transcript ?? (a.Audio is null ? null : VoiceTranscript) : null;
        var nextIndex = request.Answer?.OrderIndex ?? 0; // zero-based index of the next question
        var finished = nextIndex >= Math.Min(request.MaxQuestions, Questions.Length);

        return Task.FromResult(AiCallResult<AiTurn>.Ok(new AiTurn(
            answered,
            finished ? null : new AiQuestion(nextIndex + 1, Questions[nextIndex], null, null),
            finished, PromptVersion, "mock")));
    }

    public Task<AiCallResult<AiResult>> ResultAsync(AiResultRequest request, CancellationToken cancellationToken)
    {
        var words = string.Join(' ', request.Responses.Select(r => r.Transcript)).ToLowerInvariant();

        var top = request.Tracks
            .Select((t, order) => (Track: t, Order: order, Score: Keywords.GetValueOrDefault(t.Code, []).Count(k => words.Contains(k))))
            .OrderByDescending(x => x.Score).ThenBy(x => x.Order)
            .Take(3)
            .Select((x, i) => new AiRecommendation(
                i + 1, x.Track.Code, Math.Min(95, 70 + 8 * x.Score) - 6 * i,
                $"You talked about things {x.Track.Name} people enjoy.",
                LevelFor(words, x.Score),
                LevelFor(words, x.Score) == TrackLevel.Beginner ? "You are new to this, so you will start from the first steps." : "You have already made things like this."))
            .ToList();

        string Name(int i) => request.Tracks.Single(t => t.Code == top[i].TrackCode).Name;
        return Task.FromResult(AiCallResult<AiResult>.Ok(new AiResult(top,
            $"You told us about what you enjoy. {Name(0)} fits you best, with {Name(1)} and {Name(2)} close behind.",
            PromptVersion, "mock")));
    }

    /// <summary>Prior experience in the answers, for a track the student talked about.</summary>
    private static TrackLevel LevelFor(string words, int trackScore)
    {
        if (trackScore == 0) return TrackLevel.Beginner;
        if (new[] { "github", "published", "for years", "my own app", "my own website" }.Any(words.Contains)) return TrackLevel.Advanced;
        return new[] { "i made", "i built", "i created", "i designed", "tutorial" }.Any(words.Contains) ? TrackLevel.Intermediate : TrackLevel.Beginner;
    }
}
