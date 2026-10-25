using JuniorHub.Application.Abstractions;
using JuniorHub.Application.Common;
using JuniorHub.Application.Mentorship;
using JuniorHub.Application.Platform;
using JuniorHub.Application.Students;
using JuniorHub.Domain.Activity;
using JuniorHub.Domain.Enums;
using JuniorHub.Domain.Mentorship;

namespace JuniorHub.Application.Admin;

/// <summary>Reads for the requests the admin decides on (review notes of 25 Oct 2026).</summary>
public interface IAdminRequestsRepository
{
    /// <summary>Pending mentor change requests, oldest first, with the people's names.</summary>
    Task<IReadOnlyList<AdminMentorRequestDto>> GetMentorChangeRequestsAsync(CancellationToken cancellationToken);
}

/// <param name="CurrentMentor">The mentor when the student asked; null if they had none.</param>
public sealed record AdminMentorRequestDto(
    Guid Id,
    AdminPersonDto Student,
    string TrackCode,
    string TrackName,
    AdminPersonDto? CurrentMentor,
    AdminPersonDto RequestedMentor,
    DateTime CreatedUtc);

/// <param name="Reason">Optional; shown to the person in the notification.</param>
public sealed record DecideRequestBody(string? Reason);

public static class AdminRequestErrors
{
    public static readonly Error RequestNotFound = new("REQUEST_NOT_FOUND", "We could not find this request.", ErrorType.NotFound);
}

public sealed class GetMentorChangeRequestsHandler(IAdminRequestsRepository requests)
{
    public async Task<Result<IReadOnlyList<AdminMentorRequestDto>>> HandleAsync(CancellationToken cancellationToken) =>
        (await requests.GetMentorChangeRequestsAsync(cancellationToken)).ToList();
}

/// <summary>The admin accepts the change: the open assignment in the track ends and the requested mentor starts.</summary>
public sealed class ApproveMentorChangeHandler(
    IMentorshipRepository mentorship, IStudentRepository students, IUnitOfWork unitOfWork, NotificationService notifications, TimeProvider clock)
{
    public async Task<Result<bool>> HandleAsync(Guid requestId, CancellationToken cancellationToken)
    {
        var request = await mentorship.FindChangeRequestAsync(requestId, cancellationToken);
        if (request is null) return AdminRequestErrors.RequestNotFound;
        var mentor = await mentorship.GetMentorAsync(request.RequestedMentorId, cancellationToken);
        if (mentor is null) return MentorshipErrors.MentorNotFound;

        var now = clock.GetUtcNow().UtcDateTime;
        request.Approve(now);
        var open = (await mentorship.GetAssignmentsAsync(request.StudentId, cancellationToken))
            .FirstOrDefault(a => a.IsCurrent && a.TrackId == request.TrackId);
        if (open?.MentorId != mentor.Id)
        {
            open?.End(now);
            mentorship.Add(new MentorAssignment(request.StudentId, mentor.Id, request.TrackId, now));
            var student = await students.GetWithUserAndSchoolAsync(request.StudentId, cancellationToken);
            mentorship.Add(new ActivityEvent(request.StudentId, student?.SchoolId, ActivityType.MentorChosen, $"Got {mentor.FullName} as mentor", mentor.Id, now));
        }
        await unitOfWork.SaveChangesAsync(cancellationToken);

        await notifications.SendAsync(request.StudentId, NotificationType.MentorChangeApproved, "/learner/mentorship", mentor.FullName,
            $"تمت الموافقة على طلبك: {mentor.FullName} أصبح مرشدك", $"Your request was approved: {mentor.FullName} is now your mentor", cancellationToken);
        await notifications.SendAsync(mentor.Id, NotificationType.StudentAssigned, "/mentor/dashboard", null,
            "انضم إليك طالب جديد", "A new student was assigned to you", cancellationToken);
        return true;
    }
}

public sealed class RejectMentorChangeHandler(
    IMentorshipRepository mentorship, IUnitOfWork unitOfWork, NotificationService notifications, TimeProvider clock)
{
    public async Task<Result<bool>> HandleAsync(Guid requestId, DecideRequestBody body, CancellationToken cancellationToken)
    {
        var request = await mentorship.FindChangeRequestAsync(requestId, cancellationToken);
        if (request is null) return AdminRequestErrors.RequestNotFound;

        request.Reject(body.Reason, clock.GetUtcNow().UtcDateTime);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        await notifications.SendAsync(request.StudentId, NotificationType.MentorChangeRejected, "/learner/mentorship", request.Reason,
            "لم تتم الموافقة على طلب تغيير المرشد", "Your mentor change request was not approved", cancellationToken);
        return true;
    }
}
