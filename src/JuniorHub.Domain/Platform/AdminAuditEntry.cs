using JuniorHub.Domain.Common;
using JuniorHub.Domain.Enums;

namespace JuniorHub.Domain.Platform;

/// <summary>
/// One change made on the admin pages (security and audit log, 26 Oct 2026): every request that is not a read to
/// api/v1/admin, and the admin sign-in. Written by the Api for successful and failed requests.
/// </summary>
public sealed class AdminAuditEntry : Entity
{
    /// <summary>The signed-in user; null for a sign-in attempt that failed.</summary>
    public Guid? ActorId { get; set; }
    public string ActorName { get; set; } = "";
    public string? ActorRole { get; set; }

    /// <summary>Method and path, for example "POST /api/v1/admin/squads".</summary>
    public string Action { get; set; } = "";

    /// <summary>The admin page the action belongs to: Students, Squads, Mentors, Tracks, Roles, Settings…</summary>
    public string Module { get; set; } = "";
    public string Summary { get; set; } = "";
    public Guid? TargetId { get; set; }
    public int StatusCode { get; set; }
    public string? Ip { get; set; }
    public string? UserAgent { get; set; }
    public AuditSeverity Severity { get; set; }
    public DateTime CreatedUtc { get; set; }
}
