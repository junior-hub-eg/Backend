using FluentValidation;
using JuniorHub.Application.Common;

namespace JuniorHub.Application.Platform;

/// <summary>System Settings (23 Oct 2026).</summary>
public sealed record PlatformSettingsDto(
    string PlatformName,
    string SupportEmail,
    string TimeZone,
    bool MaintenanceMode,
    bool AllowStudentRegistration,
    bool EmailNotifications,
    DateTime UpdatedUtc);

public sealed record UpdatePlatformSettingsRequest(
    string? PlatformName,
    string? SupportEmail,
    string? TimeZone,
    bool MaintenanceMode,
    bool AllowStudentRegistration,
    bool EmailNotifications);

/// <summary>What anyone may read without signing in: the name, the support email and whether the site is open.</summary>
public sealed record PlatformStatusDto(string PlatformName, string SupportEmail, bool MaintenanceMode, bool StudentRegistrationOpen);

/// <summary>The settings, read often (every request checks maintenance mode), so the store keeps them in memory briefly.</summary>
public interface IPlatformSettings
{
    Task<PlatformSettingsDto> GetAsync(CancellationToken cancellationToken);
    Task<PlatformSettingsDto> SaveAsync(UpdatePlatformSettingsRequest request, CancellationToken cancellationToken);
}

public static class PlatformErrors
{
    public static readonly Error Maintenance = new("MAINTENANCE",
        "Junior Hub is under maintenance. Please try again a little later.", ErrorType.Unavailable);

    public static readonly Error RegistrationClosed = new("REGISTRATION_CLOSED",
        "Student sign-up is closed for now. Please try again later.", ErrorType.Forbidden);
}

public sealed class GetPlatformSettingsHandler(IPlatformSettings settings)
{
    public async Task<Result<PlatformSettingsDto>> HandleAsync(CancellationToken cancellationToken) => await settings.GetAsync(cancellationToken);
}

public sealed class UpdatePlatformSettingsHandler(IValidator<UpdatePlatformSettingsRequest> validator, IPlatformSettings settings)
{
    public async Task<Result<PlatformSettingsDto>> HandleAsync(UpdatePlatformSettingsRequest request, CancellationToken cancellationToken)
    {
        if (await validator.ValidateToErrorAsync(request, cancellationToken) is { } invalid) return invalid;
        return await settings.SaveAsync(request, cancellationToken);
    }
}

public sealed class UpdatePlatformSettingsRequestValidator : AbstractValidator<UpdatePlatformSettingsRequest>
{
    public UpdatePlatformSettingsRequestValidator()
    {
        RuleFor(x => x.PlatformName).NotEmpty().WithMessage("Platform name is required.").MaximumLength(80).WithMessage("Platform name is too long.");
        RuleFor(x => x.SupportEmail).NotEmpty().WithMessage("Email is required.").MaximumLength(256)
            .EmailAddress().WithMessage("Enter a valid email address.");
        RuleFor(x => x.TimeZone).NotEmpty().WithMessage("Choose a time zone.").MaximumLength(60);
    }
}

public sealed class GetPlatformStatusHandler(IPlatformSettings settings)
{
    public async Task<Result<PlatformStatusDto>> HandleAsync(CancellationToken cancellationToken)
    {
        var s = await settings.GetAsync(cancellationToken);
        return new PlatformStatusDto(s.PlatformName, s.SupportEmail, s.MaintenanceMode, s.AllowStudentRegistration);
    }
}
