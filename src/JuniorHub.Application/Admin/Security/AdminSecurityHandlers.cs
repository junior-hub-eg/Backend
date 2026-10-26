using System.Globalization;
using System.Text;
using JuniorHub.Application.Abstractions;
using JuniorHub.Application.Common;

namespace JuniorHub.Application.Admin.Security;

public static class AdminSecurityErrors
{
    public static readonly Error SessionNotFound = new("SESSION_NOT_FOUND", "This session has already ended.", ErrorType.NotFound);
}

/// <summary>The numbers at the top of the Security page and the hardening rules that are in force.</summary>
public sealed class GetSecurityOverviewHandler(IAdminSecurityRepository repository, ICurrentAdmin currentAdmin, TimeProvider clock)
{
    public async Task<Result<AdminSecurityOverviewDto>> HandleAsync(CancellationToken cancellationToken) =>
        await repository.GetOverviewAsync(currentAdmin.Id, clock.GetUtcNow().UtcDateTime, cancellationToken);
}

/// <summary>The audit trail, newest first, with filters and pages.</summary>
public sealed class GetAuditLogHandler(IAdminSecurityRepository repository)
{
    public async Task<Result<PagedDto<AuditEntryDto>>> HandleAsync(AuditQuery query, CancellationToken cancellationToken) =>
        await repository.GetAuditAsync(query.Normalized(), cancellationToken);
}

/// <summary>The audit trail as a CSV file (the filters of the list, at most <see cref="MaxRows"/> rows).</summary>
public sealed class ExportAuditLogHandler(IAdminSecurityRepository repository)
{
    public const int MaxRows = 10_000;

    public async Task<Result<string>> HandleAsync(AuditQuery query, CancellationToken cancellationToken)
    {
        var rows = await repository.ExportAuditAsync(query.Normalized(), MaxRows, cancellationToken);
        var csv = new StringBuilder("Time (UTC),Actor,Role,Module,Action,Summary,Target,Status,Severity,IP,User agent\n");
        foreach (var row in rows)
        {
            csv.AppendJoin(',',
                Cell(row.CreatedUtc.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture)), Cell(row.ActorName), Cell(row.ActorRole),
                Cell(row.Module), Cell(row.Action), Cell(row.Summary), Cell(row.TargetId?.ToString()),
                Cell(row.StatusCode.ToString(CultureInfo.InvariantCulture)), Cell(row.Severity.ToString()), Cell(row.Ip), Cell(row.UserAgent));
            csv.Append('\n');
        }
        return csv.ToString();
    }

    // Quotes every cell, and stops spreadsheet formulas (CSV injection).
    private static string Cell(string? value)
    {
        value ??= "";
        if (value.Length > 0 && "=+-@\t\r".Contains(value[0])) value = "'" + value;
        return "\"" + value.Replace("\"", "\"\"") + "\"";
    }
}

public sealed class GetLoginAttemptsHandler(IAdminSecurityRepository repository)
{
    public async Task<Result<PagedDto<LoginAttemptDto>>> HandleAsync(bool? succeeded, int page, int pageSize, CancellationToken cancellationToken) =>
        await repository.GetLoginsAsync(succeeded, Math.Max(1, page), Math.Clamp(pageSize, 1, AuditQuery.MaxPageSize), cancellationToken);
}

/// <summary>Admin sessions that stay signed in: refresh tokens of admin accounts that are not revoked or expired.</summary>
public sealed class GetAdminSessionsHandler(IAdminSecurityRepository repository, TimeProvider clock)
{
    public async Task<Result<IReadOnlyList<AdminSignInSessionDto>>> HandleAsync(string? currentRefreshToken, CancellationToken cancellationToken) =>
        (await repository.GetSessionsAsync(clock.GetUtcNow().UtcDateTime, currentRefreshToken, cancellationToken)).ToList();
}

/// <summary>Signs an admin session out: its refresh token can no longer be used.</summary>
public sealed class RevokeAdminSessionHandler(IAdminSecurityRepository repository, IUnitOfWork unitOfWork, TimeProvider clock)
{
    public async Task<Result<bool>> HandleAsync(Guid id, CancellationToken cancellationToken)
    {
        if (!await repository.RevokeSessionAsync(id, clock.GetUtcNow().UtcDateTime, cancellationToken)) return AdminSecurityErrors.SessionNotFound;
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return true;
    }
}
