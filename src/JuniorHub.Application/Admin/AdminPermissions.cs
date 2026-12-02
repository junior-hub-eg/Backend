using JuniorHub.Application.Abstractions;
using JuniorHub.Application.Common;
using JuniorHub.Domain.Enums;
using JuniorHub.Domain.People;

namespace JuniorHub.Application.Admin;

// The Roles & Permissions matrix controls the admin pages (26 Oct 2026): every request to api/v1/admin belongs to a module
// of the admin sidebar and needs one action on it. The owner and admins without a custom role (System Admin) can do all.

public enum AdminAction
{
    View,
    Create,
    Edit,
    Delete,
    Approve,
    Export,
}

/// <param name="Area">The module's name, as the matrix stores it.</param>
/// <param name="Segments">The first path segments after api/v1/admin that belong to the module.</param>
public sealed record AdminModule(string Area, IReadOnlyList<string> Segments);

/// <summary>The modules of the admin sidebar, and which module and action a request to api/v1/admin needs.</summary>
public static class AdminPermissions
{
    public const string SystemAdminRole = "System Admin";
    /// <summary>A system role until 27 Oct 2026; now a custom role when admins still use it, otherwise removed.</summary>
    public const string ContentManagerRole = "Content Manager";
    public const string MentorRole = "Mentor / Instructor";

    /// <summary>In the order of the admin sidebar. The first four keep the names the matrix had before.</summary>
    public static readonly IReadOnlyList<AdminModule> Modules =
    [
        new("Dashboard", ["overview", "activity"]),
        new("Student Management", ["students"]),
        new("Squads", ["squads", "use-cases", "tasks", "sprints", "links", "leave-requests"]),
        new("Mentors", ["mentors", "sessions", "mentor-reports"]),
        new("Teachers", ["teachers"]),
        new("Tracks", ["tracks"]),
        new("Notifications", ["announcements", "chat"]),
        new("Roles & Permissions", ["roles", "users"]),
        new("Projects", ["submissions", "projects"]),
        new("Certificates", ["certificates"]),
        new("Analytics", ["reports"]),
        new("Pending Requests", ["approvals", "mentor-requests", "mentor-track-requests", "track-change-requests", "date-change-requests"]),
        new("User Profile", ["me"]),
        new("Rewards", ["rewards", "badges", "xp-rules"]),
        new("Security", ["security", "audit"]),
        new("System Settings", ["settings"]),
        new("Grammar Coach", ["grammar"]),
    ];

    public static IReadOnlyList<string> Areas { get; } = Modules.Select(m => m.Area).ToList();

    private static readonly Dictionary<string, string> AreaBySegment = Modules
        .SelectMany(m => m.Segments.Select(s => (s, m.Area)))
        .ToDictionary(x => x.s, x => x.Area, StringComparer.OrdinalIgnoreCase);

    private static readonly string[] ApproveVerbs = ["approve", "reject", "revoke", "accept", "decline"];

    /// <summary>Where the module comes in the sidebar; unknown modules last.</summary>
    public static int Order(string area)
    {
        for (var i = 0; i < Modules.Count; i++)
            if (Modules[i].Area.Equals(area, StringComparison.OrdinalIgnoreCase)) return i;
        return int.MaxValue;
    }

    /// <summary>The matching area name of the catalog, or null when there is none.</summary>
    public static string? AreaOf(string area) => AreaOf(area, RoleAudience.Admin);

    /// <summary>The matching module name of a dashboard's matrix, or null when there is none.</summary>
    public static string? AreaOf(string area, RoleAudience audience) =>
        DashboardPermissions.AreasOf(audience).FirstOrDefault(a => a.Equals(area.Trim(), StringComparison.OrdinalIgnoreCase));

    /// <summary>
    /// The module and action a request needs; Exempt when every admin may make it (their own permissions, and the Admins
    /// page, which only the owner can use); Area null when the path belongs to no module (only full admins may use it).
    /// </summary>
    public static (bool Exempt, string? Area, AdminAction Action) Resolve(string method, string path)
    {
        var segments = path.Split('/', StringSplitOptions.RemoveEmptyEntries).Skip(3).ToArray();
        if (segments.Length == 0) return (false, null, AdminAction.View);
        if (segments[0].Equals("admins", StringComparison.OrdinalIgnoreCase)) return (true, null, AdminAction.View);
        if (segments.Length == 2 && segments[0].Equals("me", StringComparison.OrdinalIgnoreCase)
            && segments[1].Equals("permissions", StringComparison.OrdinalIgnoreCase))
            return (true, null, AdminAction.View);

        return (false, AreaBySegment.GetValueOrDefault(segments[0]), ActionOf(method, segments));
    }

    /// <summary>
    /// The action of a request: GET = View (…/export = Export), POST = Create (approve/reject/revoke/accept/decline =
    /// Approve), PUT/PATCH = Edit, DELETE = Delete. Shared with the dashboard roles (<see cref="DashboardPermissions"/>).
    /// </summary>
    public static AdminAction ActionOf(string method, IReadOnlyList<string> segments)
    {
        var last = segments.LastOrDefault(s => !Guid.TryParse(s, out _)) ?? "";
        return method.ToUpperInvariant() switch
        {
            "GET" or "HEAD" => segments.Any(s => s.Equals("export", StringComparison.OrdinalIgnoreCase)) ? AdminAction.Export : AdminAction.View,
            "POST" when ApproveVerbs.Contains(last, StringComparer.OrdinalIgnoreCase) => AdminAction.Approve,
            "POST" when last.Equals("scan", StringComparison.OrdinalIgnoreCase) => AdminAction.View,
            "POST" when last.Equals("cancel", StringComparison.OrdinalIgnoreCase) => AdminAction.Edit,
            "POST" => AdminAction.Create,
            "PUT" or "PATCH" => AdminAction.Edit,
            "DELETE" => AdminAction.Delete,
            _ => AdminAction.View,
        };
    }

    public static bool Allows(RolePermission permission, AdminAction action) => action switch
    {
        AdminAction.View => permission.CanView,
        AdminAction.Create => permission.CanCreate,
        AdminAction.Edit => permission.CanEdit,
        AdminAction.Delete => permission.CanDelete,
        AdminAction.Approve => permission.CanApprove,
        AdminAction.Export => permission.CanExport,
        _ => false,
    };

    public static bool IsSystemAdmin(Role role) => role.IsSystemRole && role.Name == SystemAdminRole;

    public static RolePermissionDto Full(string area) => new(area, true, true, true, true, true, true);

    /// <summary>
    /// What a role gets on a module it has no row for yet (a new role, or a module added later). The dashboard roles (Mentor /
    /// Instructor, Teacher, Student) start with every right, so their users keep what they had until the admin turns it off.
    /// </summary>
    public static RolePermissionDto Default(string roleName, bool isSystemRole, string area)
    {
        if (isSystemRole && roleName == SystemAdminRole) return Full(area);
        if (DashboardPermissions.AudienceOf(roleName, isSystemRole) != RoleAudience.Admin) return Full(area);
        return new(area, true, false, false);
    }

    public static RolePermissionDto Dto(RolePermission p) =>
        new(p.Area, p.CanView, p.CanEdit, p.CanDelete, p.CanCreate, p.CanApprove, p.CanExport);
}

/// <summary>The signed-in admin's role and what it may do; FullAccess for the owner and the System Admin role.</summary>
public sealed record MyAdminPermissionsDto(bool FullAccess, string RoleName, IReadOnlyList<RolePermissionDto> Permissions);

/// <summary>An admin account's custom role (null = System Admin) and that role's rows.</summary>
public sealed record AdminAccessDto(string Email, UserRole Role, Role? CustomRole, bool HasMissingRole, IReadOnlyList<RolePermission> Permissions);

public interface IAdminAccessRepository
{
    Task<AdminAccessDto?> GetAccessAsync(Guid userId, CancellationToken cancellationToken);
}

/// <summary>Whether the signed-in admin may make a request to api/v1/admin.</summary>
public sealed class AdminAccessChecker(IAdminAccessRepository access, IAdminOwner owner)
{
    public async Task<bool> AllowsAsync(Guid userId, string method, string path, CancellationToken cancellationToken)
    {
        var (exempt, area, action) = AdminPermissions.Resolve(method, path);
        if (exempt) return true;

        var me = await access.GetAccessAsync(userId, cancellationToken);
        if (me is null || me.Role != UserRole.Admin) return false;
        if (FullAccess(me)) return true;
        if (area is null || me.HasMissingRole) return false;

        var row = me.Permissions.FirstOrDefault(p => p.Area.Equals(area, StringComparison.OrdinalIgnoreCase));
        return row is not null && AdminPermissions.Allows(row, action);
    }

    public bool FullAccess(AdminAccessDto me) =>
        owner.IsOwner(me.Email) || (!me.HasMissingRole && (me.CustomRole is null || AdminPermissions.IsSystemAdmin(me.CustomRole)));
}

public sealed class GetMyAdminPermissionsHandler(ICurrentAdmin current, IAdminAccessRepository access, AdminAccessChecker checker)
{
    public async Task<Result<MyAdminPermissionsDto>> HandleAsync(CancellationToken cancellationToken)
    {
        var me = await access.GetAccessAsync(current.Id, cancellationToken);
        if (me is null) return new Error("USER_NOT_FOUND", "User not found.", ErrorType.NotFound);

        if (checker.FullAccess(me))
            return new MyAdminPermissionsDto(true, AdminPermissions.SystemAdminRole, AdminPermissions.Areas.Select(AdminPermissions.Full).ToList());

        var rows = AdminPermissions.Areas.Select(area =>
        {
            var row = me.Permissions.FirstOrDefault(p => p.Area.Equals(area, StringComparison.OrdinalIgnoreCase));
            return row is null || me.HasMissingRole ? new RolePermissionDto(area, false, false, false) : AdminPermissions.Dto(row);
        }).ToList();
        return new MyAdminPermissionsDto(false, me.CustomRole?.Name ?? "", rows);
    }
}
