using JuniorHub.Domain.Common;

namespace JuniorHub.Domain.Platform;

/// <summary>
/// The admin's System Settings (23 Oct 2026). One row. Maintenance mode closes the site for everyone but the admin, closing
/// registration stops student sign-up, and turning off notifications stops the admin's notification emails.
/// </summary>
public sealed class PlatformSettings : Entity
{
    /// <summary>The id of the single row.</summary>
    public static readonly Guid SingletonId = new("5e771a65-0000-4000-8000-000000000001");

    public required string PlatformName { get; set; }
    public required string SupportEmail { get; set; }

    /// <summary>For example "(UTC+02:00) Cairo".</summary>
    public required string TimeZone { get; set; }
    public bool MaintenanceMode { get; set; }
    public bool AllowStudentRegistration { get; set; } = true;
    public bool EmailNotifications { get; set; } = true;
    public DateTime UpdatedUtc { get; set; }

    public static PlatformSettings Defaults(DateTime nowUtc) => new()
    {
        Id = SingletonId,
        PlatformName = "Junior Hub",
        SupportEmail = "support@junior-hub.com",
        TimeZone = "(UTC+02:00) Cairo",
        AllowStudentRegistration = true,
        EmailNotifications = true,
        UpdatedUtc = nowUtc,
    };
}
