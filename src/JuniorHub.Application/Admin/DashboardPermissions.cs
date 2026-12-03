using JuniorHub.Application.Common;
using JuniorHub.Domain.Enums;
using JuniorHub.Domain.People;

namespace JuniorHub.Application.Admin;

// The Roles & Permissions matrix controls the other dashboards too (27 Oct 2026): the Mentor / Instructor, Teacher and
// Student system roles list the pages of their dashboard as modules, and a request of a mentor, teacher or student to the
// API of a page their role may not use answers 403 PERMISSION_DENIED. Pages that are not in the matrix (their own profile,
// settings and notifications) stay open, so nobody is locked out of their account.

/// <summary>Whose pages a role's matrix lists: the admin site, or the mentor, teacher or student dashboard.</summary>
public enum RoleAudience
{
    Admin,
    Mentor,
    Teacher,
    Student,
}

/// <param name="Paths">
/// Path prefixes after api/v1 that belong to the module, segment by segment; "*" matches one segment (an id). The modules
/// are checked in order and the first matching path wins, so the more specific paths come first.
/// </param>
public sealed record DashboardModule(string Area, IReadOnlyList<string> Paths);

public static class DashboardPermissions
{
    public const string TeacherRole = "Teacher";
    public const string StudentRole = "Student";

    /// <summary>The Mentor dashboard's sidebar, in its order.</summary>
    public static readonly IReadOnlyList<DashboardModule> Mentor =
    [
        new("Overview", ["monitor/overview", "monitor/home", "monitor/badges", "monitor/search"]),
        new("Reviews", ["monitor/reviews", "monitor/squads/*/review-sheet", "monitor/squads/*/review", "monitor/submissions"]),
        new("Messages", ["monitor/conversations", "monitor/squads/*/chat", "chat"]),
        new("My Squads", ["monitor/squad-list", "monitor/squads", "monitor/tasks", "monitor/use-cases", "monitor/sprints", "monitor/links", "monitor/track-requests", "monitor/leave-requests"]),
        new("My Students", ["monitor/my-students", "monitor/students", "monitor/unassigned-students"]),
        new("Calendar", ["monitor/calendar", "monitor/sessions", "monitor/time-off", "monitor/availability", "monitor/feedback"]),
        new("Announcements", ["monitor/announcements"]),
        new("Reports", ["monitor/reports", "me/report-schedule"]),
    ];

    /// <summary>The Teacher dashboard's sidebar, in its order.</summary>
    public static readonly IReadOnlyList<DashboardModule> Teacher =
    [
        new("Dashboard", ["teacher/dashboard"]),
        new("AI Integration", ["teacher/concept-videos", "teacher/concept-lessons"]),
        new("Progress", ["teacher/classes/*/gradebook", "teacher/progress", "me/report-schedule"]),
        new("My Classes", ["teacher/classes", "teacher/plan"]),
        new("Students", ["teacher/students"]),
        new("Curriculum", ["teacher/curriculum", "teacher/track-videos", "teacher/video-links", "teacher/grammar"]),
        new("Assignments", ["teacher/assignments", "teacher/questions"]),
        new("Messages", ["teacher/messages", "teacher/broadcast", "chat"]),
        new("Calendar", ["teacher/calendar", "teacher/calendar.ics"]),
    ];

    /// <summary>The Student dashboard: the sidebar and the pages that open from the scene (courses, mentorship, internship).</summary>
    public static readonly IReadOnlyList<DashboardModule> Student =
    [
        new("Courses", ["tracks", "lessons", "student/track"]),
        new("AI Curriculum", [
            "learner/ai-curriculum", "curriculum", "student/curriculum", "student/my-class-curriculum", "student/problems",
            "student/grammar", "student/video-links", "student/concept-lessons",
        ]),
        new("Classes & Assignments", ["student/classes", "student/assignments", "student/questions", "student/calendar"]),
        new("AI Interview", ["discovery"]),
        new("Recruitment Practice", ["recruitment"]),
        new("Mentorship", ["student/mentor", "student/sessions", "student/conversations", "mentors"]),
        new("Internship", ["interns"]),
        new("My Projects", ["student/projects"]),
        new("Certification", ["student/certificates", "student/achievements"]),
        new("Messages", ["chat"]),
        new("AI Assistant", ["assistant"]),
    ];

    public static IReadOnlyList<DashboardModule> ModulesOf(RoleAudience audience) => audience switch
    {
        RoleAudience.Mentor => Mentor,
        RoleAudience.Teacher => Teacher,
        RoleAudience.Student => Student,
        _ => AdminPermissions.Modules.Select(m => new DashboardModule(m.Area, m.Segments)).ToList(),
    };

    public static IReadOnlyList<string> AreasOf(RoleAudience audience) => ModulesOf(audience).Select(m => m.Area).ToList();

    /// <summary>The system role that holds the matrix of a dashboard.</summary>
    public static string RoleNameOf(RoleAudience audience) => audience switch
    {
        RoleAudience.Mentor => AdminPermissions.MentorRole,
        RoleAudience.Teacher => TeacherRole,
        RoleAudience.Student => StudentRole,
        _ => AdminPermissions.SystemAdminRole,
    };

    /// <summary>The dashboard a role's matrix is for; custom roles are for admin accounts.</summary>
    public static RoleAudience AudienceOf(Role role) => AudienceOf(role.Name, role.IsSystemRole);

    public static RoleAudience AudienceOf(string roleName, bool isSystemRole) => !isSystemRole
        ? RoleAudience.Admin
        : roleName switch
        {
            AdminPermissions.MentorRole => RoleAudience.Mentor,
            TeacherRole => RoleAudience.Teacher,
            StudentRole => RoleAudience.Student,
            _ => RoleAudience.Admin,
        };

    /// <summary>The dashboard of a signed-in account, or null for admins (their matrix is checked by <see cref="AdminAccessChecker"/>).</summary>
    public static RoleAudience? AudienceOf(UserRole role) => role switch
    {
        UserRole.Mentor => RoleAudience.Mentor,
        UserRole.Teacher => RoleAudience.Teacher,
        UserRole.Student => RoleAudience.Student,
        _ => null,
    };

    /// <summary>The module of the dashboard a request to <paramref name="path"/> (/api/v1/...) belongs to, or null when none does.</summary>
    public static (string? Area, AdminAction Action) Resolve(RoleAudience audience, string method, string path)
    {
        var segments = path.Split('/', StringSplitOptions.RemoveEmptyEntries).Skip(2).ToArray();
        var area = ModulesOf(audience).FirstOrDefault(m => m.Paths.Any(p => Matches(p, segments)))?.Area;
        return (area, AdminPermissions.ActionOf(method, segments));
    }

    private static bool Matches(string pattern, string[] segments)
    {
        var parts = pattern.Split('/');
        if (parts.Length > segments.Length) return false;
        for (var i = 0; i < parts.Length; i++)
            if (parts[i] != "*" && !parts[i].Equals(segments[i], StringComparison.OrdinalIgnoreCase)) return false;
        return true;
    }
}

/// <summary>A dashboard role's rows of the matrix, read for every request of its users (cached by <see cref="DashboardAccessChecker"/>).</summary>
public interface IDashboardRoleReader
{
    Task<IReadOnlyList<RolePermission>> GetPermissionsAsync(RoleAudience audience, CancellationToken cancellationToken);
}

/// <summary>
/// Whether a mentor, teacher or student may make a request. The matrix is kept for a short while so a page does not read it
/// on every call; saving a role clears it at once.
/// </summary>
public sealed class DashboardAccessChecker(IDashboardRoleReader reader, DashboardPermissionCache cache)
{
    public async Task<bool> AllowsAsync(RoleAudience audience, string method, string path, CancellationToken cancellationToken)
    {
        var (area, action) = DashboardPermissions.Resolve(audience, method, path);
        if (area is null) return true;
        var row = (await PermissionsAsync(audience, cancellationToken)).FirstOrDefault(p => p.Area.Equals(area, StringComparison.OrdinalIgnoreCase));
        // A module without a row yet is open: the defaults of the dashboard roles give every right.
        return row is null || AdminPermissions.Allows(row, action);
    }

    public async Task<IReadOnlyList<RolePermission>> PermissionsAsync(RoleAudience audience, CancellationToken cancellationToken) =>
        cache.Get(audience) ?? cache.Set(audience, await reader.GetPermissionsAsync(audience, cancellationToken));
}

/// <summary>The dashboard roles' matrices for 30 seconds (one server); <see cref="Clear"/> after a role is saved.</summary>
public sealed class DashboardPermissionCache(TimeProvider clock)
{
    private static readonly TimeSpan Lifetime = TimeSpan.FromSeconds(30);
    private readonly Dictionary<RoleAudience, (DateTime Until, IReadOnlyList<RolePermission> Rows)> entries = [];
    private readonly Lock gate = new();

    public IReadOnlyList<RolePermission>? Get(RoleAudience audience)
    {
        lock (gate)
            return entries.TryGetValue(audience, out var e) && e.Until > clock.GetUtcNow().UtcDateTime ? e.Rows : null;
    }

    public IReadOnlyList<RolePermission> Set(RoleAudience audience, IReadOnlyList<RolePermission> rows)
    {
        lock (gate) entries[audience] = (clock.GetUtcNow().UtcDateTime + Lifetime, rows);
        return rows;
    }

    public void Clear()
    {
        lock (gate) entries.Clear();
    }
}

/// <param name="Role">The role whose matrix applies: Mentor / Instructor, Teacher or Student.</param>
public sealed record MyDashboardPermissionsDto(string Role, IReadOnlyList<RolePermissionDto> Permissions);

/// <summary>GET me/permissions: what the signed-in mentor, teacher or student may use, so the dashboard hides the rest.</summary>
public sealed class GetMyDashboardPermissionsHandler(DashboardAccessChecker checker)
{
    public async Task<Result<MyDashboardPermissionsDto>> HandleAsync(UserRole role, CancellationToken cancellationToken)
    {
        if (DashboardPermissions.AudienceOf(role) is not { } audience)
            return new Error("NOT_A_DASHBOARD_ROLE", "Admins read their permissions from admin/me/permissions.", ErrorType.Validation);
        var rows = await checker.PermissionsAsync(audience, cancellationToken);
        return new MyDashboardPermissionsDto(DashboardPermissions.RoleNameOf(audience), DashboardPermissions.AreasOf(audience).Select(area =>
            rows.FirstOrDefault(p => p.Area.Equals(area, StringComparison.OrdinalIgnoreCase)) is { } row
                ? AdminPermissions.Dto(row)
                : AdminPermissions.Full(area)).ToList());
    }
}
