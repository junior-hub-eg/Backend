using JuniorHub.Application.Common;
using JuniorHub.Domain.Enums;
using JuniorHub.Domain.People;

namespace JuniorHub.Application.Teachers;

// The admin watches the teachers as it watches the students and the mentors (27 Oct 2026): every teacher with their classes,
// students, grading and questions. One teacher's own pages are the teacher handlers run for that teacher (admin/teachers/{id}/...).

/// <param name="WeeklyActive">Students of the classes active in the last 7 days.</param>
/// <param name="ToGrade">Submissions of the teacher's assignments not graded yet.</param>
/// <param name="Overdue">Assignments past the due date with submissions not graded yet.</param>
/// <param name="AverageScore">Average graded score in the teacher's assignments, 0 to 100; null before any grade.</param>
public sealed record AdminTeacherDto(
    Guid Id,
    string FullName,
    string Email,
    UserStatus Status,
    Guid SchoolId,
    string SchoolName,
    IReadOnlyList<SchoolSubject> Subjects,
    IReadOnlyList<int> Grades,
    int Classes,
    int Students,
    int WeeklyActive,
    int Assignments,
    int ToGrade,
    int Overdue,
    int OpenQuestions,
    decimal? AverageScore,
    DateTime? LastLoginUtc,
    DateTime CreatedUtc);

public sealed record AdminTeachersStatsDto(int Teachers, int Active, int Students, int ToGrade, int OpenQuestions, decimal? AverageScore);

public sealed record AdminTeachersPageDto(AdminTeachersStatsDto Stats, IReadOnlyList<AdminTeacherDto> Teachers);

public static class AdminTeacherErrors
{
    public static readonly Error NotFound = new("TEACHER_NOT_FOUND", "We could not find this teacher.", ErrorType.NotFound);
}

/// <summary>A teacher's numbers: their school's classes in their grades, and the assignments of their subjects there.</summary>
internal static class AdminTeacherRow
{
    public static async Task<AdminTeacherDto> LoadAsync(ITeachingRepository teaching, Teacher t, DateTime now, CancellationToken ct)
    {
        var classes = await teaching.GetClassesAsync(t.SchoolId, t.GradeList(), ct);
        var facts = await ClassFacts.LoadAsync(teaching, classes, now, ct, t.SubjectList());
        var students = facts.Roster.Select(r => r.StudentId).Distinct().ToList();
        var pending = facts.Submissions.Where(s => !s.IsGraded).ToList();
        var questions = classes.Count == 0 ? [] : await teaching.GetQuestionsAsync(classes.Select(c => c.Id).ToList(), openOnly: true, ct);
        var graded = from a in facts.Assignments
                     join s in facts.Submissions on a.Id equals s.AssignmentId
                     where s.IsGraded
                     select ClassFacts.Percent(s, a);

        return new AdminTeacherDto(
            t.Id, t.User.FullName, t.User.Email, t.User.Status, t.SchoolId, t.School.Name, t.SubjectList(), t.GradeList(),
            classes.Count, students.Count, students.Count(facts.ActiveThisWeek), facts.Assignments.Count, pending.Count,
            facts.Assignments.Count(a => a.DueUtc < now && pending.Any(s => s.AssignmentId == a.Id)), questions.Count,
            ClassFacts.Average(graded), t.User.LastLoginUtc, t.User.CreatedUtc);
    }
}

/// <summary>GET admin/teachers: every teacher with classes, students, grading and questions, and the numbers on top.</summary>
public sealed class GetAdminTeachersHandler(ITeachingRepository teaching, TimeProvider clock)
{
    public async Task<Result<AdminTeachersPageDto>> HandleAsync(CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        var rows = new List<AdminTeacherDto>();
        foreach (var t in await teaching.GetTeachersAsync(cancellationToken))
            rows.Add(await AdminTeacherRow.LoadAsync(teaching, t, now, cancellationToken));

        var active = rows.Where(r => r.Status == UserStatus.Active).ToList();
        var scored = active.Where(r => r.AverageScore is not null).Select(r => r.AverageScore!.Value);
        return new AdminTeachersPageDto(
            new AdminTeachersStatsDto(rows.Count, active.Count, active.Sum(r => r.Students), active.Sum(r => r.ToGrade),
                active.Sum(r => r.OpenQuestions), ClassFacts.Average(scored)),
            rows);
    }
}

/// <summary>GET admin/teachers/{id}: one teacher's row.</summary>
public sealed class GetAdminTeacherHandler(ITeachingRepository teaching, TimeProvider clock)
{
    public async Task<Result<AdminTeacherDto>> HandleAsync(Guid teacherId, CancellationToken cancellationToken) =>
        await teaching.GetTeacherAsync(teacherId, cancellationToken) is { } t
            ? await AdminTeacherRow.LoadAsync(teaching, t, clock.GetUtcNow().UtcDateTime, cancellationToken)
            : AdminTeacherErrors.NotFound;
}
