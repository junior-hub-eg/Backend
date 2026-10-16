using JuniorHub.Domain.Enums;

namespace JuniorHub.Application.Discovery;

/// <summary>Track Discovery settings, in the "Discovery" section (JH-SRS §3.2).</summary>
public sealed class DiscoveryOptions
{
    public const string SectionName = "Discovery";

    public int MaxQuestions { get; init; } = 10;
    public int MaxMinutes { get; init; } = 15;

    /// <summary>
    /// FR-DISC-06: asked in order when the AI service cannot give the next question. Provisional until the AI engineer
    /// and Product agree the final list (OQ-SRS-02).
    /// </summary>
    public string[] FixedQuestions { get; init; } =
    [
        "When you have free time, what do you most enjoy doing?",
        "Which school subjects do you enjoy the most, and why?",
        "Have you ever made something with code, a design tool or a game maker? Tell me about it.",
        "Do you prefer making things look good, or making things work?",
        "When something you are making does not work, what do you do?",
        "Do you like working alone or with a team? Why?",
        "Which app or game do you love, and what would you change in it?",
        "Have you ever worked with numbers or charts for fun, like scores or a budget?",
        "If you could build anything in one week, what would it be?",
        "What would you like to be able to make by the end of this year?",
    ];

    /// <summary>
    /// FR-DISC-09: shown when the result call fails. Frontend at Beginner keeps the scripted demo opening the Functions lesson.
    /// </summary>
    public FallbackRecommendation[] FallbackResult { get; init; } =
    [
        new() { TrackCode = "FRONTEND", MatchPercent = 86, Reason = "You enjoy seeing your work on screen right away.", Level = TrackLevel.Beginner, LevelReason = "You will start from the first steps." },
        new() { TrackCode = "UIUX", MatchPercent = 74, Reason = "You care about how things look and feel.", Level = TrackLevel.Beginner, LevelReason = "You will start from the first steps." },
        new() { TrackCode = "DATA", MatchPercent = 61, Reason = "You like finding patterns and answers.", Level = TrackLevel.Beginner, LevelReason = "You will start from the first steps." },
    ];

    public string FallbackSummary { get; init; } =
        "You love building things people can see and use. Frontend looks like a great fit, with UI/UX and Data close behind.";
}

public sealed class FallbackRecommendation
{
    public string TrackCode { get; init; } = "";
    public int MatchPercent { get; init; }
    public string Reason { get; init; } = "";
    public TrackLevel Level { get; init; }
    public string LevelReason { get; init; } = "";
}
