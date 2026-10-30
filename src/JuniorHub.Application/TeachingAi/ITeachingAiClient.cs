using JuniorHub.Application.Discovery;

namespace JuniorHub.Application.TeachingAi;

/// <summary>
/// The teaching AI (AI repo docs/teaching/API.md, review notes of 25 Oct 2026): ideas to link a track video to a school
/// subject, quick checks, and the Arabic grammar coach. It only writes content; the backend keeps the right answers.
/// </summary>
public interface ITeachingAiClient
{
    Task<AiCallResult<VideoLinkIdeas>> VideoLinksAsync(string trackName, string videoTitle, string subject, int? grade, CancellationToken cancellationToken);
    Task<AiCallResult<IReadOnlyList<QuizQuestion>>> QuickCheckAsync(string title, string context, int count, CancellationToken cancellationToken);
    Task<AiCallResult<string>> OcrAsync(string imageBase64, string mimeType, CancellationToken cancellationToken);
    Task<AiCallResult<IReadOnlyList<ParsedSentence>>> ParseAsync(string text, CancellationToken cancellationToken);
    Task<AiCallResult<GrammarLesson>> LessonAsync(string topicTitle, IReadOnlyList<string> roles, int difficulty, CancellationToken cancellationToken);
    Task<AiCallResult<GrammarFeedback>> FeedbackAsync(string topicTitle, string sentence, IReadOnlyList<GrammarMistake> mistakes, CancellationToken cancellationToken);
    /// <summary>A short answer to a student's question about a grammar topic ("اسأل المساعد الذكي").</summary>
    Task<AiCallResult<string>> AskAsync(string topicTitle, string question, string context, IReadOnlyList<AskTurn> history, CancellationToken cancellationToken);

    /// <summary>An AI concept video's transcript in 3 points; asked once per video and language.</summary>
    Task<AiCallResult<VideoSummary>> VideoSummaryAsync(string videoTitle, string transcript, string language, CancellationToken cancellationToken);
    /// <summary>3 ideas to link the summary to the teacher's subject; <paramref name="avoid"/> are the ideas already shown.</summary>
    Task<AiCallResult<IReadOnlyList<string>>> LinkIdeasAsync(
        string videoTitle, IReadOnlyList<string> summary, string subject, int? grade, IReadOnlyList<string> avoid, string language, CancellationToken cancellationToken);
    /// <summary>The students' Quick Check on the summary and the link the teacher approved.</summary>
    Task<AiCallResult<IReadOnlyList<QuizQuestion>>> ConceptQuickCheckAsync(
        string videoTitle, IReadOnlyList<string> summary, string subject, string link, int? grade, int count, string language, CancellationToken cancellationToken);
}

public sealed record VideoSummary(string WhatItIs, string HowItWorks, string WhereUsed);

/// <param name="Role">"student" or "coach".</param>
public sealed record AskTurn(string Role, string Text);

public sealed record LinkIdea(string Title, string Text);

/// <param name="Summary">What it is, how it works, where it is used.</param>
public sealed record VideoLinkIdeas(IReadOnlyList<string> Summary, IReadOnlyList<LinkIdea> Ideas);

public sealed record QuizQuestion(string Question, IReadOnlyList<string> Options, int AnswerIndex, string Explanation);

/// <param name="Color">blue مرفوع, green منصوب, orange مجرور, purple مجزوم, gray مبني/حروف.</param>
public sealed record ParsedWord(string Word, string Role, string Case, string Sign, string Explanation, string Color);

public sealed record ParsedSentence(string Text, IReadOnlyList<ParsedWord> Words);

public sealed record LessonPoint(string Title, string Text, string Color);

public sealed record GrammarLesson(IReadOnlyList<LessonPoint> Points, IReadOnlyList<ParsedSentence> Examples, ParsedSentence Practice);

public sealed record GrammarMistake(string Word, string Expected, string Given);

public sealed record GuidingQuestion(string Question, string Answer);

public sealed record FeedbackItem(string Word, string What, string Why, IReadOnlyList<GuidingQuestion> GuidingQuestions);

public sealed record GrammarFeedback(IReadOnlyList<FeedbackItem> Items, ParsedSentence SimilarSentence);
