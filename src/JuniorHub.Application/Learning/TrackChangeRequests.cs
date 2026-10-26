using JuniorHub.Application.Abstractions;
using JuniorHub.Application.Admin;
using JuniorHub.Application.Common;
using JuniorHub.Application.Platform;
using JuniorHub.Domain.Enums;
using JuniorHub.Domain.Tracks;

namespace JuniorHub.Application.Learning;

/// <summary>Students' requests to change track, which the admin decides on (26 Oct 2026).</summary>
public interface ITrackChangeRequests
{
    void Add(TrackChangeRequest request);
    Task<TrackChangeRequest?> FindAsync(Guid id, CancellationToken cancellationToken);
    /// <summary>The student's pending request, tracked, if any.</summary>
    Task<TrackChangeRequest?> FindPendingAsync(Guid studentId, CancellationToken cancellationToken);
    /// <summary>Pending requests, oldest first, with the student and the two tracks.</summary>
    Task<IReadOnlyList<AdminTrackChangeRequestDto>> GetPendingAsync(CancellationToken cancellationToken);
}

/// <param name="CurrentTrack">The track in focus when the student asked.</param>
/// <param name="Level">The placement test's level, when the request came from it.</param>
public sealed record AdminTrackChangeRequestDto(
    Guid Id, AdminPersonDto Student, TrackRefDto? CurrentTrack, TrackRefDto RequestedTrack, string? Level, DateTime CreatedUtc);

public sealed record TrackRefDto(string Code, string Name);

public sealed class GetTrackChangeRequestsHandler(ITrackChangeRequests requests)
{
    public async Task<Result<IReadOnlyList<AdminTrackChangeRequestDto>>> HandleAsync(CancellationToken cancellationToken) =>
        (await requests.GetPendingAsync(cancellationToken)).ToList();
}

/// <summary>The admin accepts: the student starts the requested track and it goes in focus (with a mentor when it has one).</summary>
public sealed class ApproveTrackChangeHandler(
    ITrackChangeRequests requests, ILearningRepository learning, SelectTrackHandler selectTrack, IUnitOfWork unitOfWork,
    NotificationService notifications, TimeProvider clock)
{
    public async Task<Result<bool>> HandleAsync(Guid requestId, CancellationToken cancellationToken)
    {
        var request = await requests.FindAsync(requestId, cancellationToken);
        if (request is null || !request.IsPending) return AdminRequestErrors.RequestNotFound;
        var track = (await learning.GetTracksAsync(cancellationToken)).FirstOrDefault(t => t.Id == request.RequestedTrackId);
        if (track is null) return LearningErrors.TrackNotFound;

        request.Approve(clock.GetUtcNow().UtcDateTime);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        var selected = await selectTrack.SelectForAsync(request.StudentId, track.Code, request.Level, viaRequest: false, cancellationToken);
        if (!selected.IsSuccess) return selected.Error!;

        await notifications.SendAsync(request.StudentId, NotificationType.TrackChangeApproved, "/learner/ai-curriculum", track.Name,
            $"تمت الموافقة على طلبك: بدأت مسار {track.Name}", $"Your request was approved: you now learn {track.Name}", cancellationToken);
        return true;
    }
}

public sealed class RejectTrackChangeHandler(
    ITrackChangeRequests requests, IUnitOfWork unitOfWork, NotificationService notifications, TimeProvider clock)
{
    public async Task<Result<bool>> HandleAsync(Guid requestId, DecideRequestBody body, CancellationToken cancellationToken)
    {
        var request = await requests.FindAsync(requestId, cancellationToken);
        if (request is null || !request.IsPending) return AdminRequestErrors.RequestNotFound;

        request.Reject(body.Reason, clock.GetUtcNow().UtcDateTime);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        await notifications.SendAsync(request.StudentId, NotificationType.TrackChangeRejected, "/learner/ai-curriculum", request.Reason,
            "لم تتم الموافقة على طلب تغيير المسار", "Your track change request was not approved", cancellationToken);
        return true;
    }
}
