using System.Text;
using System.Text.RegularExpressions;
using JuniorHub.Application.Abstractions;
using JuniorHub.Application.Common;
using JuniorHub.Application.Teachers;
using JuniorHub.Domain.Enums;
using JuniorHub.Domain.Teaching;
using Microsoft.Extensions.Options;

namespace JuniorHub.Application.TeachingAi;

/// <summary>A grammar topic of the coach's list, with the roles its practice sentences use.</summary>
public sealed record GrammarTopic(string Key, string TitleAr, string TitleEn, IReadOnlyList<string> Roles);

/// <summary>
/// "مدرّب النحو" (review notes of 25 Oct 2026). Idea 1: a teacher or student photographs a passage, the AI reads and parses
/// it, and a teacher reviews it before their students see it. Idea 2: the student picks a topic; the coach explains it in
/// 3-4 points with 2 solved sentences, gives a new sentence to parse word by word (XP and a harder one when right; what,
/// why and guiding questions when wrong), then a 5-question Quick Check sets the topic's level.
/// </summary>
public static class GrammarTopics
{
    /// <summary>
    /// The default topics; the roles are the role names of the Nahw Coach engine (AI service teaching/nahw/catalog.py),
    /// so the choices a student sees match what the AI answers.
    /// </summary>
    public static readonly IReadOnlyList<GrammarTopic> All =
    [
        new("mubtada", "المبتدأ والخبر", "Subject and predicate", ["مبتدأ", "خبر"]),
        new("kana", "كان وأخواتها", "Kana and its sisters", ["فعل ناسخ", "اسم كان", "خبر كان"]),
        new("inna", "إنّ وأخواتها", "Inna and its sisters", ["حرف ناسخ", "اسم إنّ", "خبر إنّ"]),
        new("fail", "الفاعل ونائب الفاعل", "The doer and its deputy", ["فعل ماضٍ", "فاعل", "نائب فاعل"]),
        new("mafool", "المفعول به", "The direct object", ["فعل ماضٍ", "فاعل", "مفعول به"]),
        new("jar", "الجار والمجرور", "Prepositions", ["حرف جر", "اسم مجرور"]),
        new("idafa", "المضاف إليه", "The possessive", ["مضاف إليه", "مبتدأ", "خبر", "فاعل"]),
        new("tawabi", "النعت والتوكيد والبدل", "Adjective, emphasis and apposition", ["نعت", "توكيد", "بدل"]),
    ];

    /// <summary>The roles the first topics were saved with (25 Oct 2026), before the Nahw Coach names.</summary>
    public static readonly IReadOnlyDictionary<string, string> OldRoles = new Dictionary<string, string>
    {
        ["kana"] = "فعل ماض ناقص,اسم كان,خبر كان",
        ["inna"] = "حرف توكيد ونصب,اسم إنّ,خبر إنّ",
        ["fail"] = "فعل,فاعل,نائب فاعل",
        ["mafool"] = "فعل,فاعل,مفعول به",
        ["idafa"] = "مضاف,مضاف إليه",
    };

    public static GrammarTopic? Find(string key) => All.FirstOrDefault(t => t.Key == key.Trim().ToLowerInvariant());
}

public static class GrammarStatus
{
    public const string New = "New";
    public const string Practicing = "Practicing";
    public const string Mastered = "Mastered";
    public const int QuickCheckQuestions = 5;
    public const int MasteredFrom = 4;
}

public static class GrammarErrors
{
    public static readonly Error TopicNotFound = new("TOPIC_NOT_FOUND", "We could not find this topic.", ErrorType.NotFound);
    public static readonly Error ExerciseNotFound = new("EXERCISE_NOT_FOUND", "We could not find this exercise.", ErrorType.NotFound);
    public static readonly Error PassageNotFound = new("PASSAGE_NOT_FOUND", "We could not find this passage.", ErrorType.NotFound);
    public static readonly Error AnswerEveryWord = new("ANSWER_EVERY_WORD", "Choose the role of every word.", ErrorType.Validation);
    public static readonly Error NothingToRead = new("PASSAGE_EMPTY", "Add a photo of the passage or type it.", ErrorType.Validation);
    public static readonly Error ImageTooLarge = new("IMAGE_TOO_LARGE", "The photo is too large. Use one under 5 MB.", ErrorType.Validation);
}

/// <summary>Compares roles the way a teacher would: without diacritics, alef forms or extra spaces.</summary>
public static partial class ArabicText
{
    [GeneratedRegex("[ً-ْٰـ]")]
    private static partial Regex Marks();

    [GeneratedRegex("\\s+")]
    private static partial Regex Spaces();

    public static string Normalize(string text)
    {
        var s = Marks().Replace(text ?? "", "");
        s = new StringBuilder(s).Replace('أ', 'ا').Replace('إ', 'ا').Replace('آ', 'ا').Replace('ى', 'ي').ToString();
        return Spaces().Replace(s, " ").Trim();
    }

    public static bool Same(string a, string b) => Normalize(a) == Normalize(b);
}

// ---------- DTOs ----------

/// <param name="Notes">The short notes under the video ("ملاحظات مهمة").</param>
public sealed record GrammarTopicDto(
    string Key, string TitleAr, string TitleEn, string Status, int RightSentences, int? QuickCheckScore, int Order, string? DescriptionAr,
    string? VideoUrl, IReadOnlyList<string> Notes, IReadOnlyList<string> Roles);

public sealed record PracticeWordDto(int Index, string Word, IReadOnlyList<string> Options);

/// <summary>A sentence to parse: the words and the roles to choose from (the right ones stay on the server).</summary>
public sealed record PracticeDto(Guid ExerciseId, string Text, IReadOnlyList<PracticeWordDto> Words);

public sealed record GrammarLessonDto(string TopicKey, string TopicTitle, IReadOnlyList<LessonPoint> Points, IReadOnlyList<ParsedSentence> Examples, PracticeDto Practice);

public sealed record AnswerSentenceRequest(IReadOnlyList<string>? Answers);

public sealed record CheckedWordDto(string Word, string Given, string Expected, bool Right, string Case, string Sign, string Explanation, string Color);

/// <param name="Feedback">For each wrong word: what, why and guiding questions; null when all are right.</param>
/// <param name="Next">A harder sentence after a right answer, or a similar one to try again.</param>
public sealed record SentenceResultDto(bool Correct, IReadOnlyList<CheckedWordDto> Words, IReadOnlyList<FeedbackItem>? Feedback, int XpAwarded, string Status, PracticeDto? Next);

public sealed record GrammarQuizQuestionDto(string Question, IReadOnlyList<string> Options);

public sealed record GrammarQuizDto(Guid ExerciseId, string TopicKey, IReadOnlyList<GrammarQuizQuestionDto> Questions);

public sealed record AnswerQuizRequest(IReadOnlyList<int>? Answers);

public sealed record GrammarQuizResultDto(int Correct, int Total, IReadOnlyList<int> RightAnswers, IReadOnlyList<string> Explanations, int XpAwarded, string Status);

public sealed record GrammarPassageDto(
    Guid Id, string Title, string SourceText, IReadOnlyList<ParsedSentence> Sentences, bool ByTeacher, bool IsPublished, int? Grade,
    DateTime CreatedUtc, DateTime? PublishedUtc);

/// <param name="ImageBase64">A photo of the passage (PNG, JPEG or WebP, under 5 MB); or send <paramref name="Text"/>.</param>
public sealed record AddPassageRequest(string? Title, string? Text, string? ImageBase64, string? MimeType, int? Grade);

/// <param name="Sentences">The teacher's corrected parsing; null keeps it.</param>
public sealed record UpdatePassageRequest(string? Title, IReadOnlyList<ParsedSentence>? Sentences);

internal static class Grammar
{
    private const int MaxImageChars = 7_000_000; // about 5 MB once decoded

    public static PracticeDto Practice(GrammarExercise exercise, ParsedSentence sentence, GrammarTopic topic)
    {
        var common = new[] { "حرف", "فعل", "اسم مجرور" };
        return new PracticeDto(exercise.Id, sentence.Text, sentence.Words.Select((w, i) =>
        {
            var options = new[] { w.Role }.Concat(topic.Roles).Concat(sentence.Words.Select(x => x.Role)).Concat(common)
                .DistinctBy(ArabicText.Normalize).Take(5).OrderBy(o => o, StringComparer.Ordinal).ToList();
            return new PracticeWordDto(i, w.Word, options);
        }).ToList());
    }

    public static GrammarExercise NewSentence(Guid studentId, GrammarTopic topic, ParsedSentence sentence, DateTime now) =>
        new() { StudentId = studentId, TopicKey = topic.Key, Kind = "Sentence", PayloadJson = TeachingJson.Write(sentence), CreatedUtc = now };

    public static async Task<GrammarProgress> ProgressAsync(ITeachingAiRepository repo, Guid studentId, GrammarTopic topic, DateTime now, CancellationToken ct)
    {
        var progress = await repo.FindProgressAsync(studentId, topic.Key, ct);
        if (progress is not null) return progress;
        progress = new GrammarProgress { StudentId = studentId, TopicKey = topic.Key, UpdatedUtc = now };
        repo.Add(progress);
        return progress;
    }

    public static GrammarPassageDto Passage(GrammarPassage p) =>
        new(p.Id, p.Title, p.SourceText, TeachingJson.Read<List<ParsedSentence>>(p.SentencesJson), p.ByTeacher, p.IsPublished, p.Grade, p.CreatedUtc, p.PublishedUtc);

    /// <summary>Reads the photo (when sent) and parses the text. Null text and image: nothing to read.</summary>
    public static async Task<Result<(string Text, IReadOnlyList<ParsedSentence> Sentences)>> ReadAsync(
        ITeachingAiClient ai, AddPassageRequest request, CancellationToken ct)
    {
        var text = request.Text?.Trim() ?? "";
        if (!string.IsNullOrWhiteSpace(request.ImageBase64))
        {
            if (request.ImageBase64.Length > MaxImageChars) return GrammarErrors.ImageTooLarge;
            var mime = request.MimeType is "image/png" or "image/jpeg" or "image/webp" ? request.MimeType : "image/jpeg";
            var read = await ai.OcrAsync(request.ImageBase64, mime, ct);
            if (!read.Succeeded) return TeachingAiErrors.AiUnavailable;
            text = read.Value!.Trim();
        }
        if (string.IsNullOrWhiteSpace(text)) return GrammarErrors.NothingToRead;
        if (text.Length > 3000) text = text[..3000];
        var parsed = await ai.ParseAsync(text, ct);
        if (!parsed.Succeeded || parsed.Value!.Count == 0) return TeachingAiErrors.AiUnavailable;
        return (text, parsed.Value);
    }
}

// ---------- Topics, lesson and sentences (student) ----------

public sealed class GetGrammarTopicsHandler(ICurrentStudent current, ITeachingAiRepository repo, TimeProvider clock)
{
    public async Task<Result<IReadOnlyList<GrammarTopicDto>>> HandleAsync(CancellationToken cancellationToken)
    {
        var progress = (await repo.GetProgressAsync(current.Id, cancellationToken)).ToDictionary(p => p.TopicKey);
        return (await GrammarCatalog.LoadEntriesAsync(repo, clock.GetUtcNow().UtcDateTime, cancellationToken)).Select(t =>
        {
            var p = progress.GetValueOrDefault(t.Key);
            return GrammarCatalog.Dto(t, p?.Status ?? GrammarStatus.New, p?.RightSentences ?? 0, p?.QuickCheckScore);
        }).ToList();
    }
}

/// <summary>Steps 2 to 4: the explanation, two solved sentences and a new sentence to parse.</summary>
public sealed class StartGrammarLessonHandler(ICurrentStudent current, ITeachingAiRepository repo, ITeachingAiClient ai, IUnitOfWork unitOfWork, TimeProvider clock)
{
    public async Task<Result<GrammarLessonDto>> HandleAsync(string topicKey, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        var topic = await GrammarCatalog.FindAsync(repo, topicKey, now, cancellationToken);
        if (topic is null) return GrammarErrors.TopicNotFound;
        var progress = await Grammar.ProgressAsync(repo, current.Id, topic, now, cancellationToken);

        var lesson = await ai.LessonAsync(topic.TitleAr, topic.Roles, progress.Difficulty, cancellationToken);
        if (!lesson.Succeeded) return TeachingAiErrors.AiUnavailable;
        var exercise = Grammar.NewSentence(current.Id, topic, lesson.Value!.Practice, now);
        repo.Add(exercise);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return new GrammarLessonDto(topic.Key, topic.TitleAr, lesson.Value.Points, lesson.Value.Examples, Grammar.Practice(exercise, lesson.Value.Practice, topic));
    }
}

/// <summary>Step 5: right → XP and a harder sentence; wrong → what, why, guiding questions and a similar sentence.</summary>
public sealed class AnswerGrammarSentenceHandler(
    ICurrentStudent current, ITeachingAiRepository repo, ITeachingAiClient ai, IUnitOfWork unitOfWork, IXpRules xpRules, TimeProvider clock)
{
    public async Task<Result<SentenceResultDto>> HandleAsync(Guid exerciseId, AnswerSentenceRequest request, CancellationToken cancellationToken)
    {
        var exercise = await repo.FindExerciseAsync(exerciseId, current.Id, cancellationToken);
        if (exercise is null || exercise.Kind != "Sentence") return GrammarErrors.ExerciseNotFound;
        if (await GrammarCatalog.FindAsync(repo, exercise.TopicKey, clock.GetUtcNow().UtcDateTime, cancellationToken, activeOnly: false) is not { } topic)
            return GrammarErrors.ExerciseNotFound;
        if (exercise.AnsweredUtc is not null) return TeachingAiErrors.AlreadyAnswered;
        var sentence = TeachingJson.Read<ParsedSentenceBox>(exercise.PayloadJson).ToSentence();
        var answers = request.Answers ?? [];
        if (answers.Count != sentence.Words.Count || answers.Any(string.IsNullOrWhiteSpace)) return GrammarErrors.AnswerEveryWord;

        var now = clock.GetUtcNow().UtcDateTime;
        var words = sentence.Words.Select((w, i) => new CheckedWordDto(w.Word, answers[i].Trim(), w.Role, ArabicText.Same(answers[i], w.Role),
            w.Case, w.Sign, w.Explanation, w.Color)).ToList();
        var right = words.All(w => w.Right);
        exercise.AnsweredUtc = now;
        exercise.Score = words.Count(w => w.Right);
        exercise.Total = words.Count;

        var progress = await Grammar.ProgressAsync(repo, current.Id, topic, now, cancellationToken);
        if (progress.Status == GrammarStatus.New) progress.Status = GrammarStatus.Practicing;
        progress.UpdatedUtc = now;

        var points = 0;
        IReadOnlyList<FeedbackItem>? feedback = null;
        ParsedSentence? next;
        if (right)
        {
            progress.RightSentences++;
            progress.Difficulty = Math.Min(5, progress.Difficulty + 1);
            var student = await repo.FindStudentAsync(current.Id, cancellationToken);
            if (student is not null && !await repo.HasXpAsync(student.Id, XpReason.GrammarSentenceRight, exercise.Id, cancellationToken))
            {
                points = await xpRules.PointsAsync(student.Id, XpReason.GrammarSentenceRight, cancellationToken);
                if (points > 0) repo.Add(student.AwardXp(XpReason.GrammarSentenceRight, exercise.Id, points, now));
            }
            var harder = await ai.LessonAsync(topic.TitleAr, topic.Roles, progress.Difficulty, cancellationToken);
            next = harder.Succeeded ? harder.Value!.Practice : null;
        }
        else
        {
            progress.WrongSentences++;
            var mistakes = words.Where(w => !w.Right).Select(w => new GrammarMistake(w.Word, w.Expected, w.Given)).ToList();
            var help = await ai.FeedbackAsync(topic.TitleAr, sentence.Text, mistakes, cancellationToken);
            feedback = help.Succeeded ? help.Value!.Items : null;
            next = help.Succeeded ? help.Value!.SimilarSentence : null;
        }

        GrammarExercise? nextExercise = null;
        if (next is { Words.Count: > 0 })
        {
            nextExercise = Grammar.NewSentence(current.Id, topic, next, now);
            repo.Add(nextExercise);
        }
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return new SentenceResultDto(right, words, feedback, points, progress.Status,
            nextExercise is null ? null : Grammar.Practice(nextExercise, next!, topic));
    }
}

/// <summary>Step 6: a 5-question Quick Check of the topic (the answers stay on the server).</summary>
public sealed class StartGrammarQuizHandler(ICurrentStudent current, ITeachingAiRepository repo, ITeachingAiClient ai, IUnitOfWork unitOfWork, TimeProvider clock)
{
    public async Task<Result<GrammarQuizDto>> HandleAsync(string topicKey, CancellationToken cancellationToken)
    {
        var topic = await GrammarCatalog.FindAsync(repo, topicKey, clock.GetUtcNow().UtcDateTime, cancellationToken);
        if (topic is null) return GrammarErrors.TopicNotFound;
        var quiz = await ai.QuickCheckAsync($"Quick Check: {topic.TitleAr}",
            $"أسئلة إعراب عن {topic.TitleAr}. المواقع: {string.Join("، ", topic.Roles)}.", GrammarStatus.QuickCheckQuestions, cancellationToken);
        if (!quiz.Succeeded || quiz.Value!.Count == 0) return TeachingAiErrors.AiUnavailable;
        var exercise = new GrammarExercise
        {
            StudentId = current.Id, TopicKey = topic.Key, Kind = "Quiz", PayloadJson = TeachingJson.Write(quiz.Value),
            CreatedUtc = clock.GetUtcNow().UtcDateTime,
        };
        repo.Add(exercise);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return new GrammarQuizDto(exercise.Id, topic.Key, quiz.Value.Select(q => new GrammarQuizQuestionDto(q.Question, q.Options)).ToList());
    }
}

/// <summary>The Quick Check's result sets the topic's status: 4 of 5 or more is Mastered.</summary>
public sealed class AnswerGrammarQuizHandler(ICurrentStudent current, ITeachingAiRepository repo, IUnitOfWork unitOfWork, IXpRules xpRules, TimeProvider clock)
{
    public async Task<Result<GrammarQuizResultDto>> HandleAsync(Guid exerciseId, AnswerQuizRequest request, CancellationToken cancellationToken)
    {
        var exercise = await repo.FindExerciseAsync(exerciseId, current.Id, cancellationToken);
        if (exercise is null || exercise.Kind != "Quiz") return GrammarErrors.ExerciseNotFound;
        if (await GrammarCatalog.FindAsync(repo, exercise.TopicKey, clock.GetUtcNow().UtcDateTime, cancellationToken, activeOnly: false) is not { } topic)
            return GrammarErrors.ExerciseNotFound;
        if (exercise.AnsweredUtc is not null) return TeachingAiErrors.AlreadyAnswered;
        var questions = TeachingJson.Read<List<QuizQuestion>>(exercise.PayloadJson);
        var answers = request.Answers ?? [];
        if (answers.Count != questions.Count) return TeachingAiErrors.WrongAnswerCount;

        var now = clock.GetUtcNow().UtcDateTime;
        var correct = questions.Where((q, i) => q.AnswerIndex == answers[i]).Count();
        exercise.AnsweredUtc = now;
        exercise.Score = correct;
        exercise.Total = questions.Count;

        var progress = await Grammar.ProgressAsync(repo, current.Id, topic, now, cancellationToken);
        progress.QuickCheckScore = correct;
        progress.Status = correct >= Math.Min(GrammarStatus.MasteredFrom, questions.Count) ? GrammarStatus.Mastered : GrammarStatus.Practicing;
        progress.UpdatedUtc = now;

        var points = 0;
        var student = await repo.FindStudentAsync(current.Id, cancellationToken);
        if (correct > 0 && student is not null && !await repo.HasXpAsync(student.Id, XpReason.GrammarQuickCheck, exercise.Id, cancellationToken))
        {
            points = correct * await xpRules.PointsAsync(student.Id, XpReason.GrammarQuickCheck, cancellationToken);
            if (points > 0) repo.Add(student.AwardXp(XpReason.GrammarQuickCheck, exercise.Id, points, now));
        }
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return new GrammarQuizResultDto(correct, questions.Count, questions.Select(q => q.AnswerIndex).ToList(),
            questions.Select(q => q.Explanation).ToList(), points, progress.Status);
    }
}

/// <summary>A parsed sentence read back from JSON (the records have no parameterless constructor).</summary>
internal sealed class ParsedSentenceBox
{
    public string Text { get; set; } = "";
    public List<ParsedWordBox> Words { get; set; } = [];
    public ParsedSentence ToSentence() => new(Text, Words.Select(w => new ParsedWord(w.Word, w.Role, w.Case, w.Sign, w.Explanation, w.Color)).ToList());
}

internal sealed class ParsedWordBox
{
    public string Word { get; set; } = "";
    public string Role { get; set; } = "";
    public string Case { get; set; } = "";
    public string Sign { get; set; } = "";
    public string Explanation { get; set; } = "";
    public string Color { get; set; } = "gray";
}

// ---------- Passages (idea 1) ----------

/// <summary>A student photographs or types a passage; the parsing is for them only.</summary>
public sealed class AddStudentPassageHandler(ICurrentStudent current, ITeachingAiRepository repo, ITeachingAiClient ai, IUnitOfWork unitOfWork, TimeProvider clock)
{
    public async Task<Result<GrammarPassageDto>> HandleAsync(AddPassageRequest request, CancellationToken cancellationToken)
    {
        var read = await Grammar.ReadAsync(ai, request, cancellationToken);
        if (!read.IsSuccess) return read.Error!;
        var now = clock.GetUtcNow().UtcDateTime;
        var passage = new GrammarPassage
        {
            OwnerId = current.Id, ByTeacher = false, Title = string.IsNullOrWhiteSpace(request.Title) ? "قطعة نحو" : request.Title.Trim(),
            SourceText = read.Value.Text, SentencesJson = TeachingJson.Write(read.Value.Sentences), IsPublished = false, CreatedUtc = now, UpdatedUtc = now,
        };
        repo.Add(passage);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Grammar.Passage(passage);
    }
}

/// <summary>The student's own passages and the ones their teachers published, newest first.</summary>
public sealed class GetStudentPassagesHandler(ICurrentStudent current, ITeachingAiRepository repo)
{
    public async Task<Result<IReadOnlyList<GrammarPassageDto>>> HandleAsync(CancellationToken cancellationToken)
    {
        var mine = await repo.GetPassagesByOwnerAsync(current.Id, cancellationToken);
        var student = await repo.FindStudentAsync(current.Id, cancellationToken);
        var published = student?.SchoolId is { } school && student.Grade is { } grade
            ? await repo.GetPublishedPassagesAsync(school, grade, cancellationToken) : [];
        return mine.Concat(published).OrderByDescending(p => p.PublishedUtc ?? p.CreatedUtc).Select(Grammar.Passage).ToList();
    }
}

/// <summary>A teacher's passage: read and parsed by the AI, kept as a draft for review.</summary>
public sealed class AddTeacherPassageHandler(TeacherScopeLoader scopes, ITeachingAiRepository repo, ITeachingAiClient ai, IUnitOfWork unitOfWork, TimeProvider clock)
{
    public async Task<Result<GrammarPassageDto>> HandleAsync(AddPassageRequest request, CancellationToken cancellationToken)
    {
        var scope = await scopes.LoadAsync(cancellationToken);
        if (!scope.IsSuccess) return scope.Error!;
        var teacher = scope.Value!.Teacher;
        var grades = teacher.GradeList();
        var grade = request.Grade ?? grades.FirstOrDefault();
        if (!grades.Contains(grade)) return Error.Validation(new Dictionary<string, string[]> { ["grade"] = ["Choose one of the grades you teach."] });

        var read = await Grammar.ReadAsync(ai, request, cancellationToken);
        if (!read.IsSuccess) return read.Error!;
        var now = clock.GetUtcNow().UtcDateTime;
        var passage = new GrammarPassage
        {
            OwnerId = teacher.Id, ByTeacher = true, SchoolId = teacher.SchoolId, Grade = grade,
            Title = string.IsNullOrWhiteSpace(request.Title) ? "قطعة نحو" : request.Title.Trim(),
            SourceText = read.Value.Text, SentencesJson = TeachingJson.Write(read.Value.Sentences), CreatedUtc = now, UpdatedUtc = now,
        };
        repo.Add(passage);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Grammar.Passage(passage);
    }
}

public sealed class GetTeacherPassagesHandler(ICurrentTeacher teacher, ITeachingAiRepository repo)
{
    public async Task<Result<IReadOnlyList<GrammarPassageDto>>> HandleAsync(CancellationToken cancellationToken) =>
        (await repo.GetPassagesByOwnerAsync(teacher.Id, cancellationToken)).OrderByDescending(p => p.CreatedUtc).Select(Grammar.Passage).ToList();
}

/// <summary>The teacher corrects the parsing; a published passage goes back to draft until published again.</summary>
public sealed class UpdateTeacherPassageHandler(ICurrentTeacher teacher, ITeachingAiRepository repo, IUnitOfWork unitOfWork, TimeProvider clock)
{
    public async Task<Result<GrammarPassageDto>> HandleAsync(Guid passageId, UpdatePassageRequest request, CancellationToken cancellationToken)
    {
        var passage = await repo.FindPassageAsync(passageId, cancellationToken);
        if (passage is null || passage.OwnerId != teacher.Id) return GrammarErrors.PassageNotFound;
        if (request.Sentences is { } sentences)
        {
            if (sentences.Count == 0 || sentences.Any(s => string.IsNullOrWhiteSpace(s.Text) || s.Words is null || s.Words.Count == 0
                    || s.Words.Any(w => string.IsNullOrWhiteSpace(w.Word) || string.IsNullOrWhiteSpace(w.Role))))
                return Error.Validation(new Dictionary<string, string[]> { ["sentences"] = ["Every sentence needs its words and their roles."] });
            var now = clock.GetUtcNow().UtcDateTime;
            foreach (var c in GrammarCorrections.Diff(TeachingJson.Read<List<ParsedSentence>>(passage.SentencesJson), sentences))
            {
                c.PassageId = passage.Id;
                c.TeacherId = teacher.Id;
                c.CreatedUtc = now;
                repo.Add(c);
            }
            passage.SentencesJson = TeachingJson.Write(sentences);
            passage.IsPublished = false;
            passage.PublishedUtc = null;
        }
        if (!string.IsNullOrWhiteSpace(request.Title)) passage.Title = request.Title.Trim();
        passage.UpdatedUtc = clock.GetUtcNow().UtcDateTime;
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Grammar.Passage(passage);
    }
}

/// <summary>After the review: the students of the passage's grade at the teacher's school see it.</summary>
public sealed class PublishTeacherPassageHandler(ICurrentTeacher teacher, ITeachingAiRepository repo, IUnitOfWork unitOfWork, TimeProvider clock)
{
    public async Task<Result<GrammarPassageDto>> HandleAsync(Guid passageId, CancellationToken cancellationToken)
    {
        var passage = await repo.FindPassageAsync(passageId, cancellationToken);
        if (passage is null || passage.OwnerId != teacher.Id) return GrammarErrors.PassageNotFound;
        passage.IsPublished = true;
        passage.PublishedUtc = clock.GetUtcNow().UtcDateTime;
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Grammar.Passage(passage);
    }
}

/// <summary>A student deletes one of their own passages (not one their teacher published).</summary>
public sealed class DeleteStudentPassageHandler(ICurrentStudent current, ITeachingAiRepository repo, IUnitOfWork unitOfWork)
{
    public async Task<Result<bool>> HandleAsync(Guid passageId, CancellationToken cancellationToken)
    {
        var passage = await repo.FindPassageAsync(passageId, cancellationToken);
        if (passage is null || passage.ByTeacher || passage.OwnerId != current.Id) return GrammarErrors.PassageNotFound;
        repo.Remove(passage);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return true;
    }
}

public sealed class DeletePassageHandler(ICurrentTeacher teacher, ITeachingAiRepository repo, IUnitOfWork unitOfWork)
{
    public async Task<Result<bool>> HandleAsync(Guid passageId, CancellationToken cancellationToken)
    {
        var passage = await repo.FindPassageAsync(passageId, cancellationToken);
        if (passage is null || passage.OwnerId != teacher.Id) return GrammarErrors.PassageNotFound;
        repo.Remove(passage);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return true;
    }
}
