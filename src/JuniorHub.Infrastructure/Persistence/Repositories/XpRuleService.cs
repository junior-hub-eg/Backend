using JuniorHub.Application.Common;
using JuniorHub.Domain.Enums;
using JuniorHub.Domain.Learning;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace JuniorHub.Infrastructure.Persistence.Repositories;

/// <summary>
/// The admin's XP rulebook, read once per request. A reason without a row uses the default from the Xp settings, so the
/// behaviour before the rules were seeded is unchanged. The daily limit counts the student's awards of the reason since
/// the start of today's school day (Cairo), including awards added in this request and not saved yet.
/// </summary>
internal sealed class XpRuleService(JuniorHubDbContext db, IOptions<XpOptions> xp, TimeProvider clock) : IXpRules
{
    private Dictionary<XpReason, XpRule>? _rules;

    public async Task<int> PointsAsync(Guid studentId, XpReason reason, CancellationToken cancellationToken)
    {
        var (points, dailyLimit) = await RuleAsync(reason, cancellationToken);
        if (points <= 0) return 0;

        if (dailyLimit is { } limit)
        {
            var dayStart = SchoolCalendar.ToUtc(SchoolCalendar.Today(clock), TimeOnly.MinValue);
            var saved = await db.XpTransactions.CountAsync(t => t.StudentId == studentId && t.Reason == reason && t.CreatedUtc >= dayStart, cancellationToken);
            var pending = db.ChangeTracker.Entries<XpTransaction>()
                .Count(e => e.State == EntityState.Added && e.Entity.StudentId == studentId && e.Entity.Reason == reason);
            if (saved + pending >= limit) return 0;
        }
        return points;
    }

    public async Task<(int Points, int? DailyLimit)> RuleAsync(XpReason reason, CancellationToken cancellationToken)
    {
        _rules ??= await db.XpRules.AsNoTracking().ToDictionaryAsync(r => r.Reason, cancellationToken);
        if (!_rules.TryGetValue(reason, out var rule)) return (XpDefaults.For(xp.Value, reason), XpDefaults.DailyLimitFor(xp.Value, reason));
        return (rule.IsActive ? Math.Max(rule.Points, 0) : 0, rule.DailyLimit);
    }

    public async Task<int> RulePointsAsync(XpReason reason, CancellationToken cancellationToken)
    {
        _rules ??= await db.XpRules.AsNoTracking().ToDictionaryAsync(r => r.Reason, cancellationToken);
        if (!_rules.TryGetValue(reason, out var rule)) return XpDefaults.For(xp.Value, reason);
        return rule.IsActive ? Math.Max(rule.Points, 0) : 0;
    }
}
