using JuniorHub.Application.Admin;
using JuniorHub.Application.Common;
using JuniorHub.Infrastructure.Auth;
using Microsoft.AspNetCore.Mvc.Filters;

namespace JuniorHub.Api.Http;

/// <summary>
/// The Roles &amp; Permissions matrix (26 Oct 2026): a request to api/v1/admin answers 403 PERMISSION_DENIED when the admin's
/// role may not do that action in that module. The owner and admins without a custom role (System Admin) can do all.
/// </summary>
public sealed class AdminPermissionFilter(AdminAccessChecker checker) : IAsyncActionFilter
{
    private static readonly PathString AdminPath = "/api/v1/admin";

    public static readonly Error PermissionDenied = new(
        "PERMISSION_DENIED", "Your role does not allow this. Ask the main admin for access.", ErrorType.Forbidden);

    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        var http = context.HttpContext;
        if (http.Request.Path.StartsWithSegments(AdminPath) && http.User.IsInRole("Admin")
            && Guid.TryParse(http.User.FindFirst(JwtClaims.Subject)?.Value, out var adminId)
            && !await checker.AllowsAsync(adminId, http.Request.Method, http.Request.Path.Value ?? "", http.RequestAborted))
        {
            context.Result = PermissionDenied.ToProblem(http);
            return;
        }

        await next();
    }
}
