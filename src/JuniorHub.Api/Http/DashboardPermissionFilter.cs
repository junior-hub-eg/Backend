using JuniorHub.Application.Admin;
using JuniorHub.Domain.Enums;
using Microsoft.AspNetCore.Mvc.Filters;

namespace JuniorHub.Api.Http;

/// <summary>
/// The Roles &amp; Permissions matrix on the other dashboards (27 Oct 2026): a mentor, teacher or student request to the API of
/// a page their role may not use answers 403 PERMISSION_DENIED (see <see cref="DashboardPermissions"/>).
/// </summary>
public sealed class DashboardPermissionFilter(DashboardAccessChecker checker) : IAsyncActionFilter
{
    private static readonly PathString ApiPath = "/api/v1";

    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        var http = context.HttpContext;
        if (http.Request.Path.StartsWithSegments(ApiPath) && AudienceOf(http.User) is { } audience
            && !await checker.AllowsAsync(audience, http.Request.Method, http.Request.Path.Value ?? "", http.RequestAborted))
        {
            context.Result = AdminPermissionFilter.PermissionDenied.ToProblem(http);
            return;
        }

        await next();
    }

    private static RoleAudience? AudienceOf(System.Security.Claims.ClaimsPrincipal user) =>
        user.IsInRole(nameof(UserRole.Mentor)) ? RoleAudience.Mentor
        : user.IsInRole(nameof(UserRole.Teacher)) ? RoleAudience.Teacher
        : user.IsInRole(nameof(UserRole.Student)) ? RoleAudience.Student
        : null;
}
