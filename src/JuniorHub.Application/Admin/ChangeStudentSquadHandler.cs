using JuniorHub.Application.Abstractions;
using JuniorHub.Application.Common;
using JuniorHub.Application.Interns;
using JuniorHub.Application.Students;
using JuniorHub.Domain.Enums;
using JuniorHub.Domain.Interns;

namespace JuniorHub.Application.Admin;

public sealed class ChangeStudentSquadHandler(
    IStudentRepository students,
    IInternsRepository interns,
    IUnitOfWork unitOfWork,
    TimeProvider clock,
    GetAdminStudentHandler getAdminStudent)
{
    private static readonly Error StudentNotFound =
        new("STUDENT_NOT_FOUND", "Student was not found.", ErrorType.NotFound);

    private static readonly Error SquadNotFound =
        new("SQUAD_NOT_FOUND", "The requested squad was not found in the student's school.", ErrorType.NotFound);

    private static readonly Error SquadNameRequired =
        new("SQUAD_NAME_REQUIRED", "Squad name is required.", ErrorType.Validation);

    private static readonly Error CurrentSquadNotFound =
        new("CURRENT_SQUAD_NOT_FOUND", "The student has no current squad to change.", ErrorType.Conflict);

    private static readonly Error SameSquad =
        new("SAME_SQUAD", "The student is already assigned to this squad.", ErrorType.Conflict);

    private static readonly Error SquadNotAvailable =
        new("SQUAD_NOT_AVAILABLE", "Students can only be moved into a squad that is in progress.", ErrorType.Conflict);

    public async Task<Result<AdminStudentDetailDto>> HandleAsync(
        Guid studentId,
        ChangeStudentSquadRequest request,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.SquadName))
            return SquadNameRequired;

        // 1. Make sure the student exists.
        var student = await students.GetWithUserAndSchoolAsync(
            studentId, cancellationToken);

        if (student is null)
            return StudentNotFound;

        // 2. Find the student's current membership.
        var currentMember = await interns.GetCurrentMemberByStudentIdAsync(
            studentId, cancellationToken);

        if (currentMember is null)
            return CurrentSquadNotFound;

        // 3. Find the requested squad within the same school.
        var squadName = request.SquadName.Trim();

        var targetSquad = await interns.GetSquadByNameAsync(
            student.SchoolId, squadName, cancellationToken);

        if (targetSquad is null)
            return SquadNotFound;

        // 4. Reject a no-op request.
        if (currentMember.SquadId == targetSquad.Id)
            return SameSquad;

        // 5. Do not assign students to a project that is in review or completed.
        if (targetSquad.ProjectStatus != ProjectStatus.InProgress)
            return SquadNotAvailable;

        // 6. Preserve the old membership as history.
        var now = clock.GetUtcNow().UtcDateTime;
        currentMember.LeftUtc = now;

        // 7. Create the new current membership, retaining the student's role.
        interns.Add(new SquadMember
        {
            StudentId = studentId,
            SquadId = targetSquad.Id,
            Role = currentMember.Role,
            JoinedUtc = now
        });

        // 8. Save the old and new membership changes together.
        await unitOfWork.SaveChangesAsync(cancellationToken);

        // 9. Return the student's refreshed details, including the new SquadName.
        return await getAdminStudent.HandleAsync(
            studentId, cancellationToken);
    }
}