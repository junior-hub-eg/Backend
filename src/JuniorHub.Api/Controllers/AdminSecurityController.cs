using System.Text;
using JuniorHub.Api.Http;
using JuniorHub.Application.Admin.Security;
using JuniorHub.Application.Students;
using JuniorHub.Domain.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace JuniorHub.Api.Controllers;

/// <summary>
/// The admin's Security page (26 Oct 2026): the audit trail, sign-in history, admin sessions and the admin's own password.
/// Same rules as <see cref="AdminController"/>: only the Admin account.
/// </summary>
[ApiController]
[Route("api/v1/admin")]
[Authorize(Roles = "Admin")]
[AllowWithoutTrack]
public sealed class AdminSecurityController : ControllerBase
{
    /// <summary>Active admin sessions, failed sign-ins in 24 hours, critical events in 7 days, admins, and the rules in force.</summary>
    [HttpGet("security/overview")]
    [ProducesResponseType<AdminSecurityOverviewDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Overview([FromServices] GetSecurityOverviewHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(cancellationToken)).ToActionResult(this);

    /// <summary>The audit trail, newest first. Filters: module, severity, actor name, time range.</summary>
    [HttpGet("audit")]
    [ProducesResponseType<PagedDto<AuditEntryDto>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Audit(
        [FromQuery] string? module, [FromQuery] AuditSeverity? severity, [FromQuery] string? actor, [FromQuery] DateTime? fromUtc,
        [FromQuery] DateTime? toUtc, [FromServices] GetAuditLogHandler handler, CancellationToken cancellationToken,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 20) =>
        (await handler.HandleAsync(new AuditQuery(module, severity, actor, ToUtc(fromUtc), ToUtc(toUtc), page, pageSize), cancellationToken))
            .ToActionResult(this);

    /// <summary>The audit trail with the same filters as a CSV file.</summary>
    [HttpGet("audit/export")]
    [Produces("text/csv")]
    public async Task<IActionResult> Export(
        [FromQuery] string? module, [FromQuery] AuditSeverity? severity, [FromQuery] string? actor, [FromQuery] DateTime? fromUtc,
        [FromQuery] DateTime? toUtc, [FromServices] ExportAuditLogHandler handler, CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(new AuditQuery(module, severity, actor, ToUtc(fromUtc), ToUtc(toUtc)), cancellationToken);
        if (!result.IsSuccess) return result.Error!.ToProblem(HttpContext);
        var bytes = Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(result.Value!)).ToArray();
        return File(bytes, "text/csv; charset=utf-8", $"audit-log-{DateTime.UtcNow:yyyyMMdd-HHmm}.csv");
    }

    /// <summary>Sign-in attempts on both login pages, newest first; succeeded=false for the failed ones.</summary>
    [HttpGet("security/logins")]
    [ProducesResponseType<PagedDto<LoginAttemptDto>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Logins(
        [FromQuery] bool? succeeded, [FromServices] GetLoginAttemptsHandler handler, CancellationToken cancellationToken,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 20) =>
        (await handler.HandleAsync(succeeded, page, pageSize, cancellationToken)).ToActionResult(this);

    /// <summary>Admin sessions that stay signed in, newest first; isCurrent marks this browser's.</summary>
    [HttpGet("security/sessions")]
    [ProducesResponseType<IReadOnlyList<AdminSignInSessionDto>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Sessions([FromServices] GetAdminSessionsHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(RefreshCookie.Read(Request), cancellationToken)).ToActionResult(this);

    /// <summary>Signs an admin session out. 404 SESSION_NOT_FOUND when it has already ended.</summary>
    [HttpDelete("security/sessions/{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> RevokeSession(Guid id, [FromServices] RevokeAdminSessionHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(id, cancellationToken)).ToNoContent(this);

    /// <summary>
    /// Changes the signed-in admin's password with the current one (same rules as everyone's). Other sessions are signed out.
    /// 400 CURRENT_PASSWORD_WRONG or SAME_PASSWORD.
    /// </summary>
    [EnableRateLimiting(RateLimits.Auth)]
    [HttpPut("me/password")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> ChangePassword(
        [FromBody] ChangePasswordRequest request, [FromServices] ChangePasswordHandler handler, CancellationToken cancellationToken)
    {
        request = request with { ConfirmPassword = request.ConfirmPassword ?? request.NewPassword };
        var result = await handler.HandleAsync(request, RefreshCookie.Read(Request) is not null, cancellationToken);
        if (!result.IsSuccess) return result.Error!.ToProblem(HttpContext);
        if (result.Value!.RefreshToken is { } refreshToken) RefreshCookie.Write(Response, refreshToken);
        return NoContent();
    }

    private static DateTime? ToUtc(DateTime? value) => value switch
    {
        null => null,
        { Kind: DateTimeKind.Utc } utc => utc,
        { Kind: DateTimeKind.Local } local => local.ToUniversalTime(),
        { } unspecified => DateTime.SpecifyKind(unspecified, DateTimeKind.Utc),
    };
}
