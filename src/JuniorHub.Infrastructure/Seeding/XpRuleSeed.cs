using JuniorHub.Application.Common;
using JuniorHub.Domain.Learning;
using JuniorHub.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace JuniorHub.Infrastructure.Seeding;

/// <summary>
/// One XP rule per reason with today's amounts (admin rewards, 26 Oct 2026). Only missing rows are added, so the admin's
/// edits on the live server are kept.
/// </summary>
public static class XpRuleSeed
{
    public static async Task<int> EnsureAsync(JuniorHubDbContext db, XpOptions options, DateTime nowUtc, CancellationToken cancellationToken = default)
    {
        var existing = await db.XpRules.Select(r => r.Reason).ToListAsync(cancellationToken);
        var missing = XpDefaults.RuledReasons.Where(r => !existing.Contains(r)).ToList();
        foreach (var reason in missing)
            db.XpRules.Add(new XpRule
            {
                Reason = reason, Points = XpDefaults.For(options, reason), DailyLimit = XpDefaults.DailyLimitFor(options, reason),
                IsActive = true, UpdatedUtc = nowUtc,
            });
        if (missing.Count > 0) await db.SaveChangesAsync(cancellationToken);
        return missing.Count;
    }
}
