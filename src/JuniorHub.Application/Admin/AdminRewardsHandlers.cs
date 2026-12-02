using System.Globalization;
using System.Text;
using FluentValidation;
using JuniorHub.Application.Abstractions;
using JuniorHub.Application.Common;
using JuniorHub.Domain.Activity;
using JuniorHub.Domain.Enums;
using JuniorHub.Domain.Learning;
using JuniorHub.Domain.People;
using Microsoft.Extensions.Options;

namespace JuniorHub.Application.Admin;

// Rewards & gamification managed by the admin (26 Oct 2026): XP rulebook, badges, leaderboards and the XP ledger.

public sealed record RewardsOverviewDto(
    long XpAwarded, long XpAwardedLast7Days, int BadgesEarned, int ActiveBadges, int TotalBadges, int StudentsWithXp, decimal AverageXp);

public sealed record StudentLeaderDto(
    int Rank, Guid StudentId, string FullName, string? PhotoUrl, int TotalXp, int Badges, string? SchoolName, IReadOnlyList<string> Tracks);

public sealed record SquadLeaderDto(int Rank, Guid SquadId, string Name, string ProjectTitle, int Members, int TotalXp);

public sealed record XpLedgerEntryDto(Guid Id, Guid StudentId, string StudentName, XpReason Reason, int Points, Guid SourceId, DateTime CreatedUtc);

public sealed record XpLedgerPageDto(IReadOnlyList<XpLedgerEntryDto> Items, int Page, int PageSize, int Total);

public sealed record AdminBadgeDto(
    Guid Id, string Code, string Name, string? Description, BadgeType Type, BadgeRarity Rarity, string IconKey, int XpBonus,
    bool IsActive, DateTime CreatedUtc, int Holders);

public sealed record BadgeRequest(
    string? Name, string? Description, BadgeType? Type, BadgeRarity? Rarity, string? IconKey, int? XpBonus, bool? IsActive, string? Code);

public sealed record AwardBadgeRequest(Guid StudentId);

/// <param name="Awarded">False when the student already held the badge (nothing changed).</param>
public sealed record AwardBadgeResultDto(bool Awarded, int XpAwarded, int TotalXp);

/// <param name="Deleted">True when the badge was removed; false when students hold it and it was only deactivated.</param>
public sealed record DeleteBadgeResultDto(bool Deleted, AdminBadgeDto? Badge);

public sealed record XpRuleDto(XpReason Reason, int Points, int? DailyLimit, bool IsActive, int DefaultPoints, DateTime? UpdatedUtc);

public sealed record UpdateXpRuleRequest(int? Points, int? DailyLimit, bool? IsActive);

public interface IAdminRewardsRepository
{
    Task<RewardsOverviewDto> GetOverviewAsync(DateTime nowUtc, CancellationToken cancellationToken);
    Task<IReadOnlyList<StudentLeaderDto>> GetStudentLeadersAsync(string? trackCode, int top, CancellationToken cancellationToken);
    Task<IReadOnlyList<SquadLeaderDto>> GetSquadLeadersAsync(int top, CancellationToken cancellationToken);
    Task<XpLedgerPageDto> GetLedgerAsync(int page, int pageSize, Guid? studentId, XpReason? reason, CancellationToken cancellationToken);
    Task<IReadOnlyList<AdminBadgeDto>> GetBadgesAsync(Guid? onlyId, CancellationToken cancellationToken);
    Task<Badge?> FindBadgeAsync(Guid id, CancellationToken cancellationToken);
    Task<bool> BadgeCodeTakenAsync(string code, Guid? exceptId, CancellationToken cancellationToken);
    Task<bool> BadgeInUseAsync(Guid badgeId, CancellationToken cancellationToken);
    Task<Student?> FindStudentAsync(Guid id, CancellationToken cancellationToken);
    Task<bool> HasBadgeAsync(Guid studentId, Guid badgeId, CancellationToken cancellationToken);
    Task<bool> HasXpAsync(Guid studentId, XpReason reason, Guid sourceId, CancellationToken cancellationToken);
    Task<IReadOnlyList<XpRule>> GetXpRulesAsync(CancellationToken cancellationToken);
    void Add(object entity);
    void Remove(object entity);
}

internal static class AdminRewardsErrors
{
    public static readonly Error BadgeNotFound = new("BADGE_NOT_FOUND", "This badge does not exist.", ErrorType.NotFound);
    public static readonly Error BadgeCodeTaken = new("BADGE_CODE_TAKEN", "Another badge already uses this code.", ErrorType.Conflict);
    public static readonly Error BadgeInactive = new("BADGE_INACTIVE", "This badge is inactive and cannot be awarded.", ErrorType.Conflict);
    public static readonly Error StudentNotFound = new("STUDENT_NOT_FOUND", "This student does not exist.", ErrorType.NotFound);
    public static readonly Error UnknownReason = new("XP_RULE_NOT_FOUND", "There is no XP rule for this reason.", ErrorType.NotFound);
}

public sealed class BadgeRequestValidator : AbstractValidator<BadgeRequest>
{
    public BadgeRequestValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(Badge.NameMaxLength);
        RuleFor(x => x.Description).MaximumLength(Badge.DescriptionMaxLength);
        RuleFor(x => x.IconKey).MaximumLength(Badge.IconKeyMaxLength);
        RuleFor(x => x.Code).MaximumLength(40).Matches("^[A-Za-z0-9_-]*$").When(x => x.Code is not null);
        RuleFor(x => x.Type).IsInEnum().When(x => x.Type is not null);
        RuleFor(x => x.Rarity).IsInEnum().When(x => x.Rarity is not null);
        RuleFor(x => x.XpBonus).InclusiveBetween(0, 10_000).When(x => x.XpBonus is not null);
    }
}

public sealed class UpdateXpRuleRequestValidator : AbstractValidator<UpdateXpRuleRequest>
{
    public UpdateXpRuleRequestValidator()
    {
        RuleFor(x => x.Points).NotNull().InclusiveBetween(0, 10_000);
        RuleFor(x => x.DailyLimit).InclusiveBetween(1, 1_000).When(x => x.DailyLimit is not null);
    }
}

/// <summary>GET admin/rewards/overview.</summary>
public sealed class GetRewardsOverviewHandler(IAdminRewardsRepository repo, TimeProvider clock)
{
    public async Task<Result<RewardsOverviewDto>> HandleAsync(CancellationToken cancellationToken) =>
        await repo.GetOverviewAsync(clock.GetUtcNow().UtcDateTime, cancellationToken);
}

/// <summary>GET admin/rewards/leaderboard/students and /squads (1 to 100 rows, 10 by default).</summary>
public sealed class GetRewardsLeaderboardHandler(IAdminRewardsRepository repo)
{
    public async Task<Result<IReadOnlyList<StudentLeaderDto>>> StudentsAsync(string? trackCode, int? top, CancellationToken cancellationToken) =>
        (await repo.GetStudentLeadersAsync(
            string.IsNullOrWhiteSpace(trackCode) ? null : trackCode.Trim().ToUpperInvariant(), Math.Clamp(top ?? 10, 1, 100), cancellationToken)).ToList();

    public async Task<Result<IReadOnlyList<SquadLeaderDto>>> SquadsAsync(int? top, CancellationToken cancellationToken) =>
        (await repo.GetSquadLeadersAsync(Math.Clamp(top ?? 10, 1, 100), cancellationToken)).ToList();
}

/// <summary>GET admin/rewards/ledger (newest first, 1 to 100 per page) and its CSV export (up to 10 000 rows).</summary>
public sealed class GetXpLedgerHandler(IAdminRewardsRepository repo)
{
    public const int ExportMax = 10_000;

    public async Task<Result<XpLedgerPageDto>> HandleAsync(int? page, int? pageSize, Guid? studentId, XpReason? reason, CancellationToken cancellationToken) =>
        await repo.GetLedgerAsync(Math.Max(1, page ?? 1), Math.Clamp(pageSize ?? 20, 1, 100), studentId, reason, cancellationToken);

    public async Task<string> CsvAsync(Guid? studentId, XpReason? reason, CancellationToken cancellationToken)
    {
        var rows = await repo.GetLedgerAsync(1, ExportMax, studentId, reason, cancellationToken);
        var csv = new StringBuilder("Time (UTC),Student,Student id,Reason,Points,Source id\r\n");
        foreach (var r in rows.Items)
            csv.Append(r.CreatedUtc.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture)).Append(',')
                .Append(Csv(r.StudentName)).Append(',').Append(r.StudentId).Append(',').Append(r.Reason).Append(',')
                .Append(r.Points.ToString(CultureInfo.InvariantCulture)).Append(',').Append(r.SourceId).Append("\r\n");
        return csv.ToString();
    }

    // Quotes the value and neutralises spreadsheet formulas.
    private static string Csv(string value)
    {
        if (value.Length > 0 && "=+-@\t\r".Contains(value[0])) value = "'" + value;
        return "\"" + value.Replace("\"", "\"\"") + "\"";
    }
}

/// <summary>GET admin/badges: every badge with how many students hold it.</summary>
public sealed class GetAdminBadgesHandler(IAdminRewardsRepository repo)
{
    public async Task<Result<IReadOnlyList<AdminBadgeDto>>> HandleAsync(CancellationToken cancellationToken) =>
        (await repo.GetBadgesAsync(null, cancellationToken)).ToList();
}

/// <summary>POST admin/badges and PUT admin/badges/{id}.</summary>
public sealed class SaveBadgeHandler(IValidator<BadgeRequest> validator, IAdminRewardsRepository repo, IUnitOfWork unitOfWork, TimeProvider clock)
{
    public async Task<Result<AdminBadgeDto>> CreateAsync(BadgeRequest request, CancellationToken cancellationToken)
    {
        if (await validator.ValidateToErrorAsync(request, cancellationToken) is { } invalid) return invalid;
        var code = string.IsNullOrWhiteSpace(request.Code) ? NewCode(request.Name!) : request.Code.Trim().ToUpperInvariant();
        if (await repo.BadgeCodeTakenAsync(code, null, cancellationToken)) return AdminRewardsErrors.BadgeCodeTaken;

        var badge = new Badge
        {
            Code = code,
            Name = request.Name!.Trim(),
            IconKey = string.IsNullOrWhiteSpace(request.IconKey) ? "award" : request.IconKey.Trim(),
            CreatedUtc = clock.GetUtcNow().UtcDateTime,
        };
        Apply(badge, request);
        repo.Add(badge);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return (await repo.GetBadgesAsync(badge.Id, cancellationToken)).Single();
    }

    public async Task<Result<AdminBadgeDto>> UpdateAsync(Guid id, BadgeRequest request, CancellationToken cancellationToken)
    {
        if (await validator.ValidateToErrorAsync(request, cancellationToken) is { } invalid) return invalid;
        var badge = await repo.FindBadgeAsync(id, cancellationToken);
        if (badge is null) return AdminRewardsErrors.BadgeNotFound;
        if (!string.IsNullOrWhiteSpace(request.Code))
        {
            var code = request.Code.Trim().ToUpperInvariant();
            if (await repo.BadgeCodeTakenAsync(code, id, cancellationToken)) return AdminRewardsErrors.BadgeCodeTaken;
            badge.Code = code;
        }

        badge.Name = request.Name!.Trim();
        if (!string.IsNullOrWhiteSpace(request.IconKey)) badge.IconKey = request.IconKey.Trim();
        Apply(badge, request);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return (await repo.GetBadgesAsync(badge.Id, cancellationToken)).Single();
    }

    private static void Apply(Badge badge, BadgeRequest request)
    {
        badge.Description = string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim();
        if (request.Type is { } type) badge.Type = type;
        if (request.Rarity is { } rarity) badge.Rarity = rarity;
        if (request.XpBonus is { } bonus) badge.XpBonus = bonus;
        if (request.IsActive is { } active) badge.IsActive = active;
    }

    private static string NewCode(string name)
    {
        var slug = new string(name.Trim().ToUpperInvariant().Select(c => c is >= 'A' and <= 'Z' or >= '0' and <= '9' ? c : '_').ToArray()).Trim('_');
        if (slug.Length > 30) slug = slug[..30];
        return (slug.Length == 0 ? "BADGE" : slug) + "_" + Guid.NewGuid().ToString("N")[..6].ToUpperInvariant();
    }
}

/// <summary>DELETE admin/badges/{id}: removes a badge nobody holds or uses; otherwise only deactivates it.</summary>
public sealed class DeleteBadgeHandler(IAdminRewardsRepository repo, IUnitOfWork unitOfWork)
{
    public async Task<Result<DeleteBadgeResultDto>> HandleAsync(Guid id, CancellationToken cancellationToken)
    {
        var badge = await repo.FindBadgeAsync(id, cancellationToken);
        if (badge is null) return AdminRewardsErrors.BadgeNotFound;
        if (await repo.BadgeInUseAsync(id, cancellationToken))
        {
            badge.IsActive = false;
            await unitOfWork.SaveChangesAsync(cancellationToken);
            return new DeleteBadgeResultDto(false, (await repo.GetBadgesAsync(id, cancellationToken)).Single());
        }

        repo.Remove(badge);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return new DeleteBadgeResultDto(true, null);
    }
}

/// <summary>
/// POST admin/badges/{id}/award: gives the badge to a student once, with the badge's XP bonus. Awarding it again changes
/// nothing.
/// </summary>
public sealed class AwardBadgeHandler(IAdminRewardsRepository repo, IUnitOfWork unitOfWork, TimeProvider clock)
{
    public async Task<Result<AwardBadgeResultDto>> HandleAsync(Guid badgeId, AwardBadgeRequest request, CancellationToken cancellationToken)
    {
        var badge = await repo.FindBadgeAsync(badgeId, cancellationToken);
        if (badge is null) return AdminRewardsErrors.BadgeNotFound;
        var student = await repo.FindStudentAsync(request.StudentId, cancellationToken);
        if (student is null) return AdminRewardsErrors.StudentNotFound;
        if (await repo.HasBadgeAsync(student.Id, badge.Id, cancellationToken)) return new AwardBadgeResultDto(false, 0, student.TotalXp);
        if (!badge.IsActive) return AdminRewardsErrors.BadgeInactive;

        var now = clock.GetUtcNow().UtcDateTime;
        repo.Add(new StudentBadge(student.Id, badge.Id, now));
        repo.Add(new ActivityEvent(student.Id, student.SchoolId, ActivityType.BadgeEarned, $"Earned the badge {badge.Name}", badge.Id, now));
        var xp = 0;
        if (badge.XpBonus > 0 && !await repo.HasXpAsync(student.Id, XpReason.BadgeBonus, badge.Id, cancellationToken))
        {
            xp = badge.XpBonus;
            repo.Add(student.AwardXp(XpReason.BadgeBonus, badge.Id, xp, now));
        }
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return new AwardBadgeResultDto(true, xp, student.TotalXp);
    }
}

/// <summary>GET admin/xp-rules and PUT admin/xp-rules/{reason}. A reason without a row shows its default.</summary>
public sealed class XpRulesHandler(
    IValidator<UpdateXpRuleRequest> validator, IAdminRewardsRepository repo, IUnitOfWork unitOfWork, IOptions<XpOptions> xp, TimeProvider clock)
{
    public async Task<Result<IReadOnlyList<XpRuleDto>>> ListAsync(CancellationToken cancellationToken)
    {
        var rows = (await repo.GetXpRulesAsync(cancellationToken)).ToDictionary(r => r.Reason);
        return XpDefaults.RuledReasons.Select(reason =>
        {
            var fallback = XpDefaults.For(xp.Value, reason);
            return rows.TryGetValue(reason, out var r)
                ? new XpRuleDto(reason, r.Points, r.DailyLimit, r.IsActive, fallback, r.UpdatedUtc)
                : new XpRuleDto(reason, fallback, XpDefaults.DailyLimitFor(xp.Value, reason), true, fallback, null);
        }).ToList();
    }

    public async Task<Result<XpRuleDto>> UpdateAsync(string reasonText, UpdateXpRuleRequest request, CancellationToken cancellationToken)
    {
        if (!Enum.TryParse<XpReason>(reasonText, true, out var reason) || !XpDefaults.RuledReasons.Contains(reason) || int.TryParse(reasonText, out _))
            return AdminRewardsErrors.UnknownReason;
        if (await validator.ValidateToErrorAsync(request, cancellationToken) is { } invalid) return invalid;

        var rule = (await repo.GetXpRulesAsync(cancellationToken)).FirstOrDefault(r => r.Reason == reason);
        if (rule is null)
        {
            rule = new XpRule { Reason = reason };
            repo.Add(rule);
        }
        rule.Points = request.Points!.Value;
        rule.DailyLimit = request.DailyLimit;
        rule.IsActive = request.IsActive ?? rule.IsActive;
        rule.UpdatedUtc = clock.GetUtcNow().UtcDateTime;
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return new XpRuleDto(reason, rule.Points, rule.DailyLimit, rule.IsActive, XpDefaults.For(xp.Value, reason), rule.UpdatedUtc);
    }
}
