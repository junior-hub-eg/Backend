using FluentValidation;
using JuniorHub.Application.Abstractions;
using JuniorHub.Application.Common;
using JuniorHub.Domain.Tracks;

namespace JuniorHub.Application.Admin;

internal static class AdminTrackErrors
{
    public static readonly Error CodeTaken =
        new(
            "TRACK_CODE_TAKEN",
            "A track with this code already exists.",
            ErrorType.Conflict);

    public static readonly Error TrackInUse =
        new(
            "TRACK_IN_USE",
            "This track has students or related content and cannot be deleted.",
            ErrorType.Conflict);

    public static readonly Error TrackHasLessons =
        new(
            "TRACK_HAS_LESSONS",
            "HasLessons cannot be disabled while the track has lessons.",
            ErrorType.Conflict);
}

public sealed class CreateAdminTrackRequestValidator
    : AbstractValidator<CreateAdminTrackRequest>
{
    public CreateAdminTrackRequestValidator()
    {
        RuleFor(x => x.Code)
            .NotEmpty()
            .MaximumLength(20)
            .Matches("^[A-Za-z][A-Za-z0-9_]*$")
            .WithMessage(
                "Code must start with a letter and contain only letters, numbers or underscores.");

        RuleFor(x => x.Name)
            .NotEmpty()
            .MaximumLength(60);

        RuleFor(x => x.ShortDescription)
            .NotEmpty()
            .MaximumLength(200);

        RuleFor(x => x.DiscoveryProfile)
            .NotEmpty()
            .MaximumLength(2000);

        RuleFor(x => x.IconKey)
            .NotEmpty()
            .MaximumLength(40);

        RuleFor(x => x.SortOrder)
            .GreaterThanOrEqualTo(0);
    }
}

public sealed class UpdateAdminTrackRequestValidator
    : AbstractValidator<UpdateAdminTrackRequest>
{
    public UpdateAdminTrackRequestValidator()
    {
        RuleFor(x => x.Name)
            .NotEmpty()
            .MaximumLength(60);

        RuleFor(x => x.ShortDescription)
            .NotEmpty()
            .MaximumLength(200);

        RuleFor(x => x.DiscoveryProfile)
            .NotEmpty()
            .MaximumLength(2000);

        RuleFor(x => x.IconKey)
            .NotEmpty()
            .MaximumLength(40);

        RuleFor(x => x.SortOrder)
            .GreaterThanOrEqualTo(0);
    }
}

public sealed class CreateAdminTrackHandler(
    IValidator<CreateAdminTrackRequest> validator,
    IAdminRepository admin,
    IUnitOfWork unitOfWork)
{
    public async Task<Result<AdminTrackDto>> HandleAsync(
        CreateAdminTrackRequest request,
        CancellationToken cancellationToken)
    {
        if (await validator.ValidateToErrorAsync(
                request, cancellationToken) is { } invalid)
            return invalid;

        var code = request.Code!.Trim().ToUpperInvariant();

        if (await admin.FindTrackAsync(code, cancellationToken) is not null)
            return AdminTrackErrors.CodeTaken;

        var track = new Track
        {
            Id = Guid.NewGuid(),
            Code = code,
            Name = request.Name!.Trim(),
            ShortDescription = request.ShortDescription!.Trim(),
            DiscoveryProfile = request.DiscoveryProfile!.Trim(),
            IconKey = request.IconKey!.Trim(),
            SortOrder = request.SortOrder,
            HasLessons = request.HasLessons
        };

        admin.Add(track);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        var page = await admin.GetTracksAsync(cancellationToken);

        return page.Tracks.Single(t => t.Id == track.Id);
    }
}

public sealed class UpdateAdminTrackHandler(
    IValidator<UpdateAdminTrackRequest> validator,
    IAdminRepository admin,
    IUnitOfWork unitOfWork)
{
    public async Task<Result<AdminTrackDto>> HandleAsync(
        Guid trackId,
        UpdateAdminTrackRequest request,
        CancellationToken cancellationToken)
    {
        if (await validator.ValidateToErrorAsync(
                request, cancellationToken) is { } invalid)
            return invalid;

        var track = await admin.FindTrackByIdAsync(
            trackId, cancellationToken);

        if (track is null)
            return AdminErrors.TrackNotFound;

        if (!request.HasLessons &&
            await admin.TrackHasLessonsAsync(trackId, cancellationToken))
            return AdminTrackErrors.TrackHasLessons;

        track.Name = request.Name!.Trim();
        track.ShortDescription = request.ShortDescription!.Trim();
        track.DiscoveryProfile = request.DiscoveryProfile!.Trim();
        track.IconKey = request.IconKey!.Trim();
        track.SortOrder = request.SortOrder;
        track.HasLessons = request.HasLessons;

        await unitOfWork.SaveChangesAsync(cancellationToken);

        var page = await admin.GetTracksAsync(cancellationToken);

        return page.Tracks.Single(t => t.Id == track.Id);
    }
}

public sealed class DeleteAdminTrackHandler(
    IAdminRepository admin,
    IUnitOfWork unitOfWork)
{
    public async Task<Result<bool>> HandleAsync(
        Guid trackId,
        CancellationToken cancellationToken)
    {
        var track = await admin.FindTrackByIdAsync(
            trackId, cancellationToken);

        if (track is null)
            return AdminErrors.TrackNotFound;

        if (await admin.HasTrackReferencesAsync(
                trackId, cancellationToken))
            return AdminTrackErrors.TrackInUse;

        admin.Remove(track);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return true;
    }
}