using JuniorHub.Application.Abstractions;
using JuniorHub.Application.Admin.Security;
using JuniorHub.Domain.Platform;
using JuniorHub.Infrastructure.Auth;
using JuniorHub.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace JuniorHub.Api.Http;

/// <summary>
/// The admin audit log (26 Oct 2026): every request that is not a read to api/v1/admin, and the admin sign-in, is written
/// down with its result, also when it fails or is refused. It is saved in its own scope, so the request's unsaved
/// changes are never saved with it, and a failure to save is only logged.
/// </summary>
internal sealed class AdminAuditMiddleware(RequestDelegate next, IServiceScopeFactory scopes, TimeProvider clock, ILogger<AdminAuditMiddleware> logger)
{
    private static readonly PathString AdminPath = "/api/v1/admin";
    private static readonly PathString AdminLoginPath = "/api/v1/auth/admin/login";

    public async Task InvokeAsync(HttpContext context)
    {
        if (!ShouldAudit(context.Request))
        {
            await next(context);
            return;
        }

        try
        {
            await next(context);
        }
        catch
        {
            await WriteAsync(context, StatusCodes.Status500InternalServerError);
            throw;
        }
        await WriteAsync(context, context.Response.StatusCode);
    }

    private static bool ShouldAudit(HttpRequest request) =>
        !HttpMethods.IsGet(request.Method) && !HttpMethods.IsHead(request.Method) && !HttpMethods.IsOptions(request.Method)
        && (request.Path.StartsWithSegments(AdminPath) || request.Path.StartsWithSegments(AdminLoginPath));

    private async Task WriteAsync(HttpContext context, int statusCode)
    {
        try
        {
            var method = context.Request.Method.ToUpperInvariant();
            var path = context.Request.Path.Value ?? "";
            var module = AdminAudit.ModuleOf(path);

            Guid? actorId = Guid.TryParse(context.User.FindFirst(JwtClaims.Subject)?.Value, out var id) ? id : null;
            var actorRole = context.User.FindFirst(JwtClaims.Role)?.Value;
            string? actorName = null;
            if (actorId is null && context.RequestServices.GetService<IRequestInfo>()?.SignedIn is { } signedIn)
            {
                actorId = signedIn.Id;
                actorName = signedIn.FullName;
                actorRole = signedIn.Role;
            }

            await using var scope = scopes.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<JuniorHubDbContext>();
            if (actorName is null && actorId is { } userId)
                actorName = await db.Users.AsNoTracking().Where(u => u.Id == userId).Select(u => u.FullName).FirstOrDefaultAsync();

            db.AdminAuditEntries.Add(new AdminAuditEntry
            {
                ActorId = actorId,
                ActorName = AdminAudit.Truncate(actorName ?? "Anonymous", 200),
                ActorRole = actorRole,
                Action = AdminAudit.Truncate($"{method} {path}", 300),
                Module = module,
                Summary = AdminAudit.Truncate(AdminAudit.SummaryOf(method, path, module, statusCode), 500),
                TargetId = AdminAudit.TargetOf(path),
                StatusCode = statusCode,
                Ip = Clip(context.Connection.RemoteIpAddress?.ToString(), 64),
                UserAgent = Clip(context.Request.Headers.UserAgent.ToString(), 400),
                Severity = AdminAudit.SeverityOf(method, module, statusCode),
                CreatedUtc = clock.GetUtcNow().UtcDateTime,
            });
            await db.SaveChangesAsync();
        }
        catch (Exception exception)
        {
            logger.LogWarning(exception, "Could not write the admin audit entry.");
        }
    }

    private static string? Clip(string? value, int max) =>
        string.IsNullOrEmpty(value) ? null : value.Length <= max ? value : value[..max];
}
