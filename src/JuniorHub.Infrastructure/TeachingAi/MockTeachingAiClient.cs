using JuniorHub.Application.Discovery;
using JuniorHub.Application.TeachingAi;

namespace JuniorHub.Infrastructure.TeachingAi;

/// <summary>Canned content with the real shapes (development and tests), like the AI service's fake model.</summary>
internal sealed class MockTeachingAiClient : ITeachingAiClient
{
    public static ParsedSentence Inna(string name = "محمدًا", string khabar = "مجتهدٌ") => new($"إنّ {name} {khabar}",
    [
        new ParsedWord("إنّ", "حرف ناسخ", "مبني", "الفتح", "من الحروف الناسخة", "gray"),
        new ParsedWord(name, "اسم إنّ", "منصوب", "الفتحة", "الاسم بعد إنّ اسمها", "green"),
        new ParsedWord(khabar, "خبر إنّ", "مرفوع", "الضمة", "خبر إنّ مرفوع", "blue"),
    ]);

    public Task<AiCallResult<VideoLinkIdeas>> VideoLinksAsync(string trackName, string videoTitle, string subject, int? grade, CancellationToken cancellationToken) =>
        Task.FromResult(AiCallResult<VideoLinkIdeas>.Ok(new VideoLinkIdeas(
            [$"{videoTitle}: إيه هو", "بيشتغل إزاي", "بنستخدمه فين"],
            new[] { 1, 2, 3 }.Select(i => new LinkIdea($"فكرة {i}", $"ربط {videoTitle} بمادة {subject} (فكرة {i})")).ToList())));

    public Task<AiCallResult<IReadOnlyList<QuizQuestion>>> QuickCheckAsync(string title, string context, int count, CancellationToken cancellationToken) =>
        Task.FromResult(AiCallResult<IReadOnlyList<QuizQuestion>>.Ok(Enumerable.Range(0, count)
            .Select(i => new QuizQuestion($"سؤال {i + 1} عن {title}؟", ["أ", "ب", "ج"], i % 3, "لأن ده اللي في الشرح.")).ToList()));

    public Task<AiCallResult<string>> OcrAsync(string imageBase64, string mimeType, CancellationToken cancellationToken) =>
        Task.FromResult(AiCallResult<string>.Ok("إنّ محمدًا مجتهدٌ"));

    public Task<AiCallResult<IReadOnlyList<ParsedSentence>>> ParseAsync(string text, CancellationToken cancellationToken) =>
        Task.FromResult(AiCallResult<IReadOnlyList<ParsedSentence>>.Ok(
            text.Split(['.', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Select(_ => Inna()).DefaultIfEmpty(Inna()).ToList()));

    public Task<AiCallResult<GrammarLesson>> LessonAsync(string topicTitle, IReadOnlyList<string> roles, int difficulty, CancellationToken cancellationToken) =>
        Task.FromResult(AiCallResult<GrammarLesson>.Ok(new GrammarLesson(
            [new LessonPoint("الموضوع", topicTitle, "teal"), new LessonPoint("العلامة", "الاسم منصوب والخبر مرفوع", "green"), new LessonPoint("مثال", "إنّ العلمَ نورٌ", "blue")],
            [Inna(), Inna("العلمَ", "نورٌ")],
            difficulty > 1 ? Inna("الطالبَ", "نشيطٌ في فصله") : Inna("الطالبَ", "نشيطٌ"))));

    public Task<AiCallResult<GrammarFeedback>> FeedbackAsync(string topicTitle, string sentence, IReadOnlyList<GrammarMistake> mistakes, CancellationToken cancellationToken) =>
        Task.FromResult(AiCallResult<GrammarFeedback>.Ok(new GrammarFeedback(
            mistakes.Select(m => new FeedbackItem(m.Word, $"{m.Word} مش {m.Given}", $"لأنه {m.Expected}",
                [new GuidingQuestion("إيه نوع الكلمة الأولى؟", "حرف"), new GuidingQuestion("إيه الحرف ده؟", "إنّ، من الحروف الناسخة")])).ToList(),
            Inna("الجوَّ", "جميلٌ"))));

    public Task<AiCallResult<string>> AskAsync(string topicTitle, string question, string context, IReadOnlyList<AskTurn> history, CancellationToken cancellationToken) =>
        Task.FromResult(AiCallResult<string>.Ok($"في {topicTitle}: الاسم بعد الفعل الناسخ يكون اسمه ومرفوعًا، والخبر منصوب. ({question})"));

    public Task<AiCallResult<VideoSummary>> VideoSummaryAsync(string videoTitle, string transcript, string language, CancellationToken cancellationToken) =>
        Task.FromResult(AiCallResult<VideoSummary>.Ok(language == "en"
            ? new VideoSummary($"{videoTitle}: what it is.", "How it works.", "Where it is used.")
            : new VideoSummary($"{videoTitle}: إيه هو.", "بيشتغل إزاي.", "بنستخدمه فين.")));

    /// <summary>Ideas numbered after the ones already shown, so "new ideas" are new.</summary>
    public Task<AiCallResult<IReadOnlyList<string>>> LinkIdeasAsync(
        string videoTitle, IReadOnlyList<string> summary, string subject, int? grade, IReadOnlyList<string> avoid, string language, CancellationToken cancellationToken) =>
        Task.FromResult(AiCallResult<IReadOnlyList<string>>.Ok(Enumerable.Range(avoid.Count + 1, 3)
            .Select(i => $"ربط {videoTitle} بمادة {subject} للصف {grade} (فكرة {i})").ToList()));

    public Task<AiCallResult<IReadOnlyList<QuizQuestion>>> ConceptQuickCheckAsync(
        string videoTitle, IReadOnlyList<string> summary, string subject, string link, int? grade, int count, string language, CancellationToken cancellationToken) =>
        Task.FromResult(AiCallResult<IReadOnlyList<QuizQuestion>>.Ok(Enumerable.Range(0, count)
            .Select(i => new QuizQuestion($"سؤال {i + 1} عن {videoTitle} و{subject}؟", ["أ", "ب", "ج", "د"], i % 4, "لأن ده اللي في الربط.")).ToList()));
}

/// <summary>Production without TeachingAi settings: every call fails, so the pages say the AI is not available.</summary>
internal sealed class UnavailableTeachingAiClient : ITeachingAiClient
{
    private static Task<AiCallResult<T>> No<T>() => Task.FromResult(AiCallResult<T>.Failed("not configured"));

    public Task<AiCallResult<VideoLinkIdeas>> VideoLinksAsync(string a, string b, string c, int? d, CancellationToken e) => No<VideoLinkIdeas>();
    public Task<AiCallResult<IReadOnlyList<QuizQuestion>>> QuickCheckAsync(string a, string b, int c, CancellationToken d) => No<IReadOnlyList<QuizQuestion>>();
    public Task<AiCallResult<string>> OcrAsync(string a, string b, CancellationToken c) => No<string>();
    public Task<AiCallResult<IReadOnlyList<ParsedSentence>>> ParseAsync(string a, CancellationToken b) => No<IReadOnlyList<ParsedSentence>>();
    public Task<AiCallResult<GrammarLesson>> LessonAsync(string a, IReadOnlyList<string> b, int c, CancellationToken d) => No<GrammarLesson>();
    public Task<AiCallResult<GrammarFeedback>> FeedbackAsync(string a, string b, IReadOnlyList<GrammarMistake> c, CancellationToken d) => No<GrammarFeedback>();
    public Task<AiCallResult<string>> AskAsync(string a, string b, string c, IReadOnlyList<AskTurn> d, CancellationToken e) => No<string>();
    public Task<AiCallResult<VideoSummary>> VideoSummaryAsync(string a, string b, string c, CancellationToken d) => No<VideoSummary>();
    public Task<AiCallResult<IReadOnlyList<string>>> LinkIdeasAsync(
        string a, IReadOnlyList<string> b, string c, int? d, IReadOnlyList<string> e, string f, CancellationToken g) => No<IReadOnlyList<string>>();
    public Task<AiCallResult<IReadOnlyList<QuizQuestion>>> ConceptQuickCheckAsync(
        string a, IReadOnlyList<string> b, string c, string d, int? e, int f, string g, CancellationToken h) => No<IReadOnlyList<QuizQuestion>>();
}
