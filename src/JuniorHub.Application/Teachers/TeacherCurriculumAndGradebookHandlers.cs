using JuniorHub.Application.Abstractions;
using JuniorHub.Application.Common;
using JuniorHub.Domain.Teaching;

namespace JuniorHub.Application.Teachers;

// ─── Repository ──────────────────────────────────────────────────────────────

public interface ITeacherCurriculumRepository
{
    Task<IReadOnlyList<CurriculumUnitDto>> GetCurriculumAsync(string? subject, int? grade, CancellationToken cancellationToken);
    Task<CurriculumUnit?> GetUnitTrackedAsync(Guid unitId, CancellationToken cancellationToken);
    void AddUnit(CurriculumUnit unit);

    Task<CurriculumLesson?> GetLessonTrackedAsync(Guid lessonId, CancellationToken cancellationToken);
    void AddLesson(CurriculumLesson lesson);

    Task<CurriculumProblem?> GetProblemTrackedAsync(Guid problemId, CancellationToken cancellationToken);
    void AddProblem(CurriculumProblem problem);

    void AddAttempt(StudentProblemAttempt attempt);
    Task<IReadOnlyList<StudentProblemAttempt>> GetProblemAttemptsAsync(Guid problemId, CancellationToken cancellationToken);

    Task<GradebookDto> GetClassGradebookAsync(Guid classId, Guid? unitId, string? tab, CancellationToken cancellationToken);
    Task<byte[]> ExportClassGradebookCsvAsync(Guid classId, Guid? unitId, string? tab, CancellationToken cancellationToken);

    Task<StudentCurriculumTreeDto> GetStudentCurriculumTreeAsync(Guid? studentId, string? subject, int? grade, CancellationToken cancellationToken);
    Task<CurriculumProblemDetailDto?> GetProblemDetailAsync(Guid problemId, Guid? studentId, CancellationToken cancellationToken);
    Task<StudentClassCurriculumDto> GetStudentClassCurriculumAsync(Guid studentId, CancellationToken cancellationToken);
    Task EnsureSeedCurriculumAsync(CancellationToken cancellationToken);
}

// ─── DTOs ────────────────────────────────────────────────────────────────────

public sealed record CurriculumProblemDto(
    Guid Id,
    Guid LessonId,
    string TitleAr,
    string TitleEn,
    string StatementAr,
    string StatementEn,
    string Difficulty,
    string Topic,
    string StepsJson,
    string Answer,
    string AcceptedFormatsJson,
    string HintsJson,
    string? SimulationType,
    string? SimulationParamsJson,
    int OrderIndex);

public sealed record CurriculumLessonDto(
    Guid Id,
    Guid UnitId,
    string TitleAr,
    string TitleEn,
    string? SummaryAr,
    string? SummaryEn,
    int OrderIndex,
    string Status,
    IReadOnlyList<CurriculumProblemDto> Problems,
    string? VideoUrl = null,
    string? ShortVideoUrl = null);

public sealed record CurriculumUnitDto(
    Guid Id,
    string Subject,
    int Grade,
    string TitleAr,
    string TitleEn,
    string? DescriptionAr,
    string? DescriptionEn,
    int OrderIndex,
    string Status,
    IReadOnlyList<CurriculumLessonDto> Lessons);

public sealed record CreateCurriculumUnitRequest(
    string Subject,
    int Grade,
    string TitleAr,
    string TitleEn,
    string? DescriptionAr,
    string? DescriptionEn,
    int OrderIndex);

public sealed record UpdateCurriculumUnitRequest(
    string TitleAr,
    string TitleEn,
    string? DescriptionAr,
    string? DescriptionEn,
    int OrderIndex,
    string Status);

/// <param name="VideoUrl">An http(s) link to the lesson's video (YouTube or a file); optional.</param>
public sealed record CreateCurriculumLessonRequest(
    Guid UnitId,
    string TitleAr,
    string TitleEn,
    string? SummaryAr,
    string? SummaryEn,
    int OrderIndex,
    string? VideoUrl = null,
    string? ShortVideoUrl = null);

/// <param name="VideoUrl">The lesson's video link; null keeps it, an empty text removes it.</param>
/// <param name="ShortVideoUrl">The lesson's short vertical video (YouTube Short or TikTok), kept or removed the same way.</param>
public sealed record UpdateCurriculumLessonRequest(
    string TitleAr,
    string TitleEn,
    string? SummaryAr,
    string? SummaryEn,
    int OrderIndex,
    string Status,
    string? VideoUrl = null,
    string? ShortVideoUrl = null);

internal static class LessonVideo
{
    public static readonly Error Invalid = Error.Validation(new Dictionary<string, string[]> { ["videoUrl"] = ["Use an http or https link of up to 500 characters."] });
    public static readonly Error InvalidShort = Error.Validation(new Dictionary<string, string[]> { ["shortVideoUrl"] = ["Use an http or https link of up to 500 characters."] });

    public static bool IsValid(string? url) =>
        string.IsNullOrWhiteSpace(url)
        || (url.Trim().Length <= 500 && Uri.TryCreate(url.Trim(), UriKind.Absolute, out var u) && u.Scheme is "https" or "http");
}

public sealed record CreateCurriculumProblemRequest(
    Guid LessonId,
    string TitleAr,
    string TitleEn,
    string StatementAr,
    string StatementEn,
    string Difficulty,
    string Topic,
    string StepsJson,
    string Answer,
    string AcceptedFormatsJson,
    string HintsJson,
    string? SimulationType,
    string? SimulationParamsJson,
    int OrderIndex);

public sealed record UpdateCurriculumProblemRequest(
    string TitleAr,
    string TitleEn,
    string StatementAr,
    string StatementEn,
    string Difficulty,
    string Topic,
    string StepsJson,
    string Answer,
    string AcceptedFormatsJson,
    string HintsJson,
    string? SimulationType,
    string? SimulationParamsJson,
    int OrderIndex);

public sealed record SubmitProblemAttemptRequest(
    string StepsJson,
    int? ErrorStep,
    int Score,
    int TimeSeconds);

public sealed record ProblemAttemptDto(
    Guid Id,
    Guid StudentId,
    Guid ProblemId,
    int Score,
    int TimeSeconds,
    DateTime AttemptedUtc);

public sealed record GradebookColumnDto(
    Guid Id,
    string Title,
    int MaxScore);

public sealed record GradebookRowDto(
    Guid StudentId,
    string StudentName,
    IReadOnlyList<decimal?> Scores,
    decimal? Average);

public sealed record GradebookDto(
    Guid ClassId,
    string ClassName,
    IReadOnlyList<GradebookColumnDto> Columns,
    IReadOnlyList<GradebookRowDto> Rows,
    IReadOnlyList<decimal?> ColumnAverages);

// ─── Handlers ────────────────────────────────────────────────────────────────

/// <summary>A teacher edits only the units they made (shared platform units have no owner and stay read-only).</summary>
internal static class CurriculumOwnership
{
    public static readonly Error NotYours = new("CURRICULUM_NOT_YOURS", "You can only change units, lessons and problems you created.", ErrorType.Forbidden);

    public static async Task<Error?> CheckUnitAsync(ITeacherCurriculumRepository repo, Guid unitId, Guid teacherId, CancellationToken ct) =>
        await repo.GetUnitTrackedAsync(unitId, ct) is { } unit && unit.TeacherId != teacherId ? NotYours : null;
}

public sealed class GetCurriculumHandler(ITeacherCurriculumRepository repo)
{
    public async Task<Result<IReadOnlyList<CurriculumUnitDto>>> HandleAsync(string? subject, int? grade, CancellationToken cancellationToken) =>
        (await repo.GetCurriculumAsync(subject, grade, cancellationToken)).ToList();
}

public sealed class CreateCurriculumUnitHandler(
    ICurrentTeacher currentTeacher,
    ITeacherCurriculumRepository repo,
    IUnitOfWork unitOfWork,
    TimeProvider clock)
{
    public async Task<Result<CurriculumUnitDto>> HandleAsync(CreateCurriculumUnitRequest request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Subject))
            return new Error("INVALID_SUBJECT", "Subject is required.", ErrorType.Validation);
        if (string.IsNullOrWhiteSpace(request.TitleAr) && string.IsNullOrWhiteSpace(request.TitleEn))
            return new Error("INVALID_TITLE", "Title is required.", ErrorType.Validation);

        var now = clock.GetUtcNow().UtcDateTime;
        var unit = new CurriculumUnit(
            currentTeacher.Id,
            request.Subject,
            request.Grade,
            request.TitleAr,
            request.TitleEn,
            request.DescriptionAr,
            request.DescriptionEn,
            request.OrderIndex,
            "Published",
            now);

        repo.AddUnit(unit);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return new CurriculumUnitDto(unit.Id, unit.Subject, unit.Grade, unit.TitleAr, unit.TitleEn, unit.DescriptionAr, unit.DescriptionEn, unit.OrderIndex, unit.Status, []);
    }
}

public sealed class UpdateCurriculumUnitHandler(
    ITeacherCurriculumRepository repo,
    IUnitOfWork unitOfWork,
    ICurrentTeacher currentTeacher)
{
    public async Task<Result<CurriculumUnitDto>> HandleAsync(Guid id, UpdateCurriculumUnitRequest request, CancellationToken cancellationToken)
    {
        var unit = await repo.GetUnitTrackedAsync(id, cancellationToken);
        if (unit is null) return new Error("UNIT_NOT_FOUND", "Unit not found.", ErrorType.NotFound);
        if (unit.TeacherId != currentTeacher.Id) return CurriculumOwnership.NotYours;

        unit.Update(request.TitleAr, request.TitleEn, request.DescriptionAr, request.DescriptionEn, request.OrderIndex, request.Status);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return new CurriculumUnitDto(unit.Id, unit.Subject, unit.Grade, unit.TitleAr, unit.TitleEn, unit.DescriptionAr, unit.DescriptionEn, unit.OrderIndex, unit.Status, []);
    }
}

public sealed class CreateCurriculumLessonHandler(
    ITeacherCurriculumRepository repo,
    IUnitOfWork unitOfWork,
    TimeProvider clock,
    ICurrentTeacher currentTeacher)
{
    public async Task<Result<CurriculumLessonDto>> HandleAsync(CreateCurriculumLessonRequest request, CancellationToken cancellationToken)
    {
        var unit = await repo.GetUnitTrackedAsync(request.UnitId, cancellationToken);
        if (unit is null) return new Error("UNIT_NOT_FOUND", "Unit not found.", ErrorType.NotFound);
        if (unit.TeacherId != currentTeacher.Id) return CurriculumOwnership.NotYours;
        if (!LessonVideo.IsValid(request.VideoUrl)) return LessonVideo.Invalid;
        if (!LessonVideo.IsValid(request.ShortVideoUrl)) return LessonVideo.InvalidShort;

        var now = clock.GetUtcNow().UtcDateTime;
        var lesson = new CurriculumLesson(
            request.UnitId,
            request.TitleAr,
            request.TitleEn,
            request.SummaryAr,
            request.SummaryEn,
            request.OrderIndex,
            "Published",
            now);

        lesson.SetVideo(request.VideoUrl);
        lesson.SetShortVideo(request.ShortVideoUrl);
        repo.AddLesson(lesson);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return new CurriculumLessonDto(lesson.Id, lesson.UnitId, lesson.TitleAr, lesson.TitleEn, lesson.SummaryAr, lesson.SummaryEn, lesson.OrderIndex, lesson.Status, [], lesson.VideoUrl, lesson.ShortVideoUrl);
    }
}

public sealed class UpdateCurriculumLessonHandler(
    ITeacherCurriculumRepository repo,
    IUnitOfWork unitOfWork,
    ICurrentTeacher currentTeacher)
{
    public async Task<Result<CurriculumLessonDto>> HandleAsync(Guid id, UpdateCurriculumLessonRequest request, CancellationToken cancellationToken)
    {
        var lesson = await repo.GetLessonTrackedAsync(id, cancellationToken);
        if (lesson is null) return new Error("LESSON_NOT_FOUND", "Lesson not found.", ErrorType.NotFound);
        if (await CurriculumOwnership.CheckUnitAsync(repo, lesson.UnitId, currentTeacher.Id, cancellationToken) is { } notYours) return notYours;

        if (!LessonVideo.IsValid(request.VideoUrl)) return LessonVideo.Invalid;
        if (!LessonVideo.IsValid(request.ShortVideoUrl)) return LessonVideo.InvalidShort;

        lesson.Update(request.TitleAr, request.TitleEn, request.SummaryAr, request.SummaryEn, request.OrderIndex, request.Status);
        if (request.VideoUrl is not null) lesson.SetVideo(request.VideoUrl);
        if (request.ShortVideoUrl is not null) lesson.SetShortVideo(request.ShortVideoUrl);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return new CurriculumLessonDto(lesson.Id, lesson.UnitId, lesson.TitleAr, lesson.TitleEn, lesson.SummaryAr, lesson.SummaryEn, lesson.OrderIndex, lesson.Status, [], lesson.VideoUrl, lesson.ShortVideoUrl);
    }
}

public sealed class CreateCurriculumProblemHandler(
    ITeacherCurriculumRepository repo,
    IUnitOfWork unitOfWork,
    TimeProvider clock,
    ICurrentTeacher currentTeacher)
{
    public async Task<Result<CurriculumProblemDto>> HandleAsync(CreateCurriculumProblemRequest request, CancellationToken cancellationToken)
    {
        var lesson = await repo.GetLessonTrackedAsync(request.LessonId, cancellationToken);
        if (lesson is null) return new Error("LESSON_NOT_FOUND", "Lesson not found.", ErrorType.NotFound);
        if (await CurriculumOwnership.CheckUnitAsync(repo, lesson.UnitId, currentTeacher.Id, cancellationToken) is { } notYours) return notYours;

        var now = clock.GetUtcNow().UtcDateTime;
        var prob = new CurriculumProblem(
            request.LessonId,
            request.TitleAr,
            request.TitleEn,
            request.StatementAr,
            request.StatementEn,
            request.Difficulty,
            request.Topic,
            request.StepsJson,
            request.Answer,
            request.AcceptedFormatsJson,
            request.HintsJson,
            request.SimulationType,
            request.SimulationParamsJson,
            request.OrderIndex,
            now);

        repo.AddProblem(prob);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return new CurriculumProblemDto(
            prob.Id, prob.LessonId, prob.TitleAr, prob.TitleEn, prob.StatementAr, prob.StatementEn, prob.Difficulty, prob.Topic,
            prob.StepsJson, prob.Answer, prob.AcceptedFormatsJson, prob.HintsJson, prob.SimulationType, prob.SimulationParamsJson, prob.OrderIndex);
    }
}

public sealed class UpdateCurriculumProblemHandler(
    ITeacherCurriculumRepository repo,
    IUnitOfWork unitOfWork,
    ICurrentTeacher currentTeacher)
{
    public async Task<Result<CurriculumProblemDto>> HandleAsync(Guid id, UpdateCurriculumProblemRequest request, CancellationToken cancellationToken)
    {
        var prob = await repo.GetProblemTrackedAsync(id, cancellationToken);
        if (prob is null) return new Error("PROBLEM_NOT_FOUND", "Problem not found.", ErrorType.NotFound);
        if (await repo.GetLessonTrackedAsync(prob.LessonId, cancellationToken) is { } lesson
            && await CurriculumOwnership.CheckUnitAsync(repo, lesson.UnitId, currentTeacher.Id, cancellationToken) is { } notYours) return notYours;

        prob.Update(
            request.TitleAr,
            request.TitleEn,
            request.StatementAr,
            request.StatementEn,
            request.Difficulty,
            request.Topic,
            request.StepsJson,
            request.Answer,
            request.AcceptedFormatsJson,
            request.HintsJson,
            request.SimulationType,
            request.SimulationParamsJson,
            request.OrderIndex);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return new CurriculumProblemDto(
            prob.Id, prob.LessonId, prob.TitleAr, prob.TitleEn, prob.StatementAr, prob.StatementEn, prob.Difficulty, prob.Topic,
            prob.StepsJson, prob.Answer, prob.AcceptedFormatsJson, prob.HintsJson, prob.SimulationType, prob.SimulationParamsJson, prob.OrderIndex);
    }
}

public sealed class SubmitProblemAttemptHandler(
    ICurrentStudent currentStudent,
    ITeacherCurriculumRepository repo,
    IUnitOfWork unitOfWork,
    TimeProvider clock)
{
    public async Task<Result<ProblemAttemptDto>> HandleAsync(Guid problemId, SubmitProblemAttemptRequest request, CancellationToken cancellationToken)
    {
        var prob = await repo.GetProblemTrackedAsync(problemId, cancellationToken);
        if (prob is null) return new Error("PROBLEM_NOT_FOUND", "Problem not found.", ErrorType.NotFound);

        var now = clock.GetUtcNow().UtcDateTime;
        var attempt = new StudentProblemAttempt(
            currentStudent.Id,
            problemId,
            request.StepsJson,
            request.ErrorStep,
            request.Score,
            request.TimeSeconds,
            now);

        repo.AddAttempt(attempt);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return new ProblemAttemptDto(attempt.Id, attempt.StudentId, attempt.ProblemId, attempt.Score, attempt.TimeSeconds, attempt.AttemptedUtc);
    }
}

public sealed class GetClassGradebookHandler(ITeacherCurriculumRepository repo)
{
    public async Task<Result<GradebookDto>> HandleAsync(Guid classId, Guid? unitId, string? tab, CancellationToken cancellationToken) =>
        await repo.GetClassGradebookAsync(classId, unitId, tab, cancellationToken);
}

public sealed class ExportClassGradebookCsvHandler(ITeacherCurriculumRepository repo)
{
    public async Task<Result<byte[]>> HandleAsync(Guid classId, Guid? unitId, string? tab, CancellationToken cancellationToken) =>
        await repo.ExportClassGradebookCsvAsync(classId, unitId, tab, cancellationToken);
}

// ─── Student Curriculum DTOs ─────────────────────────────────────────────────

public sealed record StudentCurriculumProblemDto(
    Guid Id,
    Guid LessonId,
    string TitleAr,
    string TitleEn,
    string Difficulty,
    string Topic,
    int OrderIndex,
    bool IsCompleted,
    int? BestScore,
    int AttemptsCount);

public sealed record StudentCurriculumLessonDto(
    Guid Id,
    Guid UnitId,
    string TitleAr,
    string TitleEn,
    string? SummaryAr,
    string? SummaryEn,
    int OrderIndex,
    string Status,
    int TotalProblems,
    int CompletedProblems,
    IReadOnlyList<StudentCurriculumProblemDto> Problems);

public sealed record StudentCurriculumUnitDto(
    Guid Id,
    string Subject,
    int Grade,
    string TitleAr,
    string TitleEn,
    string? DescriptionAr,
    string? DescriptionEn,
    int OrderIndex,
    string Status,
    int TotalLessons,
    int CompletedLessons,
    IReadOnlyList<StudentCurriculumLessonDto> Lessons);

public sealed record StudentCurriculumTreeDto(
    string Subject,
    int? Grade,
    int TotalUnits,
    int CompletedProblems,
    IReadOnlyList<StudentCurriculumUnitDto> Units);

public sealed record ProblemAttemptHistoryDto(
    Guid Id,
    int Score,
    int TimeSeconds,
    int? ErrorStep,
    string StepsJson,
    DateTime AttemptedUtc);

public sealed record CurriculumProblemDetailDto(
    Guid Id,
    Guid LessonId,
    string TitleAr,
    string TitleEn,
    string StatementAr,
    string StatementEn,
    string Difficulty,
    string Topic,
    string StepsJson,
    string Answer,
    string AcceptedFormatsJson,
    string HintsJson,
    string? SimulationType,
    string? SimulationParamsJson,
    int OrderIndex,
    bool IsCompleted,
    int? BestScore,
    IReadOnlyList<ProblemAttemptHistoryDto> Attempts);

public sealed record ClassTeacherSummaryDto(
    Guid Id,
    string FullName,
    IReadOnlyList<string> Subjects);

public sealed record StudentClassCurriculumDto(
    Guid? ClassId,
    string? ClassName,
    int? Grade,
    string? SchoolName,
    IReadOnlyList<ClassTeacherSummaryDto> Teachers,
    IReadOnlyList<CurriculumUnitDto> PublishedUnits,
    IReadOnlyList<StudentAssignmentDto> Assignments);

// ─── Student Curriculum Handlers ─────────────────────────────────────────────

public sealed class GetStudentCurriculumTreeHandler(ITeacherCurriculumRepository repo)
{
    public async Task<StudentCurriculumTreeDto> HandleAsync(Guid? studentId, string? subject, int? grade, CancellationToken cancellationToken)
    {
        await repo.EnsureSeedCurriculumAsync(cancellationToken);
        return await repo.GetStudentCurriculumTreeAsync(studentId, subject, grade, cancellationToken);
    }
}

public sealed class GetCurriculumProblemDetailHandler(ITeacherCurriculumRepository repo)
{
    public async Task<Result<CurriculumProblemDetailDto>> HandleAsync(Guid problemId, Guid? studentId, CancellationToken cancellationToken)
    {
        await repo.EnsureSeedCurriculumAsync(cancellationToken);
        var detail = await repo.GetProblemDetailAsync(problemId, studentId, cancellationToken);
        if (detail is null) return new Error("PROBLEM_NOT_FOUND", "Problem not found.", ErrorType.NotFound);
        return detail;
    }
}

public sealed class GetStudentClassCurriculumHandler(ICurrentStudent currentStudent, ITeacherCurriculumRepository repo)
{
    public async Task<Result<StudentClassCurriculumDto>> HandleAsync(CancellationToken cancellationToken) =>
        await repo.GetStudentClassCurriculumAsync(currentStudent.Id, cancellationToken);
}

