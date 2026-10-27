using JuniorHub.Domain.Enums;
using JuniorHub.Domain.People;
using JuniorHub.Domain.Platform;

namespace JuniorHub.Application.Admin.Security;

// Security and audit log of the admin pages (26 Oct 2026).

/// <param name="ActiveSessions">Admin sessions that stay signed in ("Remember me") and are not revoked or expired.</param>
/// <param name="LockoutMaxAttempts">Hardening: failed sign-ins that lock an account.</param>
public sealed record AdminSecurityOverviewDto(
    int ActiveSessions,
    int FailedLogins24h,
    int CriticalEvents7d,
    int Admins,
    int AdminsSignedInThisWeek,
    int LockoutMaxAttempts,
    int LockoutMinutes,
    int PasswordMinLength,
    int SessionDays,
    DateTime? PasswordChangedUtc);

public sealed record AuditEntryDto(
    Guid Id, Guid? ActorId, string ActorName, string? ActorRole, string Action, string Module, string Summary, Guid? TargetId,
    int StatusCode, string? Ip, string? UserAgent, AuditSeverity Severity, DateTime CreatedUtc);

public sealed record LoginAttemptDto(
    Guid Id, string Email, Guid? UserId, string? Role, bool Succeeded, string? FailureReason, bool AdminLogin, string? Ip,
    string? UserAgent, DateTime CreatedUtc);

/// <param name="IsCurrent">The session of this browser (its refresh cookie).</param>
public sealed record AdminSignInSessionDto(
    Guid Id, Guid UserId, string FullName, string Email, string? Ip, string? UserAgent, DateTime CreatedUtc, DateTime ExpiresUtc, bool IsCurrent);

public sealed record PagedDto<T>(IReadOnlyList<T> Items, int Total, int Page, int PageSize);

public sealed record AuditQuery(
    string? Module = null, AuditSeverity? Severity = null, string? Actor = null, DateTime? FromUtc = null, DateTime? ToUtc = null,
    int Page = 1, int PageSize = 20)
{
    public const int MaxPageSize = 100;

    public AuditQuery Normalized() => this with
    {
        Page = Math.Max(1, Page),
        PageSize = Math.Clamp(PageSize, 1, MaxPageSize),
        Module = string.IsNullOrWhiteSpace(Module) ? null : Module.Trim(),
        Actor = string.IsNullOrWhiteSpace(Actor) ? null : Actor.Trim(),
    };
}

public interface IAdminSecurityRepository
{
    /// <param name="adminId">The signed-in admin, for when their password was last changed.</param>
    Task<AdminSecurityOverviewDto> GetOverviewAsync(Guid adminId, DateTime nowUtc, CancellationToken cancellationToken);

    Task<PagedDto<AuditEntryDto>> GetAuditAsync(AuditQuery query, CancellationToken cancellationToken);

    /// <summary>Newest first, at most <paramref name="limit"/> rows.</summary>
    Task<IReadOnlyList<AuditEntryDto>> ExportAuditAsync(AuditQuery query, int limit, CancellationToken cancellationToken);

    Task<PagedDto<LoginAttemptDto>> GetLoginsAsync(bool? succeeded, int page, int pageSize, CancellationToken cancellationToken);

    /// <param name="currentRefreshToken">The refresh cookie of this browser, to mark its session.</param>
    Task<IReadOnlyList<AdminSignInSessionDto>> GetSessionsAsync(DateTime nowUtc, string? currentRefreshToken, CancellationToken cancellationToken);

    /// <summary>Revokes an active admin session; false when there is no such session.</summary>
    Task<bool> RevokeSessionAsync(Guid id, DateTime nowUtc, CancellationToken cancellationToken);
}

/// <summary>Records sign-in attempts. Never throws: a failure to record must not stop the sign-in.</summary>
public interface ILoginAttemptLog
{
    Task RecordAsync(string email, User? user, bool succeeded, string? failureReason, bool adminLogin, CancellationToken cancellationToken);
}

/// <summary>How the audit log names and grades an admin request.</summary>
public static class AdminAudit
{
    private static readonly Dictionary<string, string> Modules = new(StringComparer.OrdinalIgnoreCase)
    {
        ["students"] = "Students",
        ["squads"] = "Squads",
        ["use-cases"] = "Squads",
        ["tasks"] = "Squads",
        ["mentors"] = "Mentors",
        ["mentor-requests"] = "Mentors",
        ["mentor-track-requests"] = "Mentors",
        ["sprint-changes"] = "Mentors",
        ["teachers"] = "Teachers",
        ["tracks"] = "Tracks",
        ["topics"] = "Tracks",
        ["grammar"] = "Tracks",
        ["roles"] = "Roles",
        ["users"] = "Roles",
        ["admins"] = "Admins",
        ["announcements"] = "Announcements",
        ["settings"] = "Settings",
        ["approvals"] = "Approvals",
        ["certificates"] = "Certificates",
        ["rewards"] = "Rewards",
        ["security"] = "Security",
        ["me"] = "Security",
    };

    /// <summary>Module of a path under api/v1/admin, or "Auth" for the admin sign-in.</summary>
    public static string ModuleOf(string path)
    {
        var segments = path.Split('/', StringSplitOptions.RemoveEmptyEntries);
        if (segments.Length >= 3 && segments[2].Equals("auth", StringComparison.OrdinalIgnoreCase)) return "Auth";
        var segment = segments.Length > 3 ? segments[3] : "";
        if (Modules.TryGetValue(segment, out var module)) return module;
        return segment.Length == 0 ? "Admin" : string.Concat(char.ToUpperInvariant(segment[0]), segment[1..].Replace('-', ' '));
    }

    /// <summary>
    /// Deletes and changes to roles, permissions, admins or the admin's own password and sessions are Critical; settings,
    /// failed requests and failed sign-ins are Warning; the rest is Info.
    /// </summary>
    public static AuditSeverity SeverityOf(string method, string module, int statusCode)
    {
        if (module == "Auth") return statusCode < 400 ? AuditSeverity.Info : AuditSeverity.Warning;
        if (statusCode < 400 && (method.Equals("DELETE", StringComparison.OrdinalIgnoreCase) || module is "Roles" or "Admins" or "Security"))
            return AuditSeverity.Critical;
        if (statusCode >= 400 || module == "Settings") return AuditSeverity.Warning;
        return AuditSeverity.Info;
    }

    /// <summary>A short sentence, for example "Deleted in Squads (use-cases)" or "Failed: updated in Roles (403)".</summary>
    public static string SummaryOf(string method, string path, string module, int statusCode)
    {
        if (module == "Auth") return statusCode < 400 ? "Admin signed in" : $"Admin sign-in failed ({statusCode})";
        var verb = method.ToUpperInvariant() switch
        {
            "POST" => "Created",
            "PUT" or "PATCH" => "Updated",
            "DELETE" => "Deleted",
            _ => method.ToUpperInvariant(),
        };
        var segments = path.Split('/', StringSplitOptions.RemoveEmptyEntries).Skip(3)
            .Where(s => !Guid.TryParse(s, out _)).ToArray();
        var what = segments.Length == 0 ? "" : $" ({string.Join(" / ", segments)})";
        var text = $"{verb} in {module}{what}";
        return statusCode < 400 ? text : $"Failed: {text} ({statusCode})";
    }

    /// <summary>The first id in the path, for example the squad of squads/{id}/tasks.</summary>
    public static Guid? TargetOf(string path) =>
        path.Split('/', StringSplitOptions.RemoveEmptyEntries).Select(s => Guid.TryParse(s, out var id) ? id : (Guid?)null)
            .FirstOrDefault(id => id is not null);

    public static string Truncate(string? value, int max) =>
        value is null ? "" : value.Length <= max ? value : value[..max];
}
