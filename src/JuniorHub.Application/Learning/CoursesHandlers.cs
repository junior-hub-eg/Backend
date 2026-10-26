using JuniorHub.Application.Abstractions;
using JuniorHub.Application.Common;
using JuniorHub.Application.Students;
using JuniorHub.Domain.Activity;
using JuniorHub.Domain.Enums;
using JuniorHub.Domain.Learning;
using Microsoft.Extensions.Options;

namespace JuniorHub.Application.Learning;

/// <summary>The exam questions that close each course level (fixed content, no AI).</summary>
public interface ILevelExams
{
    /// <summary>The level's exam questions in order, or none when the level has no exam yet.</summary>
    IReadOnlyList<PlacementQuestion> For(Guid moduleId, TrackLevel level);
}

/// <summary>A track's courses for one student: progress, exams and the locks (<see cref="CourseUnlock"/>).</summary>
public sealed record TrackCoursesState(
    string TrackCode, string TrackName, TrackLevel StudentLevel, IReadOnlyList<ModuleInfo> Modules,
    IReadOnlyList<CourseResult> Results, IReadOnlyDictionary<Guid, LessonProgressInfo> Progress,
    IReadOnlySet<(Guid ModuleId, TrackLevel Level)> PassedExams)
{
    public static readonly TrackLevel[] Levels = [TrackLevel.Beginner, TrackLevel.Intermediate, TrackLevel.Advanced];

    /// <summary>The status of the level a lesson belongs to, or null when the lesson is not in this track.</summary>
    public LevelStatus? LevelOf(Guid lessonId)
    {
        for (var i = 0; i < Modules.Count; i++)
        {
            var lesson = Modules[i].Lessons.FirstOrDefault(l => l.Id == lessonId);
            if (lesson is not null) return Results[i].Levels[Array.IndexOf(Levels, lesson.Level)];
        }
        return null;
    }

    public LevelStatus StatusOf(Guid moduleId, TrackLevel level)
    {
        var i = Modules.ToList().FindIndex(m => m.Id == moduleId);
        return i < 0 ? LevelStatus.Locked : Results[i].Levels[Array.IndexOf(Levels, level)];
    }
}

/// <summary>Works out a student's courses, levels and locks in a track.</summary>
public sealed class CourseAccess(ILearningRepository learning, ILevelExams exams)
{
    public async Task<TrackCoursesState> ForTrackAsync(Guid studentId, Guid trackId, string trackCode, string trackName, CancellationToken cancellationToken)
    {
        var level = (await learning.GetActiveStudentTracksAsync(studentId, cancellationToken)).FirstOrDefault(t => t.TrackId == trackId)?.Level
            ?? TrackLevel.Beginner;
        var modules = await learning.GetModulesAsync(trackId, cancellationToken);
        var progress = await learning.GetProgressAsync(studentId, modules.SelectMany(m => m.Lessons).Select(l => l.Id).ToList(), cancellationToken);
        var passed = await learning.GetPassedLevelExamsAsync(studentId, modules.Select(m => m.Id).ToList(), cancellationToken);

        var states = modules.Select(m => new CourseState(TrackCoursesState.Levels.Select(lv =>
        {
            var lessons = m.Lessons.Where(l => l.Level == lv).ToList();
            return new LevelState(lv, lessons.Count, lessons.Count(l => progress.TryGetValue(l.Id, out var p) && p.Done),
                exams.For(m.Id, lv).Count > 0, passed.Contains((m.Id, lv)));
        }).ToList())).ToList();

        return new TrackCoursesState(trackCode, trackName, level, modules, CourseUnlock.Evaluate(states, level), progress, passed);
    }

    /// <summary>Whether the student can open this lesson now, or the error to answer with.</summary>
    public async Task<Error?> CheckLessonAsync(Guid studentId, Guid trackId, string trackCode, string trackName, Guid lessonId, CancellationToken cancellationToken)
    {
        var state = await ForTrackAsync(studentId, trackId, trackCode, trackName, cancellationToken);
        return state.LevelOf(lessonId) is { } status && !CourseUnlock.IsReachable(status) ? LearningErrors.LevelLocked : null;
    }
}

/// <summary>A track's courses (HTML, CSS…), each with its 3 levels, lessons and exam, and what is open.</summary>
public sealed class GetTrackCoursesHandler(ICurrentStudent currentStudent, ILearningRepository learning, CourseAccess access, ILevelExams exams)
{
    public async Task<Result<TrackCoursesDto>> HandleAsync(string code, CancellationToken cancellationToken)
    {
        var track = await learning.GetTrackAsync(code, cancellationToken);
        if (track is null) return LearningErrors.TrackNotFound;
        var state = await access.ForTrackAsync(currentStudent.Id, track.Id, track.Code, track.Name, cancellationToken);

        var courses = state.Modules.Select((m, i) =>
        {
            var levels = TrackCoursesState.Levels.Select((lv, k) =>
            {
                var questions = exams.For(m.Id, lv);
                return new CourseLevelDto(lv.ToString(), state.Results[i].Levels[k].ToString(),
                    m.Lessons.Where(l => l.Level == lv).Select(l => new CourseLessonDto(l.Id, l.Title, l.DurationSeconds,
                        state.Progress.TryGetValue(l.Id, out var p) ? (p.Done ? "Done" : "InProgress") : "NotStarted")).ToList(),
                    questions.Count, state.PassedExams.Contains((m.Id, lv)));
            }).ToList();
            return new CourseDto(m.Id, m.Title, m.Summary, m.IconKey, state.Results[i].Status.ToString(), levels);
        }).ToList();

        return new TrackCoursesDto(track.Code, track.Name, state.StudentLevel.ToString(), courses);
    }
}

/// <summary>A level's exam questions without answers. The level must be open and its lessons done.</summary>
public sealed class GetLevelExamHandler(ICurrentStudent currentStudent, ILearningRepository learning, CourseAccess access, ILevelExams exams)
{
    public async Task<Result<LevelExamDto>> HandleAsync(string code, Guid courseId, TrackLevel level, CancellationToken cancellationToken)
    {
        var (state, error) = await LevelExams.CheckAsync(currentStudent.Id, learning, access, code, courseId, level, cancellationToken);
        if (error is not null) return error;
        var questions = exams.For(courseId, level);
        if (questions.Count == 0) return LearningErrors.NoLevelExam;

        var course = state!.Modules.Single(m => m.Id == courseId);
        return new LevelExamDto(state.TrackCode, course.Id, course.Title, level.ToString(),
            questions.Select(q => new PlacementQuestionDto(q.Id, q.Prompt, q.Options)).ToList());
    }
}

/// <summary>
/// Grades a level's exam: a pass (60%, so 2 of 3) finishes the level when its lessons are done, which opens the next
/// level or the next course. The first pass awards XP. Every question comes back with its answer and explanation.
/// </summary>
public sealed class SubmitLevelExamHandler(
    ICurrentStudent currentStudent,
    ILearningRepository learning,
    IStudentRepository students,
    CourseAccess access,
    ILevelExams exams,
    IUnitOfWork unitOfWork,
    IXpRules xpRules,
    TimeProvider clock,
    Certificates.TrackCertificateScanner? certificates = null)
{
    public async Task<Result<LevelExamResultDto>> HandleAsync(
        string code, Guid courseId, TrackLevel level, QuizAnswersRequest request, CancellationToken cancellationToken)
    {
        var (state, error) = await LevelExams.CheckAsync(currentStudent.Id, learning, access, code, courseId, level, cancellationToken);
        if (error is not null) return error;
        var questions = exams.For(courseId, level);
        if (questions.Count == 0) return LearningErrors.NoLevelExam;
        if (request.Answers is null || request.Answers.Count != questions.Count) return LearningErrors.QuizAnswersInvalid;
        var student = await students.GetWithUserAndSchoolAsync(currentStudent.Id, cancellationToken);
        if (student is null) return StudentErrors.NotFound;

        var now = clock.GetUtcNow().UtcDateTime;
        var results = questions.Select((q, i) => new PlacementAnswerDto(q.Id, request.Answers[i] == q.CorrectOptionIndex, q.CorrectOptionIndex, q.Explanation)).ToList();
        var attempt = new LevelExamAttempt(student.Id, courseId, level, results.Count(r => r.Correct), results.Count, now);
        learning.Add(attempt);

        var course = state!.Modules.Single(m => m.Id == courseId);
        var xpAwarded = 0;
        var source = LevelExams.SourceId(courseId, level);
        if (attempt.Passed && !await learning.HasXpAsync(student.Id, XpReason.LevelExamPassed, source, cancellationToken))
        {
            xpAwarded = await xpRules.PointsAsync(student.Id, XpReason.LevelExamPassed, cancellationToken);
            if (xpAwarded > 0) learning.Add(student.AwardXp(XpReason.LevelExamPassed, source, xpAwarded, now));
            learning.Add(new ActivityEvent(student.Id, student.SchoolId, ActivityType.LessonPassed,
                $"Passed {course.Title} · {level}", courseId, now));
        }
        student.RecordLearningDay(SchoolCalendar.Today(clock));
        await unitOfWork.SaveChangesAsync(cancellationToken);
        // A passed exam finishes the level: its certificate waits for the admin's approval.
        if (attempt.Passed && certificates is not null) await certificates.TryScanAsync(student.Id, cancellationToken);

        return new LevelExamResultDto(attempt.Score, attempt.Total, attempt.Passed, xpAwarded, student.TotalXp, results);
    }
}

internal static class LevelExams
{
    /// <summary>The track, the course in it, and the level open with its lessons done.</summary>
    public static async Task<(TrackCoursesState? State, Error? Error)> CheckAsync(
        Guid studentId, ILearningRepository learning, CourseAccess access, string code, Guid courseId, TrackLevel level, CancellationToken cancellationToken)
    {
        var track = await learning.GetTrackAsync(code, cancellationToken);
        if (track is null) return (null, LearningErrors.TrackNotFound);
        var state = await access.ForTrackAsync(studentId, track.Id, track.Code, track.Name, cancellationToken);
        var course = state.Modules.FirstOrDefault(m => m.Id == courseId);
        if (course is null) return (null, LearningErrors.CourseNotFound);
        if (!CourseUnlock.IsReachable(state.StatusOf(courseId, level))) return (null, LearningErrors.LevelLocked);

        var lessons = course.Lessons.Where(l => l.Level == level).ToList();
        if (lessons.Any(l => !(state.Progress.TryGetValue(l.Id, out var p) && p.Done))) return (null, LearningErrors.LevelLessonsNotDone);
        return (state, null);
    }

    /// <summary>One id per course level, so its XP is awarded once.</summary>
    public static Guid SourceId(Guid courseId, TrackLevel level)
    {
        var bytes = courseId.ToByteArray();
        bytes[15] ^= (byte)(1 + (int)level);
        return new Guid(bytes);
    }
}

public sealed record TrackCoursesDto(string TrackCode, string TrackName, string Level, IReadOnlyList<CourseDto> Courses);

/// <param name="Status">Locked, Open or Done.</param>
public sealed record CourseDto(Guid Id, string Title, string Summary, string IconKey, string Status, IReadOnlyList<CourseLevelDto> Levels);

/// <param name="Status">Locked, Open, Done or Skipped (below the student's level, open to review).</param>
/// <param name="ExamQuestions">0 when the level has no exam yet.</param>
public sealed record CourseLevelDto(string Level, string Status, IReadOnlyList<CourseLessonDto> Lessons, int ExamQuestions, bool ExamPassed);

/// <param name="Status">NotStarted, InProgress or Done.</param>
public sealed record CourseLessonDto(Guid Id, string Title, int DurationSeconds, string Status);

public sealed record LevelExamDto(string TrackCode, Guid CourseId, string CourseTitle, string Level, IReadOnlyList<PlacementQuestionDto> Questions);

public sealed record LevelExamResultDto(int Score, int Total, bool Passed, int XpAwarded, int TotalXp, IReadOnlyList<PlacementAnswerDto> Results);
