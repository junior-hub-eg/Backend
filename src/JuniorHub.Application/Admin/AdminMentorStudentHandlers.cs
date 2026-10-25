using FluentValidation;
using JuniorHub.Application.Abstractions;
using JuniorHub.Application.Common;
using JuniorHub.Domain.Activity;
using JuniorHub.Domain.Enums;
using JuniorHub.Domain.Mentorship;

namespace JuniorHub.Application.Admin;

public sealed class GetAdminMentorStudentsHandler(
    IAdminRepository admin)
{
    public async Task<Result<IReadOnlyList<AdminMentorStudentDto>>>
        HandleAsync(
            Guid mentorId,
            CancellationToken cancellationToken)
    {
        if (await admin.FindMentorAsync(
                mentorId, cancellationToken) is null)
            return AdminErrors.MentorNotFound;

        return (await admin.GetMentorStudentsAsync(
            mentorId, cancellationToken)).ToList();
    }
}

public sealed class GetAdminAvailableMentorStudentsHandler(
    IAdminRepository admin)
{
    public async Task<Result<IReadOnlyList<AdminAvailableMentorStudentDto>>>
        HandleAsync(
            Guid mentorId,
            CancellationToken cancellationToken)
    {
        var mentor = await admin.FindMentorAsync(
            mentorId, cancellationToken);

        if (mentor is null)
            return AdminErrors.MentorNotFound;

        if (!mentor.IsActive)
            return AdminErrors.MentorNotActive;

        return (await admin.GetAvailableMentorStudentsAsync(
            mentor.TrackId, cancellationToken)).ToList();
    }
}

public sealed class AssignStudentToMentorRequestValidator
    : AbstractValidator<AssignStudentToMentorRequest>
{
    public AssignStudentToMentorRequestValidator()
    {
        RuleFor(x => x.StudentId)
            .NotEmpty()
            .WithMessage("Choose a student.");
    }
}

public sealed class AssignStudentToMentorHandler(
    IValidator<AssignStudentToMentorRequest> validator,
    IAdminRepository admin,
    IUnitOfWork unitOfWork,
    TimeProvider clock)
{
    public async Task<Result<AdminMentorStudentDto>> HandleAsync(
        Guid mentorId,
        AssignStudentToMentorRequest request,
        CancellationToken cancellationToken)
    {
        if (await validator.ValidateToErrorAsync(
                request, cancellationToken) is { } invalid)
            return invalid;

        var mentor = await admin.FindMentorAsync(
            mentorId, cancellationToken);

        if (mentor is null)
            return AdminErrors.MentorNotFound;

        if (!mentor.IsActive)
            return AdminErrors.MentorNotActive;

        var student = await admin.FindStudentAsync(
            request.StudentId, cancellationToken);

        if (student is null)
            return AdminErrors.StudentNotFound;

        // The student must currently be learning this mentor's track.
        if (!await admin.IsLearningTrackAsync(
                student.Id,
                mentor.TrackId,
                cancellationToken))
            return AdminErrors.MentorNotInStudentTracks;

        // This operation adds a mentor; it does not replace an existing one.
        var currentAssignment = await admin.FindOpenAssignmentAsync(
            student.Id,
            mentor.TrackId,
            cancellationToken);

        if (currentAssignment is not null)
            return AdminErrors.StudentAlreadyHasMentor;

        var now = clock.GetUtcNow().UtcDateTime;

        admin.Add(new MentorAssignment(
            student.Id,
            mentor.Id,
            mentor.TrackId,
            now));

        admin.Add(new ActivityEvent(
            student.Id,
            student.SchoolId,
            ActivityType.MentorChosen,
            $"Got {mentor.FullName} as mentor",
            mentor.Id,
            now));

        await unitOfWork.SaveChangesAsync(cancellationToken);

        var assignedStudent =
            (await admin.GetMentorStudentsAsync(
                mentor.Id, cancellationToken))
            .Single(s => s.Id == student.Id);

        return assignedStudent;
    }
}