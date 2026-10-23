using JuniorHub.Api.Http;
using JuniorHub.Application.Platform;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace JuniorHub.Api.Controllers;

/// <summary>Public facts about the site (23 Oct 2026): its name, support email, and whether it is open.</summary>
[ApiController]
[Route("api/v1/platform")]
[AllowAnonymous]
[AllowWithoutTrack]
public sealed class PlatformController : ControllerBase
{
    [HttpGet("status")]
    [ProducesResponseType<PlatformStatusDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Status([FromServices] GetPlatformStatusHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(cancellationToken)).ToActionResult(this);
}
