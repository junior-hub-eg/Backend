using JuniorHub.Application.Abstractions;
using JuniorHub.Application.Admin;
using JuniorHub.Application.Common;
using JuniorHub.Application.Platform;
using JuniorHub.Domain.Enums;
using JuniorHub.Domain.Mentorship;

namespace JuniorHub.Application.Mentorship;

/// <summary>
/// Review notes of 25 Oct 2026: the mentor's profile shows their track; to teach another one they send a request and the
/// admin approves it. An approved track is added to the mentor (<see cref="MentorTrack"/>).
/// </summary>
public interface IMentorTrackRequestRepository
{
    /// <summary>The mentor's requests, newest first.</summary>
    Task<IReadOnlyList<MentorTrackRequestDto>> GetForMentorAsync(Guid mentorId, CancellationToken cancellationToken);
    /// <summary>Pending requests of every mentor, oldest first.</summary>
    Task<IReadOnlyList<AdminTrackRequestDto>> GetPendingAsync(CancellationToken cancellationToken);
    Task<MentorTrackRequest?> FindAsync(Guid id, CancellationToken cancellationToken);
    Task<bool> HasPendingAsync(Guid mentorId, Guid trackId, CancellationToken cancellationToken);
    Task<bool> TeachesAsync(Guid mentorId, Guid trackId, CancellationToken cancellationToken);
    Task<(Guid Id, string Code, string Name)?> FindTrackAsync(string code, CancellationToken cancellationToken);
    Task<string?> TrackNameAsync(Guid trackId, CancellationToken cancellationToken);
    void Add(object entity);
}

public sealed record MentorTrackRequestDto(Guid Id, string TrackCode, string TrackName, string? Note, RequestStatus Status, string? Reason, DateTime CreatedUtc, DateTime? DecidedUtc);

public sealed record AdminTrackRequestDto(
    Guid Id, AdminPersonDto Mentor, string CurrentTrackCode, string CurrentTrackName, string TrackCode, string TrackName, string? Note, DateTime CreatedUtc);

public sealed record SendTrackRequestBody(string? TrackCode, string? Note);

public static class TrackRequestErrors
{
    public static readonly Error ChooseTrack = new("TRACK_REQUIRED", "Choose the track you want to teach.", ErrorType.Validation);
    public static readonly Error AlreadyYourTrack = new("ALREADY_YOUR_TRACK", "You already teach this track.", ErrorType.Conflict);
    public static readonly Error AlreadyRequested = new("REQUEST_ALREADY_PENDING", "You already asked for this track. The admin will reply soon.", ErrorType.Conflict);
}

public sealed class GetMyTrackRequestsHandler(ICurrentMentor currentMentor, IMentorTrackRequestRepository requests)
{
    public async Task<Result<IReadOnlyList<MentorTrackRequestDto>>> HandleAsync(CancellationToken cancellationToken) =>
        (await requests.GetForMentorAsync(currentMentor.Id, cancellationToken)).ToList();
}

public sealed class SendTrackRequestHandler(
    ICurrentMentor currentMentor, IMentorTrackRequestRepository requests, IUnitOfWork unitOfWork, AdminNotifier admins, TimeProvider clock)
{
    public async Task<Result<MentorTrackRequestDto>> HandleAsync(SendTrackRequestBody body, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(body.TrackCode)) return TrackRequestErrors.ChooseTrack;
        if (body.Note is { Length: > 500 }) return new Error("NOTE_TOO_LONG", "Keep the note under 500 characters.", ErrorType.Validation);
        var track = await requests.FindTrackAsync(body.TrackCode.Trim().ToUpperInvariant(), cancellationToken);
        if (track is not { } t) return MentorshipErrors.TrackNotFound;
        if (await requests.TeachesAsync(currentMentor.Id, t.Id, cancellationToken)) return TrackRequestErrors.AlreadyYourTrack;
        if (await requests.HasPendingAsync(currentMentor.Id, t.Id, cancellationToken)) return TrackRequestErrors.AlreadyRequested;

        var request = new MentorTrackRequest(currentMentor.Id, t.Id, body.Note, clock.GetUtcNow().UtcDateTime);
        requests.Add(request);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        await admins.NotifyAsync(NotificationType.MentorTrackRequested, "/admin/approvals", t.Name,
            $"طلب مرشد إضافة مسار {t.Name}", $"A mentor asked to teach {t.Name}", cancellationToken);
        return new MentorTrackRequestDto(request.Id, t.Code, t.Name, request.Note, request.Status, null, request.CreatedUtc, null);
    }
}

public sealed class GetPendingTrackRequestsHandler(IMentorTrackRequestRepository requests)
{
    public async Task<Result<IReadOnlyList<AdminTrackRequestDto>>> HandleAsync(CancellationToken cancellationToken) =>
        (await requests.GetPendingAsync(cancellationToken)).ToList();
}

public sealed class DecideTrackRequestHandler(
    IMentorTrackRequestRepository requests, IUnitOfWork unitOfWork, NotificationService notifications, TimeProvider clock)
{
    public async Task<Result<bool>> HandleAsync(Guid requestId, bool approve, string? reason, CancellationToken cancellationToken)
    {
        var request = await requests.FindAsync(requestId, cancellationToken);
        if (request is null) return AdminRequestErrors.RequestNotFound;
        var now = clock.GetUtcNow().UtcDateTime;
        var trackName = await requests.TrackNameAsync(request.TrackId, cancellationToken) ?? "";

        if (approve)
        {
            request.Approve(now);
            if (!await requests.TeachesAsync(request.MentorId, request.TrackId, cancellationToken))
                requests.Add(new MentorTrack(request.MentorId, request.TrackId, now));
        }
        else
        {
            request.Reject(reason, now);
        }
        await unitOfWork.SaveChangesAsync(cancellationToken);

        await notifications.SendAsync(request.MentorId,
            approve ? NotificationType.MentorTrackApproved : NotificationType.MentorTrackRejected, "/mentor/profile", approve ? trackName : request.Reason,
            approve ? $"تمت الموافقة: أصبحت ترشد في مسار {trackName}" : $"لم تتم الموافقة على مسار {trackName}",
            approve ? $"Approved: you now mentor in {trackName}" : $"Your request to mentor in {trackName} was not approved", cancellationToken);
        return true;
    }
}
