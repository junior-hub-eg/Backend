using JuniorHub.Application.Abstractions;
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
    Task<bool> AssignUserRoleAsync(Guid userId, UserRole role, Guid? customRoleId, CancellationToken cancellationToken);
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
    bool CanDelete);

public sealed record AdminRoleDto(
    Guid Id,
    string Name,
    string Meta,
    bool IsSystemRole,
    IReadOnlyList<RolePermissionDto> Permissions);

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

        var defaultAreas = new[] { "Student Management", "Squads", "Mentors", "System Settings" };
        var permissions = defaultAreas.Select(area =>
        {
            var p = request.Permissions?.FirstOrDefault(x => x.Area.Equals(area, StringComparison.OrdinalIgnoreCase));
            return new RolePermission(role.Id, area, p?.CanView ?? true, p?.CanEdit ?? false, p?.CanDelete ?? false);
        }).ToList();

        repo.AddRole(role, permissions);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        var dtos = permissions.Select(p => new RolePermissionDto(p.Area, p.CanView, p.CanEdit, p.CanDelete)).ToList();
        return new AdminRoleDto(role.Id, role.Name, $"{role.Name} - 0 Users", false, dtos);
    }
}

public sealed class UpdateAdminRoleHandler(
    IAdminSubmissionsAndRolesRepository repo,
    IUnitOfWork unitOfWork)
{
    public async Task<Result<AdminRoleDto>> HandleAsync(Guid id, UpdateRoleRequest request, CancellationToken cancellationToken)
    {
        var role = await repo.GetRoleTrackedAsync(id, cancellationToken);
        if (role is null) return new Error("ROLE_NOT_FOUND", "Role not found.", ErrorType.NotFound);

        role.Update(request.Name, request.Description ?? role.Description);
        if (request.Permissions is not null)
            await repo.UpdateRolePermissionsAsync(id, request.Permissions, cancellationToken);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        var perms = await repo.GetRolePermissionsAsync(id, cancellationToken);
        var dtos = perms.Select(p => new RolePermissionDto(p.Area, p.CanView, p.CanEdit, p.CanDelete)).ToList();
        return new AdminRoleDto(role.Id, role.Name, $"{role.Name}", role.IsSystemRole, dtos);
    }
}

public sealed class DeleteAdminRoleHandler(IAdminSubmissionsAndRolesRepository repo, IUnitOfWork unitOfWork)
{
    public async Task<Result<bool>> HandleAsync(Guid id, CancellationToken cancellationToken)
    {
        var role = await repo.GetRoleTrackedAsync(id, cancellationToken);
        if (role is null) return new Error("ROLE_NOT_FOUND", "Role not found.", ErrorType.NotFound);
        if (role.IsSystemRole) return new Error("CANNOT_DELETE_SYSTEM_ROLE", "System roles cannot be deleted.", ErrorType.Conflict);

        var success = await repo.DeleteRoleAsync(id, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return success;
    }
}

public sealed class AssignUserRoleHandler(IAdminSubmissionsAndRolesRepository repo, IUnitOfWork unitOfWork)
{
    public async Task<Result<bool>> HandleAsync(Guid userId, AssignUserRoleRequest request, CancellationToken cancellationToken)
    {
        if (!Enum.TryParse<UserRole>(request.Role, ignoreCase: true, out var parsedRole))
            return new Error("INVALID_ROLE", $"Role must be one of: {string.Join(", ", Enum.GetNames<UserRole>())}.", ErrorType.Validation);

        var updated = await repo.AssignUserRoleAsync(userId, parsedRole, request.CustomRoleId, cancellationToken);
        if (!updated) return new Error("USER_NOT_FOUND", "User not found.", ErrorType.NotFound);

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return true;
    }
}
