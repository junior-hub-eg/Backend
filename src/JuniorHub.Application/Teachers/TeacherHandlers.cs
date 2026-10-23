using JuniorHub.Application.Abstractions;
using JuniorHub.Application.Common;
using JuniorHub.Domain.Enums;

namespace JuniorHub.Application.Teachers;

/// <summary>School teachers (23 Oct 2026). The teacher dashboard is built separately; this is the account part.</summary>
public interface ITeacherRepository
{
    Task<TeacherProfileDto?> GetProfileAsync(Guid teacherId, CancellationToken cancellationToken);
}

/// <summary>The signed-in teacher.</summary>
public interface ICurrentTeacher
{
    Guid Id { get; }
}

public sealed record TeacherProfileDto(
    Guid Id, string FullName, string FirstName, string Email, TeacherSchoolDto School, IReadOnlyList<SchoolSubject> Subjects, IReadOnlyList<int> Grades);

public sealed record TeacherSchoolDto(Guid Id, string Name);

public static class TeacherErrors
{
    public static readonly Error NotFound = new("TEACHER_NOT_FOUND", "We could not find your teacher profile.", ErrorType.NotFound);
}

/// <summary>GET teacher/me: the signed-in teacher's profile.</summary>
public sealed class GetTeacherHandler(ICurrentTeacher current, ITeacherRepository teachers)
{
    public async Task<Result<TeacherProfileDto>> HandleAsync(CancellationToken cancellationToken) =>
        await teachers.GetProfileAsync(current.Id, cancellationToken) is { } teacher ? teacher : TeacherErrors.NotFound;
}
