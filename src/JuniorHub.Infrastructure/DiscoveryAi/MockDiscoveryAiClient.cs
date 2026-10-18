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

    private static readonly string[] UnsureQuestions =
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

    /// <summary>The student has no idea yet: a short intro, then one scenario per kind of work.</summary>
    private static readonly string[] ExploringQuestions =
    [
        "No problem, let's find out together! In tech, people build apps, design screens, find bugs, work with data, teach computers and make games. Which of these sounds the most fun?",
        "A puzzle: you have 3 boxes and only one has a prize. You may open one, then I open an empty one. Would you switch boxes? Why?",
        "Here is a login page where nothing happens when you press Sign in. What would you check first?",
        "Two shop apps sell the same things. One is colourful and busy, one is clean and simple. Which would you use, and why?",
        "Your class scores went 6, 8, 7, 9, 10. What do you notice?",
        "How would you teach a computer to tell a cat from a dog?",
        "Invent one new rule that would make your favourite game more fun.",
        "Would you rather build the part people see, or the engine that makes it work?",
        "Which of today's challenges did you enjoy the most?",
        "If you could try one of these for a week, which would it be?",
    ];

    private static string[] KnowsTrackQuestions(string track) =>
    [
        $"Great that you know you want {track}! What made you choose it?",
        $"Have you tried anything in {track} before, even a small thing? Tell me about it.",
        "What did you make, and did you finish it on your own or with a tutorial?",
        $"Which tools or apps have you used for {track}?",
        "When you get stuck, what do you do?",
        $"What would you like to build in {track} first?",
        "How much time can you spend on it each week?",
        "Do you like working alone or with a team?",
        "What is the hardest thing you have made so far?",
        "What do you hope to be able to do by the end of this year?",
    ];

    private static string[] QuestionsFor(AiTurnRequest request) => request.Path switch
    {
        DiscoveryPath.Exploring => ExploringQuestions,
        DiscoveryPath.KnowsTrack => KnowsTrackQuestions(request.Tracks.FirstOrDefault(t => t.Code == request.ChosenTrackCode)?.Name ?? "this track"),
        _ => UnsureQuestions,
    };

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
        var questions = QuestionsFor(request);
        var nextIndex = request.Answer?.OrderIndex ?? 0; // zero-based index of the next question
        var finished = nextIndex >= Math.Min(request.MaxQuestions, questions.Length);

        return Task.FromResult(AiCallResult<AiTurn>.Ok(new AiTurn(
            answered,
            finished ? null : new AiQuestion(nextIndex + 1, questions[nextIndex], null, null),
            finished, PromptVersion, "mock")));
    }

    public Task<AiCallResult<AiResult>> ResultAsync(AiResultRequest request, CancellationToken cancellationToken)
    {
        var words = string.Join(' ', request.Responses.Select(r => r.Transcript)).ToLowerInvariant();

        var top = request.Tracks
            .Select((t, order) => (Track: t, Order: order, Score: Keywords.GetValueOrDefault(t.Code, []).Count(k => words.Contains(k))))
            // The track the student asked for comes first (KnowsTrack path).
            .OrderByDescending(x => x.Track.Code == request.ChosenTrackCode).ThenByDescending(x => x.Score).ThenBy(x => x.Order)
            .Take(3)
            .Select((x, i) => new AiRecommendation(
                i + 1, x.Track.Code, 90 - 8 * i,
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
