using JuniorHub.Application.Abstractions;
using JuniorHub.Application.Auth;
using JuniorHub.Application.Common;
using JuniorHub.Domain.Enums;
using JuniorHub.Domain.People;

namespace JuniorHub.Application.Admin;

// ─── Repository ──────────────────────────────────────────────────────────────

public interface IAdminSubmissionsAndRolesRepository
{
    Task<AdminSubmissionsOverviewDto> GetSubmissionsOverviewAsync(string? status, string? track, int page, CancellationToken cancellationToken);
    Task<AdminSubmissionDetailDto?> GetSubmissionDetailAsync(Guid id, CancellationToken cancellationToken);

    Task<IReadOnlyList<AdminRoleDto>> GetRolesAsync(CancellationToken cancellationToken);
    Task<Role?> GetRoleTrackedAsync(Guid id, CancellationToken cancellationToken);
    Task<IReadOnlyList<RolePermission>> GetRolePermissionsAsync(Guid roleId, CancellationToken cancellationToken);
    void AddRole(Role role, IReadOnlyList<RolePermission> permissions);
    Task UpdateRolePermissionsAsync(Guid roleId, IReadOnlyList<RolePermissionDto> permissions, CancellationToken cancellationToken);
    Task<bool> DeleteRoleAsync(Guid id, CancellationToken cancellationToken);
    Task<int> CountRoleUsersAsync(Guid roleId, CancellationToken cancellationToken);
    Task<User?> GetUserTrackedAsync(Guid userId, CancellationToken cancellationToken);
}

// ─── DTOs ────────────────────────────────────────────────────────────────────

public sealed record AdminSubmissionsOverviewDto(
    AdminSubmissionsStatsDto Stats,
    IReadOnlyList<AdminSubmissionRowDto> Rows);

public sealed record AdminSubmissionsStatsDto(
    int TotalSubmissions,
    string AvgScore,
    int PendingReview,
    int Approved);

public sealed record AdminSubmissionRowDto(
    Guid Id,
    string Student,
    string Assignment,
    string Track,
    string Status,
    string Avatar,
    string Bg,
    string Type,
    DateTime SubmittedUtc);

public sealed record AdminSubmissionDetailDto(
    Guid Id,
    string StudentOrSquad,
    string Title,
    string Track,
    string Status,
    decimal? Score,
    string? Answer,
    string? Feedback,
    DateTime SubmittedUtc);

public sealed record RolePermissionDto(
    string Area,
    bool CanView,
    bool CanEdit,
    bool CanDelete,
    bool CanCreate = false,
    bool CanApprove = false,
    bool CanExport = false);

public sealed record AdminRoleDto(
    Guid Id,
    string Name,
    string Meta,
    bool IsSystemRole,
    IReadOnlyList<RolePermissionDto> Permissions,
    RoleAudience Audience = RoleAudience.Admin);

public sealed record CreateRoleRequest(
    string Name,
    string Description,
    IReadOnlyList<RolePermissionDto>? Permissions);

/// <param name="Description">Null keeps the current description.</param>
public sealed record UpdateRoleRequest(
    string Name,
    string? Description,
    IReadOnlyList<RolePermissionDto>? Permissions);

public sealed record AssignUserRoleRequest(
    string Role,
    Guid? CustomRoleId);

// ─── Handlers ────────────────────────────────────────────────────────────────

public sealed class GetAdminSubmissionsHandler(IAdminSubmissionsAndRolesRepository repo)
{
    public async Task<Result<AdminSubmissionsOverviewDto>> HandleAsync(string? status, string? track, int page, CancellationToken cancellationToken) =>
        await repo.GetSubmissionsOverviewAsync(status, track, Math.Max(1, page), cancellationToken);
}

public sealed class GetAdminSubmissionDetailHandler(IAdminSubmissionsAndRolesRepository repo)
{
    public async Task<Result<AdminSubmissionDetailDto>> HandleAsync(Guid id, CancellationToken cancellationToken)
    {
        var item = await repo.GetSubmissionDetailAsync(id, cancellationToken);
        if (item is null) return new Error("SUBMISSION_NOT_FOUND", "Submission not found.", ErrorType.NotFound);
        return item;
    }
}

public sealed class GetAdminRolesHandler(IAdminSubmissionsAndRolesRepository repo)
{
    public async Task<Result<IReadOnlyList<AdminRoleDto>>> HandleAsync(CancellationToken cancellationToken) =>
        (await repo.GetRolesAsync(cancellationToken)).ToList();
}

public sealed class CreateAdminRoleHandler(
    IAdminSubmissionsAndRolesRepository repo,
    IUnitOfWork unitOfWork,
    TimeProvider clock)
{
    public async Task<Result<AdminRoleDto>> HandleAsync(CreateRoleRequest request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Name))
            return new Error("INVALID_NAME", "Role name is required.", ErrorType.Validation);

        var now = clock.GetUtcNow().UtcDateTime;
        var role = new Role(request.Name, request.Description ?? "", false, now);

        var permissions = AdminPermissions.Areas.Select(area =>
        {
            var p = request.Permissions?.FirstOrDefault(x => x.Area.Equals(area, StringComparison.OrdinalIgnoreCase))
                ?? AdminPermissions.Default(role.Name, false, area);
            return new RolePermission(role.Id, area, p.CanView, p.CanEdit, p.CanDelete, p.CanCreate, p.CanApprove, p.CanExport);
        }).ToList();

        repo.AddRole(role, permissions);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return new AdminRoleDto(role.Id, role.Name, $"{role.Description} - 0 Users", false, permissions.Select(AdminPermissions.Dto).ToList());
    }
}

/// <summary>
/// Saves a role's name and matrix. The System Admin role always keeps full access, and an admin cannot change the role
/// they have themselves, so nobody locks themselves out (or gives themselves more).
/// </summary>
public sealed class UpdateAdminRoleHandler(
    IAdminSubmissionsAndRolesRepository repo,
    IUnitOfWork unitOfWork,
    ICurrentAdmin current,
    IAdminAccessRepository access,
    AdminAccessChecker checker,
    DashboardPermissionCache dashboardPermissions)
{
    public async Task<Result<AdminRoleDto>> HandleAsync(Guid id, UpdateRoleRequest request, CancellationToken cancellationToken)
    {
        var role = await repo.GetRoleTrackedAsync(id, cancellationToken);
        if (role is null) return new Error("ROLE_NOT_FOUND", "Role not found.", ErrorType.NotFound);
        if (string.IsNullOrWhiteSpace(request.Name))
            return new Error("INVALID_NAME", "Role name is required.", ErrorType.Validation);

        if (request.Permissions is not null)
        {
            var audience = DashboardPermissions.AudienceOf(role);
            if (request.Permissions.FirstOrDefault(p => AdminPermissions.AreaOf(p.Area, audience) is null) is { } unknown)
                return new Error("UNKNOWN_MODULE", $"Unknown module: {unknown.Area}.", ErrorType.Validation);
            if (AdminPermissions.IsSystemAdmin(role) && request.Permissions.Any(p => !(p.CanView && p.CanCreate && p.CanEdit && p.CanDelete && p.CanApprove && p.CanExport)))
                return new Error("SYSTEM_ADMIN_LOCKED", "The System Admin role always keeps full access.", ErrorType.Conflict);

            var me = await access.GetAccessAsync(current.Id, cancellationToken);
            if (me is not null && me.CustomRole?.Id == id && !checker.FullAccess(me))
                return new Error("OWN_ROLE", "You cannot change the permissions of your own role.", ErrorType.Conflict);
        }

        if (AdminPermissions.IsSystemAdmin(role) && request.Name.Trim() != role.Name)
            return new Error("SYSTEM_ADMIN_LOCKED", "The System Admin role cannot be renamed.", ErrorType.Conflict);
        // The dashboard roles are found by their names.
        if (DashboardPermissions.AudienceOf(role) != RoleAudience.Admin && request.Name.Trim() != role.Name)
            return new Error("DASHBOARD_ROLE_LOCKED", "The Mentor, Teacher and Student roles cannot be renamed.", ErrorType.Conflict);

        role.Update(request.Name, request.Description ?? role.Description);
        if (request.Permissions is not null)
            await repo.UpdateRolePermissionsAsync(id, request.Permissions, cancellationToken);

        await unitOfWork.SaveChangesAsync(cancellationToken);
        dashboardPermissions.Clear();

        var roles = await repo.GetRolesAsync(cancellationToken);
        return roles.Single(r => r.Id == id);
    }
}

public sealed class DeleteAdminRoleHandler(IAdminSubmissionsAndRolesRepository repo, IUnitOfWork unitOfWork)
{
    public async Task<Result<bool>> HandleAsync(Guid id, CancellationToken cancellationToken)
    {
        var role = await repo.GetRoleTrackedAsync(id, cancellationToken);
        if (role is null) return new Error("ROLE_NOT_FOUND", "Role not found.", ErrorType.NotFound);
        if (role.IsSystemRole) return new Error("CANNOT_DELETE_SYSTEM_ROLE", "System roles cannot be deleted.", ErrorType.Conflict);
        // Deleting a role in use would give its users full access (no custom role = System Admin).
        if (await repo.CountRoleUsersAsync(id, cancellationToken) > 0)
            return new Error("ROLE_IN_USE", "Move the users of this role to another role first.", ErrorType.Conflict);

        var success = await repo.DeleteRoleAsync(id, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return success;
    }
}

/// <summary>
/// Gives an account a role. Admin accounts get a custom role from the matrix (none = System Admin); only the owner may
/// change an admin's role, nobody changes their own, and the owner always stays a full admin.
/// </summary>
public sealed class AssignUserRoleHandler(
    IAdminSubmissionsAndRolesRepository repo,
    IUnitOfWork unitOfWork,
    ICurrentAdmin current,
    IUserRepository users,
    IAdminOwner owner)
{
    public async Task<Result<bool>> HandleAsync(Guid userId, AssignUserRoleRequest request, CancellationToken cancellationToken)
    {
        if (!Enum.TryParse<UserRole>(request.Role, ignoreCase: true, out var parsedRole))
            return new Error("INVALID_ROLE", $"Role must be one of: {string.Join(", ", Enum.GetNames<UserRole>())}.", ErrorType.Validation);

        var user = await repo.GetUserTrackedAsync(userId, cancellationToken);
        if (user is null) return new Error("USER_NOT_FOUND", "User not found.", ErrorType.NotFound);
        if (userId == current.Id)
            return new Error("CANNOT_CHANGE_OWN_ROLE", "You cannot change your own role.", ErrorType.Conflict);
        if (owner.IsOwner(user.Email))
            return new Error("OWNER_ROLE_LOCKED", "The main admin always keeps full access.", ErrorType.Conflict);
        if ((user.Role == UserRole.Admin || parsedRole == UserRole.Admin)
            && !await Owner.IsSignedInAsync(current, users, owner, cancellationToken))
            return new Error("NOT_THE_OWNER", "Only the main admin can change an admin's role.", ErrorType.Forbidden);

        Guid? customRoleId = null;
        if (request.CustomRoleId is { } roleId)
        {
            var role = await repo.GetRoleTrackedAsync(roleId, cancellationToken);
            if (role is null) return new Error("ROLE_NOT_FOUND", "Role not found.", ErrorType.NotFound);
            if (DashboardPermissions.AudienceOf(role) != RoleAudience.Admin)
                return new Error("NOT_AN_ADMIN_ROLE", "The Mentor, Teacher and Student roles are for their dashboards, not for admins.", ErrorType.Validation);
            customRoleId = AdminPermissions.IsSystemAdmin(role) ? null : role.Id;
        }

        user.ChangeRole(parsedRole);
        user.CustomRoleId = customRoleId;
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return true;
    }
}
