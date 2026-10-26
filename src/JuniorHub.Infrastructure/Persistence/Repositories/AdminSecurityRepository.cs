using JuniorHub.Application.Abstractions;
using JuniorHub.Application.Admin.Security;
using JuniorHub.Domain.Common;
using JuniorHub.Domain.Enums;
using JuniorHub.Domain.People;
using JuniorHub.Domain.Platform;
using JuniorHub.Infrastructure.Auth;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace JuniorHub.Infrastructure.Persistence.Repositories;

/// <summary>Security and audit log of the admin pages (26 Oct 2026).</summary>
internal sealed class AdminSecurityRepository(JuniorHubDbContext db, IOptions<JwtOptions>? jwt = null) : IAdminSecurityRepository
{
    public async Task<AdminSecurityOverviewDto> GetOverviewAsync(Guid adminId, DateTime nowUtc, CancellationToken cancellationToken)
    {
        var admins = db.Users.AsNoTracking().Where(u => u.Role == UserRole.Admin);
        var activeSessions = await (
            from t in db.RefreshTokens.AsNoTracking()
            where t.RevokedUtc == null && t.ExpiresUtc > nowUtc
            join u in admins on t.UserId equals u.Id
            select t.Id).CountAsync(cancellationToken);
        var dayAgo = nowUtc.AddDays(-1);
        var weekAgo = nowUtc.AddDays(-7);
        var failed = await db.LoginAttempts.AsNoTracking().CountAsync(a => !a.Succeeded && a.CreatedUtc >= dayAgo, cancellationToken);
        var critical = await db.AdminAuditEntries.AsNoTracking()
            .CountAsync(e => e.Severity == AuditSeverity.Critical && e.CreatedUtc >= weekAgo, cancellationToken);
        var adminCount = await admins.CountAsync(cancellationToken);
        var signedIn = await admins.CountAsync(u => u.LastLoginUtc >= weekAgo, cancellationToken);
        var passwordChanged = await admins.Where(u => u.Id == adminId).Select(u => u.PasswordChangedUtc).FirstOrDefaultAsync(cancellationToken);

        return new AdminSecurityOverviewDto(
            activeSessions, failed, critical, adminCount, signedIn, BusinessRules.MaxFailedLogins,
            (int)BusinessRules.LockoutDuration.TotalMinutes, Application.Auth.PasswordRules.MinLength, jwt?.Value.RefreshTokenDays ?? new JwtOptions().RefreshTokenDays,
            passwordChanged);
    }

    public async Task<PagedDto<AuditEntryDto>> GetAuditAsync(AuditQuery query, CancellationToken cancellationToken)
    {
        query = (query ?? new AuditQuery()).Normalized();
        var filtered = Filter(query);
        var total = await filtered.CountAsync(cancellationToken);
        var items = await Project(filtered.OrderByDescending(e => e.CreatedUtc).Skip((query.Page - 1) * query.PageSize).Take(query.PageSize))
            .ToListAsync(cancellationToken);
        return new PagedDto<AuditEntryDto>(items, total, query.Page, query.PageSize);
    }

    public async Task<IReadOnlyList<AuditEntryDto>> ExportAuditAsync(AuditQuery query, int limit, CancellationToken cancellationToken) =>
        await Project(Filter((query ?? new AuditQuery()).Normalized()).OrderByDescending(e => e.CreatedUtc).Take(limit)).ToListAsync(cancellationToken);

    public async Task<PagedDto<LoginAttemptDto>> GetLoginsAsync(bool? succeeded, int page, int pageSize, CancellationToken cancellationToken)
    {
        var attempts = db.LoginAttempts.AsNoTracking();
        if (succeeded is { } value) attempts = attempts.Where(a => a.Succeeded == value);
        var total = await attempts.CountAsync(cancellationToken);
        var items = await attempts.OrderByDescending(a => a.CreatedUtc).Skip((page - 1) * pageSize).Take(pageSize)
            .Select(a => new LoginAttemptDto(a.Id, a.Email, a.UserId, a.Role, a.Succeeded, a.FailureReason, a.AdminLogin, a.Ip, a.UserAgent, a.CreatedUtc))
            .ToListAsync(cancellationToken);
        return new PagedDto<LoginAttemptDto>(items, total, page, pageSize);
    }

    public async Task<IReadOnlyList<AdminSignInSessionDto>> GetSessionsAsync(DateTime nowUtc, string? currentRefreshToken, CancellationToken cancellationToken)
    {
        var currentHash = string.IsNullOrEmpty(currentRefreshToken) ? null : RefreshTokenStore.Hash(currentRefreshToken);
        var rows = await (
            from t in db.RefreshTokens.AsNoTracking()
            where t.RevokedUtc == null && t.ExpiresUtc > nowUtc
            join u in db.Users.AsNoTracking() on t.UserId equals u.Id
            where u.Role == UserRole.Admin
            orderby t.CreatedUtc descending
            select new { t.Id, t.UserId, u.FullName, u.Email, t.CreatedByIp, t.UserAgent, t.CreatedUtc, t.ExpiresUtc, t.TokenHash })
            .ToListAsync(cancellationToken);
        return rows.Select(r => new AdminSignInSessionDto(
            r.Id, r.UserId, r.FullName, r.Email, r.CreatedByIp, r.UserAgent, r.CreatedUtc, r.ExpiresUtc, r.TokenHash == currentHash)).ToList();
    }

    public async Task<bool> RevokeSessionAsync(Guid id, DateTime nowUtc, CancellationToken cancellationToken)
    {
        var token = await (
            from t in db.RefreshTokens
            where t.Id == id && t.RevokedUtc == null && t.ExpiresUtc > nowUtc
            join u in db.Users on t.UserId equals u.Id
            where u.Role == UserRole.Admin
            select t).FirstOrDefaultAsync(cancellationToken);
        if (token is null) return false;
        token.RevokedUtc = nowUtc;
        return true;
    }

    private IQueryable<AdminAuditEntry> Filter(AuditQuery query)
    {
        var entries = db.AdminAuditEntries.AsNoTracking();
        if (query.Module is { } module) entries = entries.Where(e => e.Module == module);
        if (query.Severity is { } severity) entries = entries.Where(e => e.Severity == severity);
        if (query.Actor is { } actor) entries = entries.Where(e => e.ActorName.Contains(actor));
        if (query.FromUtc is { } from) entries = entries.Where(e => e.CreatedUtc >= from);
        if (query.ToUtc is { } to) entries = entries.Where(e => e.CreatedUtc <= to);
        return entries;
    }

    private static IQueryable<AuditEntryDto> Project(IQueryable<AdminAuditEntry> entries) =>
        entries.Select(e => new AuditEntryDto(
            e.Id, e.ActorId, e.ActorName, e.ActorRole, e.Action, e.Module, e.Summary, e.TargetId, e.StatusCode, e.Ip, e.UserAgent, e.Severity,
            e.CreatedUtc));

    internal static string? Clip(string? value, int max) =>
        string.IsNullOrEmpty(value) ? null : value.Length <= max ? value : value[..max];
}
