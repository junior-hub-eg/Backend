using JuniorHub.Application.Abstractions;
using JuniorHub.Application.Common;
using JuniorHub.Domain.Enums;

namespace JuniorHub.Application.Students;

/// <summary>The current student's profile (GET /me).</summary>
public sealed class GetMeHandler(ICurrentStudent currentStudent, IStudentRepository students, TimeProvider clock)
{
    public async Task<Result<MeResponse>> HandleAsync(CancellationToken cancellationToken)
    {
        var student = await students.GetWithUserAndSchoolAsync(currentStudent.Id, cancellationToken);
        if (student is null) return StudentErrors.NotFound;

        return new MeResponse(
            student.Id,
            student.User.FullName,
            Names.FirstName(student.User.FullName),
            student.User.Email,
            student.School is { } school ? new SchoolSummary(school.Id, school.Name) : null,
            student.Grade,
            student.ClassName,
            student.PhotoUrl,
            student.TotalXp,
            student.CurrentStreak(SchoolCalendar.Today(clock)),
            student.Gender);
    }
}

public sealed record MeResponse(
    Guid Id, string FullName, string FirstName, string Email, SchoolSummary? School, int? Grade, string? ClassName,
    string? PhotoUrl, int TotalXp, int StreakDays, Gender? Gender);

public sealed record SchoolSummary(Guid Id, string Name);

public static class StudentErrors
{
    public static readonly Error NotFound = new("STUDENT_NOT_FOUND", "We could not find your student profile.", ErrorType.NotFound);
}
