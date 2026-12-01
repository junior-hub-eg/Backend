using JuniorHub.Application.Abstractions;
using JuniorHub.Application.Common;
using JuniorHub.Application.Teachers;
using JuniorHub.Domain.Enums;
using JuniorHub.Domain.Teaching;

namespace JuniorHub.Application.TeachingAi;

/// <summary>
/// AI concept videos (teacher's "AI Integration" page, 30 Oct 2026). A short video about an AI concept is summarized by the
/// AI once (3 points: what it is, how it works, where it is used). The teacher picks their subject, the AI suggests 3 ways
/// to link the video to it, the teacher approves one or writes their own, and the AI writes a 2-question Quick Check on
/// the summary and that link. Once published to some of the teacher's classes, their students watch the video with the
/// teacher's link under it and answer the Quick Check for XP.
/// </summary>
public static class ConceptErrors
{
    public static readonly Error VideoNotFound = new("CONCEPT_VIDEO_NOT_FOUND", "We could not find this video.", ErrorType.NotFound);
    public static readonly Error ComingSoon = new("CONCEPT_VIDEO_COMING_SOON", "This video is coming soon.", ErrorType.Conflict);
    public static readonly Error Locked = new("CONCEPT_VIDEO_LOCKED", "Finish the previous video first.", ErrorType.Conflict);
    public static readonly Error LessonNotFound = new("CONCEPT_LESSON_NOT_FOUND", "We could not find this lesson.", ErrorType.NotFound);
    public static readonly Error ChooseClass = Error.Validation(new Dictionary<string, string[]> { ["classIds"] = ["Choose at least one of your classes."] });

    public static Error LinkText() =>
        Error.Validation(new Dictionary<string, string[]> { ["linkText"] = [$"Write the link, {ConceptCatalog.MinLink} to {ConceptCatalog.MaxLink} characters."] });

    public static Error Grade() => Error.Validation(new Dictionary<string, string[]> { ["grade"] = ["Choose one of the grades you teach."] });
}

/// <param name="Available">The teacher can use it now (Status "Open").</param>
/// <param name="Status">"Open"; "Locked" until the teacher publishes the video before it; "ComingSoon" while it has no transcript.</param>
public sealed record ConceptVideoDto(Guid Id, string Key, string Title, string VideoUrl, int Minutes, bool Available, string Status);

public sealed record ConceptClassDto(Guid Id, string Name, int Grade);

/// <param name="Subjects">The teacher's subjects: the ones they can link a video to.</param>
/// <param name="Xp">What a full Quick Check is worth to a student (the XP rule × the questions).</param>
/// <param name="Lessons">The teacher's published lessons, newest first ("Recently linked").</param>
public sealed record ConceptVideosPageDto(
    IReadOnlyList<ConceptVideoDto> Videos, IReadOnlyList<SchoolSubject> Subjects, IReadOnlyList<int> Grades, IReadOnlyList<ConceptClassDto> Classes,
    int Xp, IReadOnlyList<TeacherConceptLessonDto> Lessons);

/// <param name="Title">"What it is", "How it works" or "Where it's used" (English; the page translates it).</param>
public sealed record SummaryPointDto(string Title, string Text);

public sealed record ConceptSummaryDto(Guid VideoId, string Language, IReadOnlyList<SummaryPointDto> Points);

/// <param name="Grade">One of the teacher's grades; their first grade when empty.</param>
/// <param name="Avoid">The ideas already shown, for "Suggest new ideas".</param>
public sealed record ConceptIdeasRequest(SchoolSubject? Subject, int? Grade = null, string? Language = null, IReadOnlyList<string>? Avoid = null);

public sealed record ConceptIdeasDto(Guid VideoId, SchoolSubject Subject, int Grade, IReadOnlyList<string> Ideas);

/// <param name="FromAi">The link is one of the AI's ideas (false: the teacher wrote it).</param>
public sealed record ApproveConceptLinkRequest(SchoolSubject? Subject, string? LinkText, bool FromAi = false, int? Grade = null, string? Language = null);

public sealed record PublishConceptLessonRequest(IReadOnlyList<Guid>? ClassIds);

public sealed record TeacherConceptQuestionDto(string Question, IReadOnlyList<string> Options, int AnswerIndex, string Explanation);

/// <param name="Answered">Students who did the Quick Check.</param>
public sealed record TeacherConceptLessonDto(
    Guid Id, ConceptVideoDto Video, SchoolSubject Subject, int Grade, string Language, IReadOnlyList<SummaryPointDto> Summary, string LinkText,
    bool FromAi, IReadOnlyList<TeacherConceptQuestionDto> Questions, int Xp, bool Published, IReadOnlyList<ConceptClassDto> Classes, int Answered,
    DateTime CreatedUtc, DateTime? PublishedUtc);

public sealed record ConceptQuestionDto(string Question, IReadOnlyList<string> Options);

public sealed record ConceptCheckResultDto(
    int Correct, int Total, IReadOnlyList<int> Answers, IReadOnlyList<int> RightAnswers, IReadOnlyList<string> Explanations, int XpAwarded);

/// <param name="MyResult">Null until the student answers the Quick Check.</param>
public sealed record StudentConceptLessonDto(
    Guid Id, ConceptVideoDto Video, SchoolSubject Subject, string TeacherName, string Language, IReadOnlyList<SummaryPointDto> Summary,
    string LinkText, IReadOnlyList<ConceptQuestionDto> Questions, int Xp, ConceptCheckResultDto? MyResult, DateTime PublishedUtc);

public sealed record CheckConceptLessonRequest(IReadOnlyList<int>? Answers);

public static class ConceptCatalog
{
    public const int Questions = 2;
    public const int MinLink = 10;
    public const int MaxLink = 1000;

    /// <summary>The Quick Check gives this XP rule's points per right answer (the admin's rulebook: "Linked video Quick Check").</summary>
    public const XpReason Reason = XpReason.VideoLinkChecked;

    private static readonly string[] PointTitles = ["What it is", "How it works", "Where it's used"];

    private const string ComputerVisionTranscript = """
        Have you ever unlocked a phone just by looking at it? That is computer vision: the part of artificial intelligence
        that lets computers understand pictures and videos the way people do.
        It starts with a camera. Light from the scene passes through the lens, which focuses it onto a sensor, and the
        sensor turns the picture into a grid of tiny squares called pixels. Every pixel is just numbers: how much red, green
        and blue it has. So to a computer, a photo is a big table of numbers.
        A model is trained on thousands of labelled pictures. It learns to find patterns in those numbers: first simple ones
        like edges and colours, then shapes, and finally whole objects like a face, a car or a leaf. When it sees a new
        picture, it compares what it finds with what it learned and says what is in the picture.
        Computer vision is all around us: face unlock on phones, self-driving cars that see the road and people crossing,
        doctors who use it to read X-rays and medical scans, and farmers who spot plant diseases from a photo of a leaf.
        It is a bit like our own eyes and brain: the eye collects the light, and the brain recognizes what we are looking at.
        """;

    private const string MachineLearningTranscript = """
        How does your phone know which videos you will like, or your email know which messages are spam? Nobody wrote a rule
        for every case. The computer learned from examples. That is machine learning.
        In normal programming, a person writes the rules. In machine learning, we give the computer lots of examples with the
        right answers, called training data, and it finds the rules by itself. To teach it to tell cats from dogs, we show it
        thousands of labelled photos. To predict the price of a house, we give it the size, the area and the real prices.
        Learning works like practice. The model makes a guess, compares it with the right answer and measures how wrong it
        was. Then it changes its numbers a little to be less wrong next time, and repeats this thousands of times. Finding the
        pattern is a lot like drawing the best line through points on a graph.
        Then we test it on examples it has never seen. If it only memorized the training data, it fails the test; a good model
        has learned the pattern. More data and better examples usually make better guesses, but biased data makes biased guesses.
        Machine learning is behind movie suggestions, spam filters, weather forecasts, translation apps, and doctors who use it
        to spot illnesses early.
        """;

    private const string ChatbotsTranscript = """
        You type a question and a chatbot answers in full sentences. How does a computer do that? With a language model.
        A language model is trained on a huge amount of text: books, websites and articles. While training, it plays one game
        again and again: guess the next word. "The sky is ..." - blue. After billions of guesses it learns grammar, facts and
        how ideas connect.
        The computer does not read words the way we do. It breaks the text into small pieces called tokens and turns each one
        into numbers. The model uses probability: for every next token it calculates which one is most likely, picks one, adds
        it, and repeats. That is how a whole answer is written one piece at a time.
        To be a helpful chatbot, it is then trained with examples of good conversations and feedback from people, so it follows
        instructions and answers politely.
        But a chatbot does not really know things the way people do. It can sound sure and still be wrong, so we check
        important facts. It also should not be given private information.
        Chatbots help with homework explanations, customer service, translation and writing, and they are best used as a helper
        that we think alongside, not as a replacement for thinking.
        """;

    /// <summary>
    /// The videos of the page's design, in the order the teacher opens them; added on first use. A transcript is only filled in
    /// where a row has none, so the team's own transcripts are never overwritten.
    /// </summary>
    private static readonly ConceptVideo[] Defaults =
    [
        new() { Key = "computer-vision", Title = "Computer Vision", VideoUrl = "https://www.youtube.com/watch?v=-4E2-0sxVUM", Minutes = 3,
                Transcript = ComputerVisionTranscript.Trim(), IsAvailable = true, Order = 1 },
        new() { Key = "machine-learning", Title = "Machine Learning Basics", VideoUrl = "https://www.youtube.com/watch?v=jVwvnWRYcdk", Minutes = 4,
                Transcript = MachineLearningTranscript.Trim(), IsAvailable = true, Order = 2 },
        new() { Key = "chatbots", Title = "Chatbots & Language Models", VideoUrl = "https://www.youtube.com/watch?v=puB-4LuRNys", Minutes = 4,
                Transcript = ChatbotsTranscript.Trim(), IsAvailable = true, Order = 3 },
    ];

    /// <summary>New rows of the default videos (the showcase seed gives them its own ids).</summary>
    public static IReadOnlyList<ConceptVideo> NewDefaults(DateTime now) => Defaults.Select(d => new ConceptVideo
    {
        Key = d.Key, Title = d.Title, VideoUrl = d.VideoUrl, Minutes = d.Minutes, Transcript = d.Transcript,
        IsAvailable = d.IsAvailable, Order = d.Order, UpdatedUtc = now,
    }).ToList();

    public static async Task<IReadOnlyList<ConceptVideo>> LoadAsync(ITeachingAiRepository repo, TimeProvider clock, CancellationToken cancellationToken)
    {
        var videos = await repo.GetConceptVideosAsync(cancellationToken);
        var now = clock.GetUtcNow().UtcDateTime;
        var defaults = NewDefaults(now);
        var missing = defaults.Where(d => videos.All(v => v.Key != d.Key)).ToList();
        var noTranscript = videos.Where(v => string.IsNullOrWhiteSpace(v.Transcript)).ToList();
        foreach (var video in noTranscript)
            if (defaults.FirstOrDefault(d => d.Key == video.Key && d.Transcript.Length > 0) is { } d)
            {
                video.Transcript = d.Transcript;
                video.IsAvailable = true;
                video.UpdatedUtc = now;
            }
        if (missing.Count == 0 && noTranscript.Count == 0) return videos;
        foreach (var video in missing) repo.Add(video);
        await repo.SaveAsync(cancellationToken);
        return await repo.GetConceptVideosAsync(cancellationToken);
    }

    public static string Language(string? language) => language?.Trim().ToLowerInvariant() == "en" ? "en" : "ar";

    public static bool HasContent(ConceptVideo v) => v.IsAvailable && !string.IsNullOrWhiteSpace(v.Transcript);

    /// <summary>
    /// For one teacher: the first video with a transcript is open, and each next one opens once the teacher published a lesson
    /// on the one before it. Videos without a transcript are "coming soon" and do not hold the others back.
    /// </summary>
    public static IReadOnlyDictionary<Guid, string> Statuses(IReadOnlyList<ConceptVideo> videos, IReadOnlyCollection<Guid> publishedVideoIds)
    {
        var statuses = new Dictionary<Guid, string>();
        var previousDone = true;
        foreach (var v in videos.OrderBy(v => v.Order))
        {
            if (!HasContent(v))
            {
                statuses[v.Id] = "ComingSoon";
                continue;
            }
            statuses[v.Id] = previousDone ? "Open" : "Locked";
            previousDone = publishedVideoIds.Contains(v.Id);
        }
        return statuses;
    }

    /// <summary>Null when the teacher may use the video, else why not.</summary>
    public static async Task<Error?> CannotUseAsync(
        ConceptVideo video, IReadOnlyList<ConceptVideo> videos, Guid teacherId, ITeachingAiRepository repo, CancellationToken cancellationToken)
    {
        if (!HasContent(video)) return ConceptErrors.ComingSoon;
        var done = (await repo.GetConceptLessonsByTeacherAsync(teacherId, cancellationToken))
            .Where(l => l.PublishedUtc is not null).Select(l => l.ConceptVideoId).ToHashSet();
        return Statuses(videos, done)[video.Id] == "Open" ? null : ConceptErrors.Locked;
    }

    /// <summary>The video with its status for the teacher, or (students, lessons) "Open" when it has content.</summary>
    public static ConceptVideoDto Dto(ConceptVideo v, string? status = null)
    {
        status ??= HasContent(v) ? "Open" : "ComingSoon";
        return new(v.Id, v.Key, v.Title, v.VideoUrl, v.Minutes, status == "Open", status);
    }

    public static ConceptClassDto Dto(SchoolClass c) => new(c.Id, c.Name, c.Grade);

    public static IReadOnlyList<SummaryPointDto> Points(IReadOnlyList<string> summary) =>
        summary.Take(PointTitles.Length).Select((text, i) => new SummaryPointDto(PointTitles[i], text)).ToList();

    /// <summary>The kept summary, or the AI's (once per video and language). Null when the AI cannot answer.</summary>
    public static async Task<IReadOnlyList<string>?> SummaryAsync(
        ConceptVideo video, string language, ITeachingAiRepository repo, ITeachingAiClient ai, TimeProvider clock, CancellationToken cancellationToken)
    {
        var kept = language == "en" ? video.SummaryEnJson : video.SummaryArJson;
        if (kept is not null) return TeachingJson.Read<List<string>>(kept);
        var result = await ai.VideoSummaryAsync(video.Title, video.Transcript, language, cancellationToken);
        if (!result.Succeeded) return null;
        List<string> summary = [result.Value!.WhatItIs.Trim(), result.Value.HowItWorks.Trim(), result.Value.WhereUsed.Trim()];
        if (language == "en") video.SummaryEnJson = TeachingJson.Write(summary);
        else video.SummaryArJson = TeachingJson.Write(summary);
        video.UpdatedUtc = clock.GetUtcNow().UtcDateTime;
        await repo.SaveAsync(cancellationToken);
        return summary;
    }

    public static async Task<IReadOnlyList<TeacherConceptLessonDto>> TeacherDtosAsync(
        ITeachingAiRepository repo, IReadOnlyList<ConceptLesson> lessons, IReadOnlyList<ConceptVideo> videos, IReadOnlyList<SchoolClass> classes,
        int xpPerAnswer, CancellationToken cancellationToken)
    {
        var ids = lessons.Select(l => l.Id).ToList();
        var byVideo = videos.ToDictionary(v => v.Id);
        var classById = classes.ToDictionary(c => c.Id);
        var lessonClasses = (await repo.GetConceptLessonClassesAsync(ids, cancellationToken)).ToLookup(c => c.LessonId, c => c.ClassId);
        var answered = await repo.CountConceptChecksAsync(ids, cancellationToken);
        return lessons.Where(l => byVideo.ContainsKey(l.ConceptVideoId)).Select(l =>
        {
            var questions = TeachingJson.Read<List<QuizQuestion>>(l.QuestionsJson);
            return new TeacherConceptLessonDto(l.Id, Dto(byVideo[l.ConceptVideoId], "Open"), l.Subject, l.Grade, l.Language,
                Points(TeachingJson.Read<List<string>>(l.SummaryJson)), l.LinkText, l.FromAi,
                questions.Select(q => new TeacherConceptQuestionDto(q.Question, q.Options, q.AnswerIndex, q.Explanation)).ToList(),
                questions.Count * xpPerAnswer, l.PublishedUtc is not null,
                lessonClasses[l.Id].Where(classById.ContainsKey).Select(id => Dto(classById[id])).OrderBy(c => c.Name).ToList(),
                answered.GetValueOrDefault(l.Id), l.CreatedUtc, l.PublishedUtc);
        }).ToList();
    }

    public static ConceptCheckResultDto Result(ConceptLessonCheck check, IReadOnlyList<QuizQuestion> questions) =>
        new(check.Correct, check.Total, TeachingJson.Read<List<int>>(check.AnswersJson), questions.Select(q => q.AnswerIndex).ToList(),
            questions.Select(q => q.Explanation).ToList(), check.XpAwarded);
}

/// <summary>The page: the videos, the teacher's subjects, grades and classes, and their published lessons.</summary>
public sealed class GetConceptVideosHandler(TeacherScopeLoader scopes, ITeachingAiRepository repo, IXpRules xpRules, TimeProvider clock)
{
    public async Task<Result<ConceptVideosPageDto>> HandleAsync(CancellationToken cancellationToken)
    {
        var scope = await scopes.LoadAsync(cancellationToken);
        if (!scope.IsSuccess) return scope.Error!;
        var (teacher, classes) = (scope.Value!.Teacher, scope.Value.Classes);
        var videos = await ConceptCatalog.LoadAsync(repo, clock, cancellationToken);
        var perAnswer = await xpRules.RulePointsAsync(ConceptCatalog.Reason, cancellationToken);
        var published = (await repo.GetConceptLessonsByTeacherAsync(teacher.Id, cancellationToken)).Where(l => l.PublishedUtc is not null)
            .OrderByDescending(l => l.PublishedUtc).ToList();
        var statuses = ConceptCatalog.Statuses(videos, published.Select(l => l.ConceptVideoId).ToHashSet());
        return new ConceptVideosPageDto(videos.Select(v => ConceptCatalog.Dto(v, statuses[v.Id])).ToList(), teacher.SubjectList(), teacher.GradeList(),
            classes.OrderBy(c => c.Grade).ThenBy(c => c.Name).Select(ConceptCatalog.Dto).ToList(), ConceptCatalog.Questions * perAnswer,
            await ConceptCatalog.TeacherDtosAsync(repo, published, videos, classes, perAnswer, cancellationToken));
    }
}

/// <summary>Step 1: the video's summary in 3 points, written by the AI the first time and kept.</summary>
public sealed class GetConceptSummaryHandler(TeacherScopeLoader scopes, ITeachingAiRepository repo, ITeachingAiClient ai, TimeProvider clock)
{
    public async Task<Result<ConceptSummaryDto>> HandleAsync(Guid videoId, string? language, CancellationToken cancellationToken)
    {
        var scope = await scopes.LoadAsync(cancellationToken);
        if (!scope.IsSuccess) return scope.Error!;
        var videos = await ConceptCatalog.LoadAsync(repo, clock, cancellationToken);
        var video = videos.SingleOrDefault(v => v.Id == videoId);
        if (video is null) return ConceptErrors.VideoNotFound;
        if (await ConceptCatalog.CannotUseAsync(video, videos, scope.Value!.Teacher.Id, repo, cancellationToken) is { } error) return error;
        var lang = ConceptCatalog.Language(language);
        var summary = await ConceptCatalog.SummaryAsync(video, lang, repo, ai, clock, cancellationToken);
        if (summary is null) return TeachingAiErrors.AiUnavailable;
        return new ConceptSummaryDto(video.Id, lang, ConceptCatalog.Points(summary));
    }
}

/// <summary>Step 2: 3 ideas to link the summary to one of the teacher's subjects, for their grade.</summary>
public sealed class SuggestConceptIdeasHandler(TeacherScopeLoader scopes, ITeachingAiRepository repo, ITeachingAiClient ai, TimeProvider clock)
{
    public async Task<Result<ConceptIdeasDto>> HandleAsync(Guid videoId, ConceptIdeasRequest request, CancellationToken cancellationToken)
    {
        var scope = await scopes.LoadAsync(cancellationToken);
        if (!scope.IsSuccess) return scope.Error!;
        var teacher = scope.Value!.Teacher;
        if (request.Subject is not { } subject || !teacher.SubjectList().Contains(subject)) return TeachingErrors.NotYourSubject("subject");
        var grade = request.Grade ?? teacher.GradeList().FirstOrDefault();
        if (request.Grade is not null && !teacher.GradeList().Contains(grade)) return ConceptErrors.Grade();
        var videos = await ConceptCatalog.LoadAsync(repo, clock, cancellationToken);
        var video = videos.SingleOrDefault(v => v.Id == videoId);
        if (video is null) return ConceptErrors.VideoNotFound;
        if (await ConceptCatalog.CannotUseAsync(video, videos, teacher.Id, repo, cancellationToken) is { } error) return error;

        var lang = ConceptCatalog.Language(request.Language);
        var summary = await ConceptCatalog.SummaryAsync(video, lang, repo, ai, clock, cancellationToken);
        if (summary is null) return TeachingAiErrors.AiUnavailable;
        var avoid = (request.Avoid ?? []).Where(i => !string.IsNullOrWhiteSpace(i)).Select(i => i.Trim()).Where(i => i.Length <= 400).Take(12).ToList();
        var ideas = await ai.LinkIdeasAsync(video.Title, summary, subject.ToString(), grade == 0 ? null : grade, avoid, lang, cancellationToken);
        if (!ideas.Succeeded) return TeachingAiErrors.AiUnavailable;
        return new ConceptIdeasDto(video.Id, subject, grade, ideas.Value!.Select(i => i.Trim()).Where(i => i.Length > 0).Take(3).ToList());
    }
}

/// <summary>
/// Step 3: the teacher approves an idea or writes their own link; the AI writes the 2-question Quick Check and the lesson is
/// kept as a draft for the preview. A new approval replaces the teacher's earlier draft of the same video.
/// </summary>
public sealed class ApproveConceptLinkHandler(
    TeacherScopeLoader scopes, ITeachingAiRepository repo, ITeachingAiClient ai, IXpRules xpRules, IUnitOfWork unitOfWork, TimeProvider clock)
{
    public async Task<Result<TeacherConceptLessonDto>> HandleAsync(Guid videoId, ApproveConceptLinkRequest request, CancellationToken cancellationToken)
    {
        var scope = await scopes.LoadAsync(cancellationToken);
        if (!scope.IsSuccess) return scope.Error!;
        var teacher = scope.Value!.Teacher;
        if (request.Subject is not { } subject || !teacher.SubjectList().Contains(subject)) return TeachingErrors.NotYourSubject("subject");
        var link = request.LinkText?.Trim() ?? "";
        if (link.Length is < ConceptCatalog.MinLink or > ConceptCatalog.MaxLink) return ConceptErrors.LinkText();
        var grade = request.Grade ?? teacher.GradeList().FirstOrDefault();
        if (request.Grade is not null && !teacher.GradeList().Contains(grade)) return ConceptErrors.Grade();
        var videos = await ConceptCatalog.LoadAsync(repo, clock, cancellationToken);
        var video = videos.SingleOrDefault(v => v.Id == videoId);
        if (video is null) return ConceptErrors.VideoNotFound;
        if (await ConceptCatalog.CannotUseAsync(video, videos, teacher.Id, repo, cancellationToken) is { } error) return error;

        var lang = ConceptCatalog.Language(request.Language);
        var summary = await ConceptCatalog.SummaryAsync(video, lang, repo, ai, clock, cancellationToken);
        if (summary is null) return TeachingAiErrors.AiUnavailable;
        var quiz = await ai.ConceptQuickCheckAsync(video.Title, summary, subject.ToString(), link, grade == 0 ? null : grade,
            ConceptCatalog.Questions, lang, cancellationToken);
        var questions = quiz.Succeeded
            ? quiz.Value!.Where(q => q.Options.Count >= 2 && q.AnswerIndex >= 0 && q.AnswerIndex < q.Options.Count).Take(ConceptCatalog.Questions).ToList()
            : [];
        if (questions.Count == 0) return TeachingAiErrors.AiUnavailable;

        foreach (var draft in (await repo.GetConceptLessonsByTeacherAsync(teacher.Id, cancellationToken))
                     .Where(l => l.ConceptVideoId == video.Id && l.PublishedUtc is null))
            repo.Remove(draft);
        var lesson = new ConceptLesson
        {
            TeacherId = teacher.Id, SchoolId = teacher.SchoolId, ConceptVideoId = video.Id, Subject = subject, Grade = grade, Language = lang,
            SummaryJson = TeachingJson.Write(summary), LinkText = link, FromAi = request.FromAi, QuestionsJson = TeachingJson.Write(questions),
            CreatedUtc = clock.GetUtcNow().UtcDateTime,
        };
        repo.Add(lesson);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        var perAnswer = await xpRules.RulePointsAsync(ConceptCatalog.Reason, cancellationToken);
        return (await ConceptCatalog.TeacherDtosAsync(repo, [lesson], videos, scope.Value.Classes, perAnswer, cancellationToken))[0];
    }
}

/// <summary>Step 4: the lesson goes to some of the teacher's classes (publishing again changes the classes).</summary>
public sealed class PublishConceptLessonHandler(
    TeacherScopeLoader scopes, ITeachingAiRepository repo, IXpRules xpRules, IUnitOfWork unitOfWork, TimeProvider clock)
{
    public async Task<Result<TeacherConceptLessonDto>> HandleAsync(Guid lessonId, PublishConceptLessonRequest request, CancellationToken cancellationToken)
    {
        var scope = await scopes.LoadAsync(cancellationToken);
        if (!scope.IsSuccess) return scope.Error!;
        var lesson = await repo.FindConceptLessonAsync(lessonId, cancellationToken);
        if (lesson is null || lesson.TeacherId != scope.Value!.Teacher.Id) return ConceptErrors.LessonNotFound;
        var mine = scope.Value.Classes.Select(c => c.Id).ToHashSet();
        var classIds = (request.ClassIds ?? []).Distinct().ToList();
        if (classIds.Count == 0 || classIds.Any(id => !mine.Contains(id))) return ConceptErrors.ChooseClass;

        var current = await repo.GetConceptLessonClassesAsync([lesson.Id], cancellationToken);
        foreach (var row in current.Where(r => !classIds.Contains(r.ClassId))) repo.Remove(row);
        foreach (var id in classIds.Where(id => current.All(r => r.ClassId != id))) repo.Add(new ConceptLessonClass { LessonId = lesson.Id, ClassId = id });
        lesson.PublishedUtc ??= clock.GetUtcNow().UtcDateTime;
        await unitOfWork.SaveChangesAsync(cancellationToken);

        var videos = await ConceptCatalog.LoadAsync(repo, clock, cancellationToken);
        var perAnswer = await xpRules.RulePointsAsync(ConceptCatalog.Reason, cancellationToken);
        return (await ConceptCatalog.TeacherDtosAsync(repo, [lesson], videos, scope.Value.Classes, perAnswer, cancellationToken))[0];
    }
}

public sealed class DeleteConceptLessonHandler(ICurrentTeacher teacher, ITeachingAiRepository repo, IUnitOfWork unitOfWork)
{
    public async Task<Result<bool>> HandleAsync(Guid lessonId, CancellationToken cancellationToken)
    {
        var lesson = await repo.FindConceptLessonAsync(lessonId, cancellationToken);
        if (lesson is null || lesson.TeacherId != teacher.Id) return ConceptErrors.LessonNotFound;
        repo.Remove(lesson);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return true;
    }
}

/// <summary>Step 5: the lessons published to the student's classes, with their result once answered.</summary>
public sealed class GetStudentConceptLessonsHandler(
    ICurrentStudent current, ITeachingRepository teaching, ITeachingAiRepository repo, IXpRules xpRules, TimeProvider clock)
{
    public async Task<Result<IReadOnlyList<StudentConceptLessonDto>>> HandleAsync(CancellationToken cancellationToken)
    {
        var classIds = (await teaching.GetStudentClassesAsync(current.Id, cancellationToken))
            .Where(x => x.Status == ClassMembershipStatus.Active).Select(x => x.Class.Id).ToList();
        if (classIds.Count == 0) return new List<StudentConceptLessonDto>();
        var lessons = await repo.GetPublishedConceptLessonsAsync(classIds, cancellationToken);
        var videos = (await ConceptCatalog.LoadAsync(repo, clock, cancellationToken)).ToDictionary(v => v.Id);
        var names = await repo.GetUserNamesAsync(lessons.Select(l => l.TeacherId).Distinct().ToList(), cancellationToken);
        var checks = (await repo.GetConceptChecksAsync(current.Id, lessons.Select(l => l.Id).ToList(), cancellationToken)).ToDictionary(c => c.LessonId);
        var perAnswer = await xpRules.RulePointsAsync(ConceptCatalog.Reason, cancellationToken);
        return lessons.Where(l => videos.ContainsKey(l.ConceptVideoId)).Select(l =>
        {
            var questions = TeachingJson.Read<List<QuizQuestion>>(l.QuestionsJson);
            return new StudentConceptLessonDto(l.Id, ConceptCatalog.Dto(videos[l.ConceptVideoId], "Open"), l.Subject, names.GetValueOrDefault(l.TeacherId) ?? "",
                l.Language, ConceptCatalog.Points(TeachingJson.Read<List<string>>(l.SummaryJson)), l.LinkText,
                questions.Select(q => new ConceptQuestionDto(q.Question, q.Options)).ToList(), questions.Count * perAnswer,
                checks.TryGetValue(l.Id, out var c) ? ConceptCatalog.Result(c, questions) : null, l.PublishedUtc!.Value);
        }).ToList();
    }
}

/// <summary>The Quick Check: once per student; the XP rule's points for each right answer, once.</summary>
public sealed class CheckConceptLessonHandler(
    ICurrentStudent current, ITeachingRepository teaching, ITeachingAiRepository repo, IUnitOfWork unitOfWork, IXpRules xpRules, TimeProvider clock)
{
    public async Task<Result<ConceptCheckResultDto>> HandleAsync(Guid lessonId, CheckConceptLessonRequest request, CancellationToken cancellationToken)
    {
        var student = await repo.FindStudentAsync(current.Id, cancellationToken);
        var lesson = await repo.FindConceptLessonAsync(lessonId, cancellationToken);
        if (student is null || lesson?.PublishedUtc is null) return ConceptErrors.LessonNotFound;
        var classIds = (await teaching.GetStudentClassesAsync(student.Id, cancellationToken))
            .Where(x => x.Status == ClassMembershipStatus.Active).Select(x => x.Class.Id).ToHashSet();
        if (!(await repo.GetConceptLessonClassesAsync([lesson.Id], cancellationToken)).Any(c => classIds.Contains(c.ClassId)))
            return ConceptErrors.LessonNotFound;
        if ((await repo.GetConceptChecksAsync(student.Id, [lesson.Id], cancellationToken)).Count > 0) return TeachingAiErrors.AlreadyAnswered;
        var questions = TeachingJson.Read<List<QuizQuestion>>(lesson.QuestionsJson);
        var answers = request.Answers ?? [];
        if (answers.Count != questions.Count) return TeachingAiErrors.WrongAnswerCount;

        var now = clock.GetUtcNow().UtcDateTime;
        var correct = questions.Where((q, i) => q.AnswerIndex == answers[i]).Count();
        var points = 0;
        if (correct > 0 && !await repo.HasXpAsync(student.Id, ConceptCatalog.Reason, lesson.Id, cancellationToken))
        {
            points = correct * await xpRules.PointsAsync(student.Id, ConceptCatalog.Reason, cancellationToken);
            if (points > 0) repo.Add(student.AwardXp(ConceptCatalog.Reason, lesson.Id, points, now));
        }
        var check = new ConceptLessonCheck
        {
            LessonId = lesson.Id, StudentId = student.Id, Correct = correct, Total = questions.Count, AnswersJson = TeachingJson.Write(answers),
            XpAwarded = points, AnsweredUtc = now,
        };
        repo.Add(check);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return ConceptCatalog.Result(check, questions);
    }
}
