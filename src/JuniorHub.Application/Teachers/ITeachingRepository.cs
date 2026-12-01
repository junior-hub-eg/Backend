using JuniorHub.Domain.Enums;
using JuniorHub.Domain.People;
using JuniorHub.Domain.Teaching;

namespace JuniorHub.Application.Teachers;

/// <summary>What identifies a class's students: its school, grade and name.</summary>
public readonly record struct ClassKey(Guid Id, Guid SchoolId, int Grade, string Name)
{
    public static ClassKey Of(SchoolClass c) => new(c.Id, c.SchoolId, c.Grade, c.Name);
}

/// <summary>A student in one of the classes, with how they got there.</summary>
public sealed record RosterRow(
    Guid ClassId, Guid StudentId, string FullName, string Email, string? PhotoUrl, Gender? Gender, JoinedVia JoinedVia);

public sealed record JoinRequestRow(Guid ClassId, Guid StudentId, string FullName, string? PhotoUrl, Gender? Gender, DateTime RequestedUtc);

public sealed record QuestionRow(
    Guid Id, Guid ClassId, Guid StudentId, string StudentName, string Text, DateTime CreatedUtc, string? Answer, DateTime? AnsweredUtc);

/// <summary>Classes, their students and the teacher's content (23 Oct 2026).</summary>
public interface ITeachingRepository
{
    Task<Teacher?> GetTeacherAsync(Guid teacherId, CancellationToken cancellationToken);

    /// <summary>The teacher with the account, tracked, for the admin to change.</summary>
    Task<Teacher?> FindTeacherAsync(Guid teacherId, CancellationToken cancellationToken);

    /// <summary>Whether the teacher made anything students see or wrote anyone: assignments, plans, events, messages, answers, content.</summary>
    Task<bool> TeacherHasWorkAsync(Guid teacherId, CancellationToken cancellationToken);

    /// <summary>Deletes the teacher, the account and what only belongs to it (settings, sign-in tokens, notifications).</summary>
    Task RemoveTeacherAsync(Guid teacherId, CancellationToken cancellationToken);

    /// <summary>Every teacher with the account and the school, for the admin (27 Oct 2026).</summary>
    Task<IReadOnlyList<Teacher>> GetTeachersAsync(CancellationToken cancellationToken);

    /// <summary>Creates the classes the school's students are in (grade and class name) that do not exist yet.</summary>
    Task EnsureClassesAsync(Guid schoolId, IReadOnlyCollection<int> grades, DateTime nowUtc, CancellationToken cancellationToken);

    Task<IReadOnlyList<SchoolClass>> GetClassesAsync(Guid schoolId, IReadOnlyCollection<int> grades, CancellationToken cancellationToken);
    Task<SchoolClass?> FindClassAsync(Guid classId, CancellationToken cancellationToken);
    Task<SchoolClass?> FindClassByCodeAsync(string code, CancellationToken cancellationToken);
    Task<bool> CodeExistsAsync(string code, CancellationToken cancellationToken);

    /// <summary>
    /// The students of these classes: the school's students with the class's grade and name, unless removed, and the
    /// students whose join request was accepted.
    /// </summary>
    Task<IReadOnlyList<RosterRow>> GetRosterAsync(IReadOnlyCollection<ClassKey> classes, CancellationToken cancellationToken);

    Task<IReadOnlyList<JoinRequestRow>> GetJoinRequestsAsync(IReadOnlyCollection<Guid> classIds, CancellationToken cancellationToken);
    Task<ClassMembership?> FindMembershipAsync(Guid classId, Guid studentId, CancellationToken cancellationToken);

    /// <summary>The student's school record, to know their own class.</summary>
    Task<Student?> GetStudentAsync(Guid studentId, CancellationToken cancellationToken);

    /// <summary>The classes the student is in or asked to join, with the school's name.</summary>
    Task<IReadOnlyList<(SchoolClass Class, string SchoolName, ClassMembershipStatus Status)>> GetStudentClassesAsync(
        Guid studentId, CancellationToken cancellationToken);

    /// <summary>Days with activity (activity events or lessons passed) since a date, per student.</summary>
    Task<IReadOnlyDictionary<Guid, IReadOnlySet<DateOnly>>> GetActiveDaysAsync(
        IReadOnlyCollection<Guid> studentIds, DateTime sinceUtc, CancellationToken cancellationToken);

    /// <summary>The last activity of each student, ever.</summary>
    Task<IReadOnlyDictionary<Guid, DateTime>> GetLastActivityAsync(IReadOnlyCollection<Guid> studentIds, CancellationToken cancellationToken);

    Task<IReadOnlyList<Assignment>> GetAssignmentsAsync(IReadOnlyCollection<Guid> classIds, CancellationToken cancellationToken);
    Task<Assignment?> FindAssignmentAsync(Guid assignmentId, CancellationToken cancellationToken);
    Task<IReadOnlyList<AssignmentSubmission>> GetSubmissionsAsync(IReadOnlyCollection<Guid> assignmentIds, CancellationToken cancellationToken);
    Task<AssignmentSubmission?> FindSubmissionAsync(Guid assignmentId, Guid studentId, CancellationToken cancellationToken);

    Task<IReadOnlyList<LessonPlanItem>> GetPlanAsync(IReadOnlyCollection<Guid> classIds, CancellationToken cancellationToken);
    Task<LessonPlanItem?> FindPlanItemAsync(Guid itemId, CancellationToken cancellationToken);
    void Remove(LessonPlanItem item);
    void RemoveClass(SchoolClass schoolClass);

    Task<IReadOnlyList<QuestionRow>> GetQuestionsAsync(IReadOnlyCollection<Guid> classIds, bool openOnly, CancellationToken cancellationToken);
    Task<IReadOnlyList<QuestionRow>> GetStudentQuestionsAsync(Guid studentId, CancellationToken cancellationToken);
    Task<StudentQuestion?> FindQuestionAsync(Guid questionId, CancellationToken cancellationToken);

    void Add(object entity);
}
