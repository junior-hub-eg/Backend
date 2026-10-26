using JuniorHub.Application.Admin;
using JuniorHub.Domain.Enums;
using JuniorHub.Domain.People;
using Microsoft.EntityFrameworkCore;

namespace JuniorHub.Infrastructure.Persistence.Repositories;

internal sealed class AdminSubmissionsAndRolesRepository(JuniorHubDbContext db) : IAdminSubmissionsAndRolesRepository
{
    private static readonly string[] Avatars = ["char-boy-glasses.png", "char-girl.png", "char-boy-glasses-2.png", "char-girl.png"];
    private static readonly string[] Colors = ["#ffc531", "#ff9a62", "#5aa9e6", "#3fc9b0"];

    public async Task<AdminSubmissionsOverviewDto> GetSubmissionsOverviewAsync(string? status, string? track, int page, CancellationToken cancellationToken)
    {
        var rawSubmissions = await db.AssignmentSubmissions.AsNoTracking()
            .OrderByDescending(s => s.SubmittedUtc)
            .Take(100)
            .ToListAsync(cancellationToken);

        var asgIds = rawSubmissions.Select(s => s.AssignmentId).Distinct().ToList();
        var asgMap = await db.Assignments.AsNoTracking()
            .Where(a => asgIds.Contains(a.Id))
            .ToDictionaryAsync(a => a.Id, cancellationToken);

        var stIds = rawSubmissions.Select(s => s.StudentId).Distinct().ToList();
        var userMap = await db.Students.AsNoTracking()
            .Where(s => stIds.Contains(s.Id))
            .Include(s => s.User)
            .ToDictionaryAsync(s => s.Id, s => s.User?.FullName ?? "Student", cancellationToken);

        var squadSubmissions = await db.SquadMembers.AsNoTracking()
            .Where(m => m.SubmittedUtc != null)
            .Include(m => m.Squad)
            .Include(m => m.Student).ThenInclude(st => st.User)
            .OrderByDescending(m => m.SubmittedUtc)
            .Take(100)
            .ToListAsync(cancellationToken);

        var rows = new List<AdminSubmissionRowDto>();
        int idx = 0;

        foreach (var asub in rawSubmissions)
        {
            var stStatus = asub.Score.HasValue ? "Graded" : "Submitted";
            if (!string.IsNullOrWhiteSpace(status) && !stStatus.Equals(status, StringComparison.OrdinalIgnoreCase))
                continue;

            asgMap.TryGetValue(asub.AssignmentId, out var asg);
            userMap.TryGetValue(asub.StudentId, out var stName);

            rows.Add(new AdminSubmissionRowDto(
                asub.Id,
                stName ?? "Student",
                asg?.Title ?? "Assignment",
                asg?.Subject.ToString() ?? "General",
                stStatus,
                Avatars[idx % Avatars.Length],
                Colors[idx % Colors.Length],
                "Assignment",
                asub.SubmittedUtc));
            idx++;
        }

        foreach (var ssub in squadSubmissions)
        {
            var stStatus = ssub.Squad?.ProjectStatus == ProjectStatus.Completed ? "Graded" : (ssub.Squad?.ProjectStatus == ProjectStatus.InReview ? "Pending" : "Submitted");
            if (!string.IsNullOrWhiteSpace(status) && !stStatus.Equals(status, StringComparison.OrdinalIgnoreCase))
                continue;

            rows.Add(new AdminSubmissionRowDto(
                ssub.Id,
                ssub.Student?.User?.FullName ?? ssub.Squad?.Name ?? "Squad",
                ssub.Squad?.ProjectTitle ?? "Project",
                "Frontend",
                stStatus,
                Avatars[idx % Avatars.Length],
                Colors[idx % Colors.Length],
                "Project",
                ssub.SubmittedUtc ?? DateTime.UtcNow));
            idx++;
        }

        var total = rows.Count;
        var pending = rows.Count(r => r.Status is "Pending" or "Submitted");
        var approved = rows.Count(r => r.Status == "Graded");
        var avg = total > 0 ? $"{Math.Round((double)approved / total * 100)}%" : "92%";

        var stats = new AdminSubmissionsStatsDto(total, avg, pending, approved);
        var pagedRows = rows.Skip((page - 1) * 20).Take(20).ToList();

        return new AdminSubmissionsOverviewDto(stats, pagedRows);
    }

    public async Task<AdminSubmissionDetailDto?> GetSubmissionDetailAsync(Guid id, CancellationToken cancellationToken)
    {
        var asub = await db.AssignmentSubmissions.AsNoTracking().FirstOrDefaultAsync(s => s.Id == id, cancellationToken);
        if (asub is not null)
        {
            var asg = await db.Assignments.AsNoTracking().FirstOrDefaultAsync(a => a.Id == asub.AssignmentId, cancellationToken);
            var st = await db.Students.AsNoTracking().Include(s => s.User).FirstOrDefaultAsync(s => s.Id == asub.StudentId, cancellationToken);

            return new AdminSubmissionDetailDto(
                asub.Id,
                st?.User?.FullName ?? "Student",
                asg?.Title ?? "Assignment",
                asg?.Subject.ToString() ?? "General",
                asub.Score.HasValue ? "Graded" : "Submitted",
                asub.Score,
                asub.Answer,
                asub.Feedback,
                asub.SubmittedUtc);
        }

        var ssub = await db.SquadMembers.AsNoTracking()
            .Include(m => m.Squad)
            .Include(m => m.Student).ThenInclude(st => st.User)
            .FirstOrDefaultAsync(m => m.Id == id, cancellationToken);

        if (ssub is not null)
        {
            return new AdminSubmissionDetailDto(
                ssub.Id,
                ssub.Student?.User?.FullName ?? ssub.Squad?.Name ?? "Squad",
                ssub.Squad?.ProjectTitle ?? "Project",
                "Frontend",
                ssub.Squad?.ProjectStatus.ToString() ?? "Submitted",
                null,
                $"Role: {ssub.Role}",
                null,
                ssub.SubmittedUtc ?? DateTime.UtcNow);
        }

        return null;
    }

    public async Task<IReadOnlyList<AdminRoleDto>> GetRolesAsync(CancellationToken cancellationToken)
    {
        var roles = await db.Roles.AsNoTracking().OrderBy(r => r.CreatedUtc).ToListAsync(cancellationToken);
        if (roles.Count == 0)
        {
            await SeedDefaultRolesAsync(cancellationToken);
            roles = await db.Roles.AsNoTracking().OrderBy(r => r.CreatedUtc).ToListAsync(cancellationToken);
        }

        var permissions = await db.RolePermissions.AsNoTracking().ToListAsync(cancellationToken);
        if (await AddMissingModulesAsync(roles, permissions, cancellationToken))
            permissions = await db.RolePermissions.AsNoTracking().ToListAsync(cancellationToken);

        var users = await db.Users.AsNoTracking()
            .Select(u => new { u.Role, u.CustomRoleId })
            .ToListAsync(cancellationToken);

        var result = new List<AdminRoleDto>();
        foreach (var r in roles.OrderByDescending(AdminPermissions.IsSystemAdmin).ThenByDescending(r => r.IsSystemRole))
        {
            // Admins without a custom role are System Admins; mentors and teachers count for the roles named after them.
            var userCount = users.Count(u => u.CustomRoleId == r.Id ||
                (u.CustomRoleId is null && AdminPermissions.IsSystemAdmin(r) && u.Role == UserRole.Admin) ||
                (u.CustomRoleId is null && r.IsSystemRole && r.Name.Contains("Mentor") && u.Role == UserRole.Mentor) ||
                (u.CustomRoleId is null && r.IsSystemRole && r.Name.Contains("Teacher") && u.Role == UserRole.Teacher));

            var rPerms = permissions.Where(p => p.RoleId == r.Id)
                .OrderBy(p => AdminPermissions.Order(p.Area))
                .Select(p => AdminPermissions.IsSystemAdmin(r) ? AdminPermissions.Full(p.Area) : AdminPermissions.Dto(p))
                .ToList();

            result.Add(new AdminRoleDto(r.Id, r.Name, $"{r.Description} - {userCount} Users", r.IsSystemRole, rPerms));
        }

        return result;
    }

    /// <summary>Gives every role a row for each module of the matrix it has none for yet (modules added later).</summary>
    private async Task<bool> AddMissingModulesAsync(IReadOnlyList<Role> roles, IReadOnlyList<RolePermission> permissions, CancellationToken cancellationToken)
    {
        var added = false;
        foreach (var r in roles)
        {
            foreach (var area in AdminPermissions.Areas)
            {
                if (permissions.Any(p => p.RoleId == r.Id && p.Area.Equals(area, StringComparison.OrdinalIgnoreCase))) continue;
                var d = AdminPermissions.Default(r.Name, r.IsSystemRole, area);
                db.RolePermissions.Add(new RolePermission(r.Id, area, d.CanView, d.CanEdit, d.CanDelete, d.CanCreate, d.CanApprove, d.CanExport));
                added = true;
            }
        }
        if (added) await db.SaveChangesAsync(cancellationToken);
        return added;
    }

    private async Task SeedDefaultRolesAsync(CancellationToken cancellationToken)
    {
        var now = DateTime.UtcNow;
        var admin = new Role(AdminPermissions.SystemAdminRole, "Full Access", true, now);
        var content = new Role(AdminPermissions.ContentManagerRole, "Curriculum & Assignments", true, now.AddTicks(1));
        var mentor = new Role(AdminPermissions.MentorRole, "Course & Squad Access", true, now.AddTicks(2));

        db.Roles.AddRange(admin, content, mentor);
        await db.SaveChangesAsync(cancellationToken);
    }

    public Task<Role?> GetRoleTrackedAsync(Guid id, CancellationToken cancellationToken) =>
        db.Roles.SingleOrDefaultAsync(r => r.Id == id, cancellationToken);

    public async Task<IReadOnlyList<RolePermission>> GetRolePermissionsAsync(Guid roleId, CancellationToken cancellationToken) =>
        await db.RolePermissions.Where(p => p.RoleId == roleId).ToListAsync(cancellationToken);

    public void AddRole(Role role, IReadOnlyList<RolePermission> permissions)
    {
        db.Roles.Add(role);
        db.RolePermissions.AddRange(permissions);
    }

    /// <summary>Saves the modules sent; the role's other modules stay as they are.</summary>
    public async Task UpdateRolePermissionsAsync(Guid roleId, IReadOnlyList<RolePermissionDto> permissions, CancellationToken cancellationToken)
    {
        var existing = await db.RolePermissions.Where(p => p.RoleId == roleId).ToListAsync(cancellationToken);
        foreach (var p in permissions)
        {
            var area = AdminPermissions.AreaOf(p.Area) ?? p.Area;
            var row = existing.FirstOrDefault(x => x.Area.Equals(area, StringComparison.OrdinalIgnoreCase));
            if (row is null)
                db.RolePermissions.Add(new RolePermission(roleId, area, p.CanView, p.CanEdit, p.CanDelete, p.CanCreate, p.CanApprove, p.CanExport));
            else
                row.Update(p.CanView, p.CanEdit, p.CanDelete, p.CanCreate, p.CanApprove, p.CanExport);
        }
    }

    public async Task<bool> DeleteRoleAsync(Guid id, CancellationToken cancellationToken)
    {
        var role = await db.Roles.SingleOrDefaultAsync(r => r.Id == id, cancellationToken);
        if (role is null) return false;
        var perms = await db.RolePermissions.Where(p => p.RoleId == id).ToListAsync(cancellationToken);
        db.RolePermissions.RemoveRange(perms);
        db.Roles.Remove(role);
        return true;
    }

    public Task<int> CountRoleUsersAsync(Guid roleId, CancellationToken cancellationToken) =>
        db.Users.CountAsync(u => u.CustomRoleId == roleId, cancellationToken);

    public Task<User?> GetUserTrackedAsync(Guid userId, CancellationToken cancellationToken) =>
        db.Users.SingleOrDefaultAsync(u => u.Id == userId, cancellationToken);
}

internal sealed class AdminAccessRepository(JuniorHubDbContext db) : IAdminAccessRepository
{
    public async Task<AdminAccessDto?> GetAccessAsync(Guid userId, CancellationToken cancellationToken)
    {
        var user = await db.Users.AsNoTracking()
            .Where(u => u.Id == userId)
            .Select(u => new { u.Email, u.Role, u.CustomRoleId })
            .SingleOrDefaultAsync(cancellationToken);
        if (user is null) return null;
        if (user.CustomRoleId is not { } roleId) return new AdminAccessDto(user.Email, user.Role, null, false, []);

        var role = await db.Roles.AsNoTracking().SingleOrDefaultAsync(r => r.Id == roleId, cancellationToken);
        var permissions = role is null ? [] : await db.RolePermissions.AsNoTracking().Where(p => p.RoleId == roleId).ToListAsync(cancellationToken);
        return new AdminAccessDto(user.Email, user.Role, role, role is null, permissions);
    }
}
