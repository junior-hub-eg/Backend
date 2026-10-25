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
        var roles = await db.Roles.AsNoTracking().ToListAsync(cancellationToken);
        if (roles.Count == 0)
        {
            await SeedDefaultRolesAsync(cancellationToken);
            roles = await db.Roles.AsNoTracking().ToListAsync(cancellationToken);
        }

        var permissions = await db.RolePermissions.AsNoTracking().ToListAsync(cancellationToken);
        var users = await db.Users.AsNoTracking().ToListAsync(cancellationToken);

        var result = new List<AdminRoleDto>();
        foreach (var r in roles)
        {
            var userCount = users.Count(u => u.CustomRoleId == r.Id ||
                (r.Name == "System Admin" && u.Role == UserRole.Admin) ||
                (r.Name.Contains("Mentor") && u.Role == UserRole.Mentor) ||
                (r.Name.Contains("Teacher") && u.Role == UserRole.Teacher));

            var rPerms = permissions.Where(p => p.RoleId == r.Id)
                .Select(p => new RolePermissionDto(p.Area, p.CanView, p.CanEdit, p.CanDelete))
                .ToList();

            result.Add(new AdminRoleDto(r.Id, r.Name, $"{r.Description} - {userCount} Users", r.IsSystemRole, rPerms));
        }

        return result;
    }

    private async Task SeedDefaultRolesAsync(CancellationToken cancellationToken)
    {
        var now = DateTime.UtcNow;
        var admin = new Role("System Admin", "Full Access", true, now);
        var mentor = new Role("Mentor / Instructor", "Course & Squad Access", true, now);
        var content = new Role("Content Manager", "Curriculum & Assignments", true, now);

        db.Roles.AddRange(admin, mentor, content);

        var areas = new[] { "Student Management", "Squads", "Mentors", "System Settings" };
        foreach (var a in areas)
        {
            db.RolePermissions.Add(new RolePermission(admin.Id, a, true, true, true));
            db.RolePermissions.Add(new RolePermission(mentor.Id, a, true, a != "System Settings", false));
            db.RolePermissions.Add(new RolePermission(content.Id, a, true, a is "Student Management" or "Squads", false));
        }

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

    public async Task UpdateRolePermissionsAsync(Guid roleId, IReadOnlyList<RolePermissionDto> permissions, CancellationToken cancellationToken)
    {
        var existing = await db.RolePermissions.Where(p => p.RoleId == roleId).ToListAsync(cancellationToken);
        db.RolePermissions.RemoveRange(existing);
        foreach (var p in permissions)
        {
            db.RolePermissions.Add(new RolePermission(roleId, p.Area, p.CanView, p.CanEdit, p.CanDelete));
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

    public async Task<bool> AssignUserRoleAsync(Guid userId, UserRole role, Guid? customRoleId, CancellationToken cancellationToken)
    {
        var user = await db.Users.SingleOrDefaultAsync(u => u.Id == userId, cancellationToken);
        if (user is null) return false;
        user.ChangeRole(role);
        user.CustomRoleId = customRoleId;
        return true;
    }
}
