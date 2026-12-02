using JuniorHub.Api.Http;
using JuniorHub.Application.Interns;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace JuniorHub.Api.Controllers;

/// <summary>
/// A student's public portfolio (phase E, 3 Dec 2026), for anyone with its secret link: no sign-in. Only when the student
/// turned it on; never the school, class or e-mail. Rate limited by address so links cannot be guessed.
/// </summary>
[ApiController]
[AllowAnonymous]
[Route("api/v1/portfolio")]
[EnableRateLimiting(RateLimits.Auth)]
public sealed class PortfolioController : ControllerBase
{
    [HttpGet("{slug}")]
    [ProducesResponseType<PortfolioDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Get(string slug, [FromServices] PublicPortfolioHandler handler, CancellationToken cancellationToken)
    {
        Response.Headers["X-Robots-Tag"] = "noindex, nofollow";
        return (await handler.GetAsync(slug, cancellationToken)).ToActionResult(this);
    }
}
