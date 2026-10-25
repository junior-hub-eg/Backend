using FluentValidation;
using JuniorHub.Application.Abstractions;
using JuniorHub.Application.Common;
using JuniorHub.Domain.Enums;
using JuniorHub.Domain.Platform;

namespace JuniorHub.Application.Platform;

/// <summary>Announcements from the admin (review notes of 25 Oct 2026).</summary>
public interface IAnnouncementRepository
{
    /// <summary>Every announcement, pinned first, newest first (the admin's list).</summary>
    Task<IReadOnlyList<AnnouncementDto>> GetAllAsync(CancellationToken cancellationToken);
    /// <summary>The ones this person sees now, pinned first, newest first.</summary>
    Task<IReadOnlyList<AnnouncementDto>> GetForAsync(AnnouncementAudience audience, Guid userId, DateTime nowUtc, CancellationToken cancellationToken);
    Task<AnnouncementDto?> GetAsync(Guid id, CancellationToken cancellationToken);
    Task<Announcement?> FindAsync(Guid id, CancellationToken cancellationToken);
    Task<Guid?> FindTrackIdAsync(string code, CancellationToken cancellationToken);
    void Add(Announcement announcement);
    void Remove(Announcement announcement);
}

/// <param name="TrackCode">The track the students must learn to see it; null for all.</param>
/// <param name="PublishAtUtc">Scheduled: shown from this time on; null when it was shown right away.</param>
/// <param name="Reach">How many accounts it is meant for now (admin list only; 0 elsewhere).</param>
public sealed record AnnouncementDto(
    Guid Id, string Title, string Body, AnnouncementAudience Audience, string? TrackCode, string? TrackName, bool IsPinned,
    DateTime? ExpiresUtc, DateTime CreatedUtc, DateTime UpdatedUtc, bool IsDraft = false, DateTime? PublishAtUtc = null, int Reach = 0);

/// <param name="IsDraft">True saves it without publishing.</param>
/// <param name="PublishAtUtc">A future time schedules it; null or a past time publishes it now.</param>
public sealed record AnnouncementRequest(
    string? Title, string? Body, AnnouncementAudience? Audience, string? TrackCode, bool? IsPinned, DateTime? ExpiresUtc,
    bool? IsDraft = null, DateTime? PublishAtUtc = null);

public static class AnnouncementErrors
{
    public static readonly Error NotFound = new("ANNOUNCEMENT_NOT_FOUND", "We could not find this announcement.", ErrorType.NotFound);
    public static readonly Error TrackNotFound = new("TRACK_NOT_FOUND", "We could not find this track.", ErrorType.NotFound);
}

public sealed class AnnouncementRequestValidator : AbstractValidator<AnnouncementRequest>
{
    public AnnouncementRequestValidator()
    {
        RuleFor(x => x.Title).Must(v => !string.IsNullOrWhiteSpace(v) && v.Trim().Length <= 150).WithMessage("Write a title of up to 150 characters.");
        RuleFor(x => x.Body).Must(v => !string.IsNullOrWhiteSpace(v) && v.Trim().Length <= 4000).WithMessage("Write the announcement, up to 4000 characters.");
        RuleFor(x => x.Audience).NotNull().WithMessage("Choose who sees it.");
        RuleFor(x => x).Must(x => x.ExpiresUtc is null || x.PublishAtUtc is null || x.ExpiresUtc > x.PublishAtUtc)
            .WithName("ExpiresUtc").WithMessage("It must expire after it is published.");
        RuleFor(x => x.TrackCode).Null().When(x => x.Audience is not AnnouncementAudience.Students)
            .WithMessage("Only an announcement for students can be for one track.");
    }
}

public sealed class GetAnnouncementsForAdminHandler(IAnnouncementRepository announcements)
{
    public async Task<Result<IReadOnlyList<AnnouncementDto>>> HandleAsync(CancellationToken cancellationToken) =>
        (await announcements.GetAllAsync(cancellationToken)).ToList();
}

/// <summary>The announcements for the signed-in person's role.</summary>
public sealed class GetMyAnnouncementsHandler(IAnnouncementRepository announcements, TimeProvider clock)
{
    public async Task<Result<IReadOnlyList<AnnouncementDto>>> HandleAsync(Guid userId, UserRole role, CancellationToken cancellationToken)
    {
        var audience = role switch
        {
            UserRole.Mentor => AnnouncementAudience.Mentors,
            UserRole.Teacher => AnnouncementAudience.Teachers,
            UserRole.Admin => AnnouncementAudience.Everyone, // the admin sees them all on the admin page
            _ => AnnouncementAudience.Students,
        };
        return (await announcements.GetForAsync(audience, userId, clock.GetUtcNow().UtcDateTime, cancellationToken)).ToList();
    }
}

public sealed class SaveAnnouncementHandler(
    IValidator<AnnouncementRequest> validator, IAnnouncementRepository announcements, ICurrentAdmin admin, IUnitOfWork unitOfWork, TimeProvider clock)
{
    /// <param name="id">Null adds a new announcement.</param>
    public async Task<Result<AnnouncementDto>> HandleAsync(Guid? id, AnnouncementRequest request, CancellationToken cancellationToken)
    {
        if (await validator.ValidateToErrorAsync(request, cancellationToken) is { } invalid) return invalid;
        Guid? trackId = null;
        if (!string.IsNullOrWhiteSpace(request.TrackCode))
        {
            trackId = await announcements.FindTrackIdAsync(request.TrackCode.Trim().ToUpperInvariant(), cancellationToken);
            if (trackId is null) return AnnouncementErrors.TrackNotFound;
        }

        var now = clock.GetUtcNow().UtcDateTime;
        Announcement? announcement;
        if (id is { } existing)
        {
            announcement = await announcements.FindAsync(existing, cancellationToken);
            if (announcement is null) return AnnouncementErrors.NotFound;
            announcement.Title = request.Title!.Trim();
            announcement.Body = request.Body!.Trim();
        }
        else
        {
            announcement = new Announcement { Title = request.Title!.Trim(), Body = request.Body!.Trim(), CreatedById = admin.Id, CreatedUtc = now };
            announcements.Add(announcement);
        }
        announcement.Audience = request.Audience!.Value;
        announcement.TrackId = trackId;
        announcement.IsPinned = request.IsPinned ?? false;
        announcement.ExpiresUtc = request.ExpiresUtc?.ToUniversalTime();
        announcement.IsDraft = request.IsDraft ?? false;
        var publishAt = request.PublishAtUtc?.ToUniversalTime();
        announcement.PublishAtUtc = publishAt > now ? publishAt : null;
        announcement.UpdatedUtc = now;
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return (await announcements.GetAsync(announcement.Id, cancellationToken))!;
    }
}

public sealed class DeleteAnnouncementHandler(IAnnouncementRepository announcements, IUnitOfWork unitOfWork)
{
    public async Task<Result<bool>> HandleAsync(Guid id, CancellationToken cancellationToken)
    {
        var announcement = await announcements.FindAsync(id, cancellationToken);
        if (announcement is null) return AnnouncementErrors.NotFound;
        announcements.Remove(announcement);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return true;
    }
}
