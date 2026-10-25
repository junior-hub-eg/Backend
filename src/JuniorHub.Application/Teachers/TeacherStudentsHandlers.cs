using JuniorHub.Application.Common;
using JuniorHub.Domain.Enums;

namespace JuniorHub.Application.Teachers;

/// <summary>Curriculum practice per student, for the teacher's Students page (review notes of 25 Oct 2026).</summary>
public interface IStudentPracticeReader
{
    /// <summary>Lessons and problems of the grades' curriculum.</summary>
    Task<(int Lessons, int Problems)> CurriculumSizeAsync(IReadOnlyCollection<int> grades, CancellationToken cancellationToken);
    Task<IReadOnlyDictionary<Guid, StudentPracticeRow>> GetAsync(IReadOnlyCollection<Guid> studentIds, CancellationToken cancellationToken);
}

/// <param name="ProblemsSolved">Problems with a best score of 70 or more.</param>
/// <param name="LessonsDone">Lessons with every problem solved.</param>
public sealed record StudentPracticeRow(int LessonsDone, int ProblemsSolved, int TimeSeconds);

/// <param name="Mastery">Average of the graded assignments in the class, 0 to 100; null before any grade.</param>
/// <param name="Status">From the mastery (or attendance before any grade), as on the class page.</param>
public sealed record TeacherStudentRowDto(
    Guid StudentId, string FullName, string Email, string? PhotoUrl, Gender? Gender, Guid ClassId, string ClassName, int Grade,
    int LessonsDone, int LessonsTotal, int ProblemsSolved, int ProblemsTotal, decimal? Mastery, int TimeSpentMinutes,
    DateTime? LastActiveUtc, ClassStudentStatus Status);

public sealed record TeacherStudentsStatsDto(int Total, int NeedsAssistance, int OnTrack, int TopQuartile, decimal? AverageMastery);

public sealed record TeacherStudentsDto(TeacherStudentsStatsDto Stats, IReadOnlyList<TeacherStudentRowDto> Students);

/// <summary>GET /teacher/students: every student of the teacher's classes (or one class) with their progress.</summary>
public sealed class GetTeacherStudentsHandler(TeacherScopeLoader scopes, ITeachingRepository teaching, IStudentPracticeReader practice, TimeProvider clock)
{
    public async Task<Result<TeacherStudentsDto>> HandleAsync(Guid? classId, CancellationToken cancellationToken)
    {
        var scope = await scopes.LoadAsync(cancellationToken);
        if (!scope.IsSuccess) return scope.Error!;
        var classes = scope.Value!.Classes.Where(c => classId == null || c.Id == classId).ToList();
        if (classId is not null && classes.Count == 0) return TeachingErrors.ClassNotFound;

        var facts = await ClassFacts.LoadAsync(teaching, classes, clock.GetUtcNow().UtcDateTime, cancellationToken, scope.Value.Teacher.SubjectList());
        var ids = facts.Roster.Select(r => r.StudentId).Distinct().ToList();
        var (lessons, problems) = await practice.CurriculumSizeAsync(classes.Select(c => c.Grade).Distinct().ToList(), cancellationToken);
        var progress = await practice.GetAsync(ids, cancellationToken);

        var rows = facts.Roster.Select(r =>
        {
            var c = classes.First(x => x.Id == r.ClassId);
            var p = progress.GetValueOrDefault(r.StudentId) ?? new StudentPracticeRow(0, 0, 0);
            return new TeacherStudentRowDto(r.StudentId, r.FullName, r.Email, r.PhotoUrl, r.Gender, c.Id, c.Name, c.Grade,
                p.LessonsDone, lessons, p.ProblemsSolved, problems, facts.Mastery(c.Id, r.StudentId), p.TimeSeconds / 60,
                facts.LastActivity.TryGetValue(r.StudentId, out var last) ? last : null, facts.Status(c.Id, r.StudentId));
        }).OrderBy(r => r.ClassName).ThenBy(r => r.FullName).ToList();

        var masteries = rows.Where(r => r.Mastery is not null).Select(r => r.Mastery!.Value).ToList();
        var stats = new TeacherStudentsStatsDto(rows.Count,
            rows.Count(r => r.Status == ClassStudentStatus.NeedsAssistance),
            rows.Count(r => r.Status == ClassStudentStatus.OnTrack),
            rows.Count(r => r.Status == ClassStudentStatus.TopQuartile),
            masteries.Count == 0 ? null : ClassFacts.Round(masteries.Average()));
        return new TeacherStudentsDto(stats, rows);
    }
}
