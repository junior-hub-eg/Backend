using JuniorHub.Api.Demo;
using JuniorHub.Application.Abstractions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace JuniorHub.Api.Controllers;

/// <summary>Presenter operations (JH-SRS §4.10). Demo mode and the X-Demo-Key header only.</summary>
[ApiController]
[Route("api/v1/demo")]
[AllowAnonymous]
[DemoOnly]
public sealed class DemoController : ControllerBase
{
    /// <summary>FR-DEMO-02: delete everything created during the demo and reload the seed, before a rehearsal.</summary>
    [HttpPost("reset")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Reset([FromServices] IDemoDataService demoData, CancellationToken cancellationToken)
    {
        await demoData.ResetAsync(cancellationToken);
        return NoContent();
    }
}
