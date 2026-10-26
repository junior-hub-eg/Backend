using JuniorHub.Application.Abstractions;
using JuniorHub.Application.Common;
using JuniorHub.Application.Students;
using JuniorHub.Domain.Activity;
using JuniorHub.Domain.Enums;
using JuniorHub.Domain.Learning;
using Microsoft.Extensions.Options;

namespace JuniorHub.Application.Learning;

/// <summary>
/// FR-LRN-01, FR-TRK-06: a track with its modules and lessons, each lesson's status and school link. Without a code
/// it is the track in focus; another track can be previewed from Beginner before the student chooses it.
/// </summary>
public sealed class GetTrackLessonsHandler(ICurrentStudent currentStudent, ILearningRepository learning, IStudentRepository students, CourseAccess access)
{
    public async Task<Result<TrackLessonsDto>> HandleAsync(CancellationToken cancellationToken) => await HandleAsync(null, cancellationToken);

    public async Task<Result<TrackLessonsDto>> HandleAsync(string? code, CancellationToken cancellationToken)
    {
        var student = await students.GetWithUserAndSchoolAsync(currentStudent.Id, cancellationToken);
        if (student is null) return StudentErrors.NotFound;

        var tracks = await learning.GetTracksAsync(cancellationToken);
        var track = code is null
            ? tracks.SingleOrDefault(t => t.Id == student.ActiveTrackId)
            : tracks.SingleOrDefault(t => string.Equals(t.Code, code, StringComparison.OrdinalIgnoreCase));
        if (track is null) return code is null ? LearningErrors.NoActiveTrack : LearningErrors.TrackNotFound;
        var trackId = track.Id;

        var level = (await learning.GetActiveStudentTracksAsync(student.Id, cancellationToken))
            .FirstOrDefault(t => t.TrackId == trackId)?.Level ?? TrackLevel.Beginner;
        if (!track.HasLessons) return new TrackLessonsDto(track.Code, track.Name, level.ToString(), false, null, []);

        var state = await access.ForTrackAsync(student.Id, trackId, track.Code, track.Name, cancellationToken);
        var modules = state.Modules;
        var progress = state.Progress;
        // The first unfinished lesson of an open level (decisions of 16 and 21 Oct 2026).
        var next = modules.SelectMany(m => m.Lessons)
            .FirstOrDefault(l => state.LevelOf(l.Id) == LevelStatus.Open && !(progress.TryGetValue(l.Id, out var p) && p.Done));

        return new TrackLessonsDto(track.Code, track.Name, level.ToString(), true, next?.Id,
            modules.Select(m => new ModuleDto(m.Id, m.Title, m.Lessons.Select(l => new LessonSummaryDto(
                l.Id, l.Title, l.Concept, l.Level.ToString(), l.DurationSeconds,
                progress.TryGetValue(l.Id, out var p) ? (p.Done ? "Done" : "InProgress") : "NotStarted",
                student.Grade is { } grade && l.LinkGrades.Contains(grade))).ToList())).ToList());
    }
}

/// <summary>
/// FR-LRN-02: a lesson with its steps, video, Try it, the school link only for the student's grade (BR-09), and
/// quiz questions without answers. The first open creates the student's progress.
/// </summary>
public sealed class GetLessonHandler(
    ICurrentStudent currentStudent,
    ILearningRepository learning,
    IStudentRepository students,
    IUnitOfWork unitOfWork,
    TimeProvider clock,
    CourseAccess access)
{
    public async Task<Result<LessonDto>> HandleAsync(Guid lessonId, CancellationToken cancellationToken)
    {
        var lesson = await learning.GetLessonAsync(lessonId, cancellationToken);
        if (lesson is null) return LearningErrors.LessonNotFound;
        var student = await students.GetWithUserAndSchoolAsync(currentStudent.Id, cancellationToken);
        if (student is null) return StudentErrors.NotFound;
        if (await access.CheckLessonAsync(student.Id, lesson.Module.TrackId, lesson.Module.Track.Code, lesson.Module.Track.Name, lesson.Id, cancellationToken) is { } locked)
            return locked;

        var link = LessonSteps.LinkFor(lesson, student.Grade);
        var progress = await learning.GetProgressAsync(student.Id, lesson.Id, cancellationToken);
        if (progress is null)
        {
            progress = new LessonProgress(student.Id, lesson.Id, link is not null, clock.GetUtcNow().UtcDateTime);
            learning.Add(progress);
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }

        return new LessonDto(lesson.Id, lesson.Title, lesson.Concept, lesson.Level.ToString(), lesson.Module.Track.Code, lesson.Module.Title,
            lesson.VideoUrl, lesson.DurationSeconds, lesson.XpReward,
            LessonSteps.HasTryIt(lesson) ? new TryItDto(lesson.TryItStarterCode, lesson.TryItExpectedOutput) : null,
            link is null ? null : new SchoolLinkDto(link.SchoolLesson.Subject.ToString(), link.SchoolLesson.Grade, link.SchoolLesson.Unit,
                link.SchoolLesson.Title, link.CardHeadline, link.SchoolExample, link.BridgeText, link.GraphSpec,
                new BadgeDto(link.Badge.Code, link.Badge.Name, link.Badge.IconKey)),
            lesson.Questions.OrderBy(q => q.SortOrder).Select(q => new LessonQuestionDto(q.Id, q.Prompt, q.Options, q.IsSchoolLinked)).ToList(),
            LessonSteps.Progress(progress, LessonSteps.HasTryIt(lesson)));
    }
}

/// <summary>FR-LRN-03: mark SchoolLink, Video or TryIt complete. Repeating it has no further effect.</summary>
public sealed class CompleteLessonStepHandler(
    ICurrentStudent currentStudent,
    ILearningRepository learning,
    IStudentRepository students,
    IUnitOfWork unitOfWork,
    TimeProvider clock,
    CourseAccess access)
{
    public async Task<Result<LessonProgressDto>> HandleAsync(Guid lessonId, LessonStep step, CancellationToken cancellationToken)
    {
        var lesson = await learning.GetLessonAsync(lessonId, cancellationToken);
        if (lesson is null) return LearningErrors.LessonNotFound;
        var student = await students.GetWithUserAndSchoolAsync(currentStudent.Id, cancellationToken);
        if (student is null) return StudentErrors.NotFound;
        if (await access.CheckLessonAsync(student.Id, lesson.Module.TrackId, lesson.Module.Track.Code, lesson.Module.Track.Name, lesson.Id, cancellationToken) is { } locked)
            return locked;

        var hasLink = LessonSteps.LinkFor(lesson, student.Grade) is not null;
        var progress = await LessonSteps.ProgressAsync(learning, student.Id, lesson.Id, hasLink, clock, cancellationToken);
        progress.CompleteStep(step, hasLink);
        student.RecordLearningDay(SchoolCalendar.Today(clock));
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return LessonSteps.Progress(progress, LessonSteps.HasTryIt(lesson));
    }
}

/// <summary>
/// FR-LRN-04: grade the lesson quiz per question, with the help text for wrong answers. When all answers are
/// correct the lesson is Done, its XP is awarded once, the link's badge is earned, and the activity is recorded.
/// </summary>
public sealed class SubmitLessonQuizHandler(
    ICurrentStudent currentStudent,
    ILearningRepository learning,
    IStudentRepository students,
    IUnitOfWork unitOfWork,
    IXpRules xpRules,
    TimeProvider clock,
    CourseAccess access,
    Certificates.TrackCertificateScanner? certificates = null)
{
    public async Task<Result<LessonQuizResultDto>> HandleAsync(Guid lessonId, QuizAnswersRequest request, CancellationToken cancellationToken)
    {
        var lesson = await learning.GetLessonAsync(lessonId, cancellationToken);
        if (lesson is null) return LearningErrors.LessonNotFound;
        var questions = lesson.Questions.OrderBy(q => q.SortOrder).ToList();
        if (request.Answers is null || request.Answers.Count != questions.Count) return LearningErrors.QuizAnswersInvalid;
        var student = await students.GetWithUserAndSchoolAsync(currentStudent.Id, cancellationToken);
        if (student is null) return StudentErrors.NotFound;
        if (await access.CheckLessonAsync(student.Id, lesson.Module.TrackId, lesson.Module.Track.Code, lesson.Module.Track.Name, lesson.Id, cancellationToken) is { } locked)
            return locked;

        var now = clock.GetUtcNow().UtcDateTime;
        var link = LessonSteps.LinkFor(lesson, student.Grade);
        var progress = await LessonSteps.ProgressAsync(learning, student.Id, lesson.Id, link is not null, clock, cancellationToken);
        var results = questions.Select((q, i) =>
        {
            var correct = request.Answers[i] == q.CorrectOptionIndex;
            return new LessonQuizAnswerDto(q.Id, correct, correct ? null : q.HelpIfWrong);
        }).ToList();

        var justDone = progress.RecordQuizAttempt(results.All(r => r.Correct), now);
        var xpAwarded = 0;
        BadgeDto? badge = null;
        if (justDone)
        {
            learning.Add(new ActivityEvent(student.Id, student.SchoolId, ActivityType.LessonPassed, $"Passed the lesson {lesson.Title}", lesson.Id, now));
            if (!await learning.HasXpAsync(student.Id, XpReason.LessonPassed, lesson.Id, cancellationToken))
            {
                // The rule decides whether XP is given today; a lesson's own reward replaces the rule's points.
                var rulePoints = await xpRules.PointsAsync(student.Id, XpReason.LessonPassed, cancellationToken);
                xpAwarded = rulePoints > 0 && lesson.XpReward > 0 ? lesson.XpReward : rulePoints;
                if (xpAwarded > 0) learning.Add(student.AwardXp(XpReason.LessonPassed, lesson.Id, xpAwarded, now));
            }
            if (link is not null && link.Badge.IsActive && !await learning.HasBadgeAsync(student.Id, link.BadgeId, cancellationToken))
            {
                learning.Add(new StudentBadge(student.Id, link.BadgeId, now));
                if (link.Badge.XpBonus > 0 && !await learning.HasXpAsync(student.Id, XpReason.BadgeBonus, link.BadgeId, cancellationToken))
                    learning.Add(student.AwardXp(XpReason.BadgeBonus, link.BadgeId, link.Badge.XpBonus, now));
                learning.Add(new ActivityEvent(student.Id, student.SchoolId, ActivityType.BadgeEarned, $"Earned the badge {link.Badge.Name}", link.BadgeId, now));
                badge = new BadgeDto(link.Badge.Code, link.Badge.Name, link.Badge.IconKey);
            }
        }
        student.RecordLearningDay(SchoolCalendar.Today(clock));
        await unitOfWork.SaveChangesAsync(cancellationToken);
        // The last lesson of a track makes a track completion certificate wait for the admin's approval.
        if (justDone && certificates is not null) await certificates.TryScanAsync(student.Id, cancellationToken);

        return new LessonQuizResultDto(results, progress.IsDone, xpAwarded, student.TotalXp, badge, LessonSteps.Progress(progress, LessonSteps.HasTryIt(lesson)));
    }
}

/// <summary>FR-LRN-06: total XP, streak and badges with earned dates.</summary>
public sealed class GetAchievementsHandler(ICurrentStudent currentStudent, ILearningRepository learning, IStudentRepository students, TimeProvider clock)
{
    public async Task<Result<AchievementsDto>> HandleAsync(CancellationToken cancellationToken)
    {
        var student = await students.GetWithUserAndSchoolAsync(currentStudent.Id, cancellationToken);
        if (student is null) return StudentErrors.NotFound;

        var badges = await learning.GetBadgesAsync(student.Id, cancellationToken);
        return new AchievementsDto(student.TotalXp, student.CurrentStreak(SchoolCalendar.Today(clock)),
            badges.Select(b => new EarnedBadgeDto(b.Code, b.Name, b.Type.ToString(), b.IconKey, b.EarnedUtc)).ToList());
    }
}

internal static class LessonSteps
{
    /// <summary>BR-09: the school link only when its school lesson is in the student's grade.</summary>
    public static LessonLink? LinkFor(Lesson lesson, int? grade) =>
        grade is { } g ? lesson.Links.FirstOrDefault(l => l.AppliesToGrade(g)) : null;

    /// <summary>The student's progress in the lesson, created if the lesson was never opened.</summary>
    public static async Task<LessonProgress> ProgressAsync(
        ILearningRepository learning, Guid studentId, Guid lessonId, bool hasLink, TimeProvider clock, CancellationToken cancellationToken)
    {
        var progress = await learning.GetProgressAsync(studentId, lessonId, cancellationToken);
        if (progress is not null) return progress;
        progress = new LessonProgress(studentId, lessonId, hasLink, clock.GetUtcNow().UtcDateTime);
        learning.Add(progress);
        return progress;
    }

    /// <summary>Lessons without code to run (design, testing…) have no Try it step.</summary>
    public static bool HasTryIt(Lesson lesson) => !string.IsNullOrWhiteSpace(lesson.TryItStarterCode);

    public static LessonProgressDto Progress(LessonProgress p, bool hasTryIt = true)
    {
        var step = !hasTryIt && p.CurrentStep == LessonStep.TryIt ? LessonStep.Quiz : p.CurrentStep;
        return new(step.ToString(), p.SchoolLinkDone, p.VideoDone, p.TryItDone || !hasTryIt, p.QuizAttempts, p.IsDone);
    }
}

/// <param name="Level">The student's level in the track (Beginner, Intermediate or Advanced).</param>
/// <param name="NextLessonId">The first unfinished lesson from the student's starting point, or null.</param>
public sealed record TrackLessonsDto(string TrackCode, string TrackName, string Level, bool HasLessons, Guid? NextLessonId, IReadOnlyList<ModuleDto> Modules);
public sealed record ModuleDto(Guid Id, string Title, IReadOnlyList<LessonSummaryDto> Lessons);

/// <param name="Status">NotStarted, InProgress or Done.</param>
/// <param name="HasSchoolLink">The lesson links to a school lesson of the student's grade.</param>
public sealed record LessonSummaryDto(Guid Id, string Title, string Concept, string Level, int DurationSeconds, string Status, bool HasSchoolLink);

public sealed record LessonDto(
    Guid Id, string Title, string Concept, string Level, string TrackCode, string ModuleTitle, string VideoUrl, int DurationSeconds,
    int XpReward, TryItDto? TryIt, SchoolLinkDto? SchoolLink, IReadOnlyList<LessonQuestionDto> Questions, LessonProgressDto Progress)
{
    public string CurrentStep => Progress.CurrentStep;
}

/// <summary>The browser runs the code (FR-LRN-05); nothing is run on the server.</summary>
public sealed record TryItDto(string StarterCode, string ExpectedOutput);

/// <param name="GraphSpec">JSON the frontend draws, or null.</param>
public sealed record SchoolLinkDto(
    string Subject, int Grade, string Unit, string SchoolLessonTitle, string CardHeadline, string SchoolExample, string BridgeText,
    string? GraphSpec, BadgeDto Badge);

public sealed record BadgeDto(string Code, string Name, string IconKey);

/// <summary>A question without its answer or help text (DR-11).</summary>
public sealed record LessonQuestionDto(Guid Id, string Prompt, IReadOnlyList<string> Options, bool IsSchoolLinked);

/// <param name="CurrentStep">SchoolLink, Video, TryIt, Quiz or Done.</param>
public sealed record LessonProgressDto(string CurrentStep, bool SchoolLinkDone, bool VideoDone, bool TryItDone, int QuizAttempts, bool Done);

/// <param name="HelpIfWrong">Only for a wrong answer.</param>
public sealed record LessonQuizAnswerDto(Guid QuestionId, bool Correct, string? HelpIfWrong);

/// <param name="Badge">The badge earned now, or null.</param>
public sealed record LessonQuizResultDto(
    IReadOnlyList<LessonQuizAnswerDto> Results, bool LessonDone, int XpAwarded, int TotalXp, BadgeDto? Badge, LessonProgressDto Progress);

public sealed record AchievementsDto(int TotalXp, int StreakDays, IReadOnlyList<EarnedBadgeDto> Badges);
public sealed record EarnedBadgeDto(string Code, string Name, string Type, string IconKey, DateTime EarnedUtc);
