using JuniorHub.Application.Platform;
using JuniorHub.Infrastructure.Auth;
using Microsoft.AspNetCore.Mvc;

namespace JuniorHub.Api.Http;

/// <summary>
/// System Settings maintenance mode (23 Oct 2026): every API call answers 503 MAINTENANCE, except for the admin, the admin
/// login and the public status, so the admin can still sign in and turn it off.
/// </summary>
internal sealed class MaintenanceMiddleware(RequestDelegate next)
{
    private static readonly string[] AlwaysOpen =
    [
        "/api/v1/platform/status",
        "/api/v1/auth/admin/login",
        "/api/v1/auth/refresh",
        "/api/v1/auth/logout",
    ];

    public async Task InvokeAsync(HttpContext context, IPlatformSettings settings)
    {
        var path = context.Request.Path;
        if (!path.StartsWithSegments("/api") && !path.StartsWithSegments(Live.LiveHub.Path)
            || AlwaysOpen.Any(open => path.StartsWithSegments(open))
            || context.User.HasClaim(JwtClaims.Role, "Admin")
            || !(await settings.GetAsync(context.RequestAborted)).MaintenanceMode)
        {
            await next(context);
            return;
        }

        await PlatformErrors.Maintenance.ToProblem(context).ExecuteResultAsync(new ActionContext { HttpContext = context });
    }
}
