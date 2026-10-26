using JuniorHub.Api.Http;
using JuniorHub.Application.Reports;
using JuniorHub.Infrastructure.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace JuniorHub.Api.Controllers;

/// <summary>
/// The signed-in admin's, mentor's or teacher's report by email (26 Oct 2026): the schedule, and a button to get it now.
/// Students get 403.
/// </summary>
[ApiController]
[Route("api/v1/me/report-schedule")]
[Authorize(Roles = "Admin,Mentor,Teacher")]
[AllowWithoutTrack]
public sealed class ReportScheduleController : ControllerBase
{
    /// <summary>The schedule, or the defaults (off, weekly on Sunday) when none is saved; nextSendUtc is null when off.</summary>
    [HttpGet]
    [ProducesResponseType<ReportScheduleDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Get([FromServices] GetReportScheduleHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(UserId, SiteLanguage, cancellationToken)).ToActionResult(this);

    /// <summary>Saves the schedule: frequency Weekly or Monthly, dayOfWeek 0 (Sunday) to 6, dayOfMonth 1 to 28, language en or ar.</summary>
    [HttpPut]
    [ProducesResponseType<ReportScheduleDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Update(
        [FromBody] UpdateReportScheduleRequest request, [FromServices] UpdateReportScheduleHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(UserId, request, SiteLanguage, cancellationToken)).ToActionResult(this);

    /// <summary>Emails the report of the last period now; at most once every 10 minutes (429 REPORT_SENT_RECENTLY).</summary>
    [HttpPost("send-now")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status429TooManyRequests)]
    public async Task<IActionResult> SendNow([FromServices] SendReportNowHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(UserId, SiteLanguage, cancellationToken)).ToNoContent(this);

    private Guid UserId => Guid.Parse(User.FindFirst(JwtClaims.Subject)!.Value);

    /// <summary>The site's language as the browser sends it ("ar" when Arabic comes first), for the defaults.</summary>
    private string? SiteLanguage =>
        Request.Headers.AcceptLanguage.ToString().TrimStart().StartsWith("ar", StringComparison.OrdinalIgnoreCase) ? "ar" : null;
}
