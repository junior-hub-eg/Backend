using System.Text.Json;
using JuniorHub.Application.Abstractions;
using JuniorHub.Application.Common;
using JuniorHub.Application.Teachers;
using JuniorHub.Domain.Enums;
using JuniorHub.Domain.Teaching;
using Microsoft.Extensions.Options;

namespace JuniorHub.Application.TeachingAi;

/// <summary>
/// Track video ↔ school subject (review notes of 25 Oct 2026): the teacher watches a short track video with its summary,
/// picks their subject, the AI suggests 3 links and the teacher keeps one or writes their own. Students of the teacher's
/// school and grade see the video, the link, and a 2-question Quick Check that gives XP.
/// </summary>
public static class TeachingAiErrors
{
    public static readonly Error AiUnavailable = new("AI_UNAVAILABLE", "The AI helper is not available right now. Please try again in a moment.", ErrorType.Unavailable);
    public static readonly Error VideoNotFound = new("VIDEO_NOT_FOUND", "We could not find this video.", ErrorType.NotFound);
    public static readonly Error LinkNotFound = new("LINK_NOT_FOUND", "We could not find this link.", ErrorType.NotFound);
    public static readonly Error AlreadyAnswered = new("ALREADY_ANSWERED", "You already answered this Quick Check.", ErrorType.Conflict);
    public static readonly Error WrongAnswerCount = new("ANSWER_EVERY_QUESTION", "Answer every question.", ErrorType.Validation);
    public static readonly Error NoSchool = new("NOT_IN_A_SCHOOL", "This is for students of a school.", ErrorType.Conflict);
}

public static class TeachingJson
{
    public static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);
    public static string Write<T>(T value) => JsonSerializer.Serialize(value, Options);
    public static T Read<T>(string json) where T : new() => JsonSerializer.Deserialize<T>(json, Options) ?? new T();
}

public sealed record TeacherTrackVideoDto(Guid Id, string TrackCode, string TrackName, string Title, string FileUrl, string? PosterUrl, int DurationSeconds, bool Linked);

public sealed record LinkSuggestionsDto(Guid VideoId, SchoolSubject Subject, IReadOnlyList<string> Summary, IReadOnlyList<LinkIdea> Ideas);

public sealed record SuggestLinksRequest(SchoolSubject? Subject);

/// <param name="Summary">The 3 points the teacher saw (they may edit them).</param>
/// <param name="LinkTitle">Optional; empty for a link the teacher wrote without a title.</param>
/// <param name="Grade">One of the teacher's grades; their first grade when empty.</param>
public sealed record SaveVideoLinkRequest(
    Guid? VideoId, SchoolSubject? Subject, IReadOnlyList<string>? Summary, string? LinkTitle, string? LinkText, int? Grade = null);

public sealed record VideoLinkQuestionDto(string Question, IReadOnlyList<string> Options);

/// <param name="Answered">Students who did the Quick Check (teacher's view only).</param>
public sealed record VideoLinkDto(
    Guid Id, TeacherTrackVideoDto Video, SchoolSubject Subject, int Grade, IReadOnlyList<string> Summary, string LinkTitle, string LinkText,
    string TeacherName, IReadOnlyList<VideoLinkQuestionDto> Questions, VideoLinkResultDto? MyResult, DateTime CreatedUtc);

public sealed record VideoLinkResultDto(int Correct, int Total, IReadOnlyList<int> Answers, IReadOnlyList<int> RightAnswers, IReadOnlyList<string> Explanations, int XpAwarded);

public sealed record CheckVideoLinkRequest(IReadOnlyList<int>? Answers);

internal static class VideoLinks
{
    public const int Questions = 2;

    public static TeacherTrackVideoDto Video(TrackVideoRow v, bool linked) =>
        new(v.Id, v.TrackCode, v.TrackName, v.Title, v.FileUrl, v.PosterUrl, v.DurationSeconds, linked);

    public static async Task<IReadOnlyList<VideoLinkDto>> ToDtosAsync(
        ITeachingAiRepository repo, IReadOnlyList<VideoSubjectLink> links, Guid? studentId, CancellationToken cancellationToken)
    {
        var videos = (await repo.GetTrackVideosAsync(cancellationToken)).ToDictionary(v => v.Id);
        var names = await repo.GetUserNamesAsync(links.Select(l => l.TeacherId).Distinct().ToList(), cancellationToken);
        var checks = studentId is { } id
            ? (await repo.GetChecksAsync(id, links.Select(l => l.Id).ToList(), cancellationToken)).ToDictionary(c => c.LinkId)
            : new Dictionary<Guid, VideoLinkCheck>();
        return links.Where(l => videos.ContainsKey(l.TrackVideoId)).Select(l =>
        {
            var questions = TeachingJson.Read<List<QuizQuestion>>(l.QuestionsJson);
            return new VideoLinkDto(l.Id, Video(videos[l.TrackVideoId], true), l.Subject, l.Grade, TeachingJson.Read<List<string>>(l.SummaryJson),
                l.LinkTitle, l.LinkText, names.GetValueOrDefault(l.TeacherId) ?? "",
                questions.Select(q => new VideoLinkQuestionDto(q.Question, q.Options)).ToList(),
                checks.TryGetValue(l.Id, out var c) ? Result(c, questions, 0) : null, l.CreatedUtc);
        }).ToList();
    }

    public static VideoLinkResultDto Result(VideoLinkCheck check, IReadOnlyList<QuizQuestion> questions, int xp) =>
        new(check.Correct, check.Total, TeachingJson.Read<List<int>>(check.AnswersJson), questions.Select(q => q.AnswerIndex).ToList(),
            questions.Select(q => q.Explanation).ToList(), xp);
}

public sealed class GetTeacherTrackVideosHandler(ICurrentTeacher teacher, ITeachingAiRepository repo)
{
    public async Task<Result<IReadOnlyList<TeacherTrackVideoDto>>> HandleAsync(CancellationToken cancellationToken)
    {
        var linked = (await repo.GetLinksByTeacherAsync(teacher.Id, cancellationToken)).Select(l => l.TrackVideoId).ToHashSet();
        return (await repo.GetTrackVideosAsync(cancellationToken)).Select(v => VideoLinks.Video(v, linked.Contains(v.Id))).ToList();
    }
}

/// <summary>Steps 2 to 4: the video's summary and 3 ideas to link it to the subject the teacher picked.</summary>
public sealed class SuggestVideoLinksHandler(TeacherScopeLoader scopes, ITeachingAiRepository repo, ITeachingAiClient ai)
{
    public async Task<Result<LinkSuggestionsDto>> HandleAsync(Guid videoId, SuggestLinksRequest request, CancellationToken cancellationToken)
    {
        var scope = await scopes.LoadAsync(cancellationToken);
        if (!scope.IsSuccess) return scope.Error!;
        if (request.Subject is not { } subject || !scope.Value!.Teacher.SubjectList().Contains(subject)) return TeachingErrors.NotYourSubject("subject");
        var video = await repo.GetTrackVideoAsync(videoId, cancellationToken);
        if (video is null) return TeachingAiErrors.VideoNotFound;

        var grade = scope.Value.Teacher.GradeList().FirstOrDefault();
        var ideas = await ai.VideoLinksAsync(video.TrackName, video.Title, subject.ToString(), grade == 0 ? null : grade, cancellationToken);
        if (!ideas.Succeeded) return TeachingAiErrors.AiUnavailable;
        return new LinkSuggestionsDto(video.Id, subject, ideas.Value!.Summary, ideas.Value.Ideas);
    }
}

/// <summary>The teacher keeps an idea or writes their own link; the AI writes the 2-question Quick Check for students.</summary>
public sealed class SaveVideoLinkHandler(
    TeacherScopeLoader scopes, ITeachingAiRepository repo, ITeachingAiClient ai, IUnitOfWork unitOfWork, TimeProvider clock)
{
    public async Task<Result<VideoLinkDto>> HandleAsync(SaveVideoLinkRequest request, CancellationToken cancellationToken)
    {
        var scope = await scopes.LoadAsync(cancellationToken);
        if (!scope.IsSuccess) return scope.Error!;
        var teacher = scope.Value!.Teacher;
        if (request.Subject is not { } subject || !teacher.SubjectList().Contains(subject)) return TeachingErrors.NotYourSubject("subject");
        if (string.IsNullOrWhiteSpace(request.LinkText) || request.LinkText.Trim().Length > 1000)
            return Error.Validation(new Dictionary<string, string[]> { ["linkText"] = ["Write the link, up to 1000 characters."] });
        var summary = (request.Summary ?? []).Where(s => !string.IsNullOrWhiteSpace(s)).Select(s => s.Trim()).Take(3).ToList();
        if (summary.Count == 0 || summary.Any(s => s.Length > 400))
            return Error.Validation(new Dictionary<string, string[]> { ["summary"] = ["Keep the summary points (up to 400 characters each)."] });
        var grades = teacher.GradeList();
        var grade = request.Grade ?? grades.FirstOrDefault();
        if (!grades.Contains(grade)) return Error.Validation(new Dictionary<string, string[]> { ["grade"] = ["Choose one of the grades you teach."] });
        var video = request.VideoId is { } videoId ? await repo.GetTrackVideoAsync(videoId, cancellationToken) : null;
        if (video is null) return TeachingAiErrors.VideoNotFound;

        var context = $"{video.Title} ({video.TrackName}).\n{string.Join("\n", summary)}\nالربط بمادة {subject}: {request.LinkText!.Trim()}";
        var quiz = await ai.QuickCheckAsync($"{video.Title} و{subject}", context, VideoLinks.Questions, cancellationToken);
        if (!quiz.Succeeded || quiz.Value!.Count == 0) return TeachingAiErrors.AiUnavailable;

        var now = clock.GetUtcNow().UtcDateTime;
        var link = new VideoSubjectLink
        {
            TeacherId = teacher.Id, SchoolId = teacher.SchoolId, Grade = grade, TrackVideoId = video.Id,
            Subject = subject, SummaryJson = TeachingJson.Write(summary), LinkTitle = request.LinkTitle?.Trim() ?? "",
            LinkText = request.LinkText.Trim(), QuestionsJson = TeachingJson.Write(quiz.Value), CreatedUtc = now, UpdatedUtc = now,
        };
        repo.Add(link);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return (await VideoLinks.ToDtosAsync(repo, [link], null, cancellationToken))[0];
    }
}

public sealed class GetTeacherVideoLinksHandler(ICurrentTeacher teacher, ITeachingAiRepository repo)
{
    public async Task<Result<IReadOnlyList<VideoLinkDto>>> HandleAsync(CancellationToken cancellationToken) =>
        (await VideoLinks.ToDtosAsync(repo, await repo.GetLinksByTeacherAsync(teacher.Id, cancellationToken), null, cancellationToken)).ToList();
}

public sealed class DeleteVideoLinkHandler(ICurrentTeacher teacher, ITeachingAiRepository repo, IUnitOfWork unitOfWork)
{
    public async Task<Result<bool>> HandleAsync(Guid linkId, CancellationToken cancellationToken)
    {
        var link = await repo.FindLinkAsync(linkId, cancellationToken);
        if (link is null || link.TeacherId != teacher.Id) return TeachingAiErrors.LinkNotFound;
        repo.Remove(link);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return true;
    }
}

/// <summary>Step 5: the student sees the linked videos of their school and grade, with their result once answered.</summary>
public sealed class GetStudentVideoLinksHandler(ICurrentStudent current, ITeachingAiRepository repo)
{
    public async Task<Result<IReadOnlyList<VideoLinkDto>>> HandleAsync(CancellationToken cancellationToken)
    {
        var student = await repo.FindStudentAsync(current.Id, cancellationToken);
        if (student?.SchoolId is not { } school || student.Grade is not { } grade) return new List<VideoLinkDto>();
        return (await VideoLinks.ToDtosAsync(repo, await repo.GetLinksForAsync(school, grade, cancellationToken), student.Id, cancellationToken)).ToList();
    }
}

/// <summary>The Quick Check: once per student; XP for each right answer, once.</summary>
public sealed class CheckVideoLinkHandler(
    ICurrentStudent current, ITeachingAiRepository repo, IUnitOfWork unitOfWork, IXpRules xpRules, TimeProvider clock)
{
    public async Task<Result<VideoLinkResultDto>> HandleAsync(Guid linkId, CheckVideoLinkRequest request, CancellationToken cancellationToken)
    {
        var student = await repo.FindStudentAsync(current.Id, cancellationToken);
        var link = await repo.FindLinkAsync(linkId, cancellationToken);
        if (student is null || link is null || student.SchoolId != link.SchoolId || student.Grade != link.Grade) return TeachingAiErrors.LinkNotFound;
        if ((await repo.GetChecksAsync(student.Id, [link.Id], cancellationToken)).Count > 0) return TeachingAiErrors.AlreadyAnswered;
        var questions = TeachingJson.Read<List<QuizQuestion>>(link.QuestionsJson);
        var answers = request.Answers ?? [];
        if (answers.Count != questions.Count) return TeachingAiErrors.WrongAnswerCount;

        var now = clock.GetUtcNow().UtcDateTime;
        var correct = questions.Where((q, i) => q.AnswerIndex == answers[i]).Count();
        var check = new VideoLinkCheck { LinkId = link.Id, StudentId = student.Id, Correct = correct, Total = questions.Count, AnswersJson = TeachingJson.Write(answers), AnsweredUtc = now };
        repo.Add(check);
        var points = 0;
        if (correct > 0 && !await repo.HasXpAsync(student.Id, XpReason.VideoLinkChecked, link.Id, cancellationToken))
        {
            points = correct * await xpRules.PointsAsync(student.Id, XpReason.VideoLinkChecked, cancellationToken);
            if (points > 0) repo.Add(student.AwardXp(XpReason.VideoLinkChecked, link.Id, points, now));
        }
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return VideoLinks.Result(check, questions, points);
    }
}
