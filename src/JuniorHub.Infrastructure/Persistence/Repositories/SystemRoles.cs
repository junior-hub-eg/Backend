using JuniorHub.Application.Admin;
using JuniorHub.Domain.People;
using Microsoft.EntityFrameworkCore;

namespace JuniorHub.Infrastructure.Persistence.Repositories;

/// <summary>
/// The system roles of the Roles &amp; Permissions matrix (27 Oct 2026): System Admin for the admin site, and one role per
/// dashboard (Mentor / Instructor, Teacher, Student) whose modules are that dashboard's pages. Content Manager is no longer a
/// system role: it stays as a custom role while admins use it, otherwise it is removed.
/// </summary>
internal static class SystemRoles
{
    private static readonly (string Name, string Description)[] Wanted =
    [
        (AdminPermissions.SystemAdminRole, "Full Access"),
        (AdminPermissions.MentorRole, "Mentor Dashboard"),
        (DashboardPermissions.TeacherRole, "Teacher Dashboard"),
        (DashboardPermissions.StudentRole, "Student Dashboard"),
    ];

    /// <summary>Adds the missing system roles, retires Content Manager, and gives each role exactly its dashboard's modules.</summary>
    public static async Task EnsureAsync(JuniorHubDbContext db, CancellationToken cancellationToken)
    {
        var roles = await db.Roles.OrderBy(r => r.CreatedUtc).ToListAsync(cancellationToken);
        var changed = false;
        var now = DateTime.UtcNow;

        foreach (var (name, description) in Wanted)
        {
            if (roles.Any(r => r.IsSystemRole && r.Name == name)) continue;
            var role = new Role(name, description, true, now.AddTicks(Array.FindIndex(Wanted, w => w.Name == name)));
            db.Roles.Add(role);
            roles.Add(role);
            changed = true;
        }

        if (roles.FirstOrDefault(r => r.IsSystemRole && r.Name == AdminPermissions.ContentManagerRole) is { } content)
        {
            if (await db.Users.AnyAsync(u => u.CustomRoleId == content.Id, cancellationToken))
                content.MakeCustom(); // its admins keep their access; a deleted role would make them System Admins
            else
            {
                db.RolePermissions.RemoveRange(await db.RolePermissions.Where(p => p.RoleId == content.Id).ToListAsync(cancellationToken));
                db.Roles.Remove(content);
                roles.Remove(content);
            }
            changed = true;
        }

        var permissions = await db.RolePermissions.ToListAsync(cancellationToken);
        foreach (var r in roles)
        {
            var areas = DashboardPermissions.AreasOf(DashboardPermissions.AudienceOf(r));
            var mine = permissions.Where(p => p.RoleId == r.Id).ToList();
            foreach (var stale in mine.Where(p => !areas.Contains(p.Area, StringComparer.OrdinalIgnoreCase)))
            {
                db.RolePermissions.Remove(stale);
                changed = true;
            }
            foreach (var area in areas.Where(a => !mine.Any(p => p.Area.Equals(a, StringComparison.OrdinalIgnoreCase))))
            {
                var d = AdminPermissions.Default(r.Name, r.IsSystemRole, area);
                db.RolePermissions.Add(new RolePermission(r.Id, area, d.CanView, d.CanEdit, d.CanDelete, d.CanCreate, d.CanApprove, d.CanExport));
                changed = true;
            }
        }

        if (!changed) return;
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            // Two requests fixed the roles at once; the other one won.
            db.ChangeTracker.Clear();
        }
    }
}

/// <summary>The dashboard roles' rows of the matrix, for <see cref="DashboardAccessChecker"/>.</summary>
internal sealed class DashboardRoleReader(JuniorHubDbContext db) : IDashboardRoleReader
{
    public async Task<IReadOnlyList<RolePermission>> GetPermissionsAsync(RoleAudience audience, CancellationToken cancellationToken)
    {
        var name = DashboardPermissions.RoleNameOf(audience);
        var role = await db.Roles.AsNoTracking().FirstOrDefaultAsync(r => r.IsSystemRole && r.Name == name, cancellationToken);
        if (role is null)
        {
            await SystemRoles.EnsureAsync(db, cancellationToken);
            role = await db.Roles.AsNoTracking().FirstOrDefaultAsync(r => r.IsSystemRole && r.Name == name, cancellationToken);
            if (role is null) return [];
        }
        return await db.RolePermissions.AsNoTracking().Where(p => p.RoleId == role.Id).ToListAsync(cancellationToken);
    }
}
