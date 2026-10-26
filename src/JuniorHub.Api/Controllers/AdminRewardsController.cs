using System.Text;
using JuniorHub.Api.Http;
using JuniorHub.Application.Admin;
using JuniorHub.Domain.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace JuniorHub.Api.Controllers;

/// <summary>
/// Rewards &amp; gamification managed by the admin (26 Oct 2026): the overview, leaderboards, the XP ledger, badges and the
/// XP rulebook. Only the Admin account.
/// </summary>
[ApiController]
[Route("api/v1/admin")]
[Authorize(Roles = "Admin")]
[AllowWithoutTrack]
public sealed class AdminRewardsController : ControllerBase
{
    [HttpGet("rewards/overview")]
    [ProducesResponseType<RewardsOverviewDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Overview([FromServices] GetRewardsOverviewHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(cancellationToken)).ToActionResult(this);

    /// <summary>Students by total XP, optionally only those learning a track (trackCode); top 1 to 100, 10 by default.</summary>
    [HttpGet("rewards/leaderboard/students")]
    [ProducesResponseType<IReadOnlyList<StudentLeaderDto>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> StudentLeaders(
        [FromQuery] string? trackCode, [FromQuery] int? top, [FromServices] GetRewardsLeaderboardHandler handler, CancellationToken cancellationToken) =>
        (await handler.StudentsAsync(trackCode, top, cancellationToken)).ToActionResult(this);

    /// <summary>Squads by the total XP of their current members.</summary>
    [HttpGet("rewards/leaderboard/squads")]
    [ProducesResponseType<IReadOnlyList<SquadLeaderDto>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> SquadLeaders([FromQuery] int? top, [FromServices] GetRewardsLeaderboardHandler handler, CancellationToken cancellationToken) =>
        (await handler.SquadsAsync(top, cancellationToken)).ToActionResult(this);

    /// <summary>XP awards, newest first.</summary>
    [HttpGet("rewards/ledger")]
    [ProducesResponseType<XpLedgerPageDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Ledger(
        [FromQuery] int? page, [FromQuery] int? pageSize, [FromQuery] Guid? studentId, [FromQuery] XpReason? reason,
        [FromServices] GetXpLedgerHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(page, pageSize, studentId, reason, cancellationToken)).ToActionResult(this);

    /// <summary>The ledger as a CSV file (newest first, up to 10 000 rows).</summary>
    [HttpGet("rewards/ledger/export")]
    [Produces("text/csv")]
    public async Task<IActionResult> ExportLedger(
        [FromQuery] Guid? studentId, [FromQuery] XpReason? reason, [FromServices] GetXpLedgerHandler handler, CancellationToken cancellationToken)
    {
        var csv = await handler.CsvAsync(studentId, reason, cancellationToken);
        return File(Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(csv)).ToArray(), "text/csv; charset=utf-8",
            $"xp-ledger-{DateTime.UtcNow:yyyyMMdd-HHmm}.csv");
    }

    [HttpGet("badges")]
    [ProducesResponseType<IReadOnlyList<AdminBadgeDto>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Badges([FromServices] GetAdminBadgesHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(cancellationToken)).ToActionResult(this);

    [HttpPost("badges")]
    [ProducesResponseType<AdminBadgeDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> CreateBadge([FromBody] BadgeRequest request, [FromServices] SaveBadgeHandler handler, CancellationToken cancellationToken) =>
        (await handler.CreateAsync(request, cancellationToken)).ToActionResult(this);

    /// <summary>Edits a badge; isActive false deactivates it (students keep it, nobody earns it any more).</summary>
    [HttpPut("badges/{id:guid}")]
    [ProducesResponseType<AdminBadgeDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> UpdateBadge(
        Guid id, [FromBody] BadgeRequest request, [FromServices] SaveBadgeHandler handler, CancellationToken cancellationToken) =>
        (await handler.UpdateAsync(id, request, cancellationToken)).ToActionResult(this);

    /// <summary>Deletes a badge nobody holds; a badge students hold is only deactivated.</summary>
    [HttpDelete("badges/{id:guid}")]
    [ProducesResponseType<DeleteBadgeResultDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> DeleteBadge(Guid id, [FromServices] DeleteBadgeHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(id, cancellationToken)).ToActionResult(this);

    /// <summary>Gives the badge (and its XP bonus) to a student; again changes nothing.</summary>
    [HttpPost("badges/{id:guid}/award")]
    [ProducesResponseType<AwardBadgeResultDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> AwardBadge(
        Guid id, [FromBody] AwardBadgeRequest request, [FromServices] AwardBadgeHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(id, request, cancellationToken)).ToActionResult(this);

    [HttpGet("xp-rules")]
    [ProducesResponseType<IReadOnlyList<XpRuleDto>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> XpRules([FromServices] XpRulesHandler handler, CancellationToken cancellationToken) =>
        (await handler.ListAsync(cancellationToken)).ToActionResult(this);

    [HttpPut("xp-rules/{reason}")]
    [ProducesResponseType<XpRuleDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> UpdateXpRule(
        string reason, [FromBody] UpdateXpRuleRequest request, [FromServices] XpRulesHandler handler, CancellationToken cancellationToken) =>
        (await handler.UpdateAsync(reason, request, cancellationToken)).ToActionResult(this);
}
