using JuniorHub.Api.Http;
using JuniorHub.Application.Hub;
using JuniorHub.Application.Students;
using Microsoft.AspNetCore.Mvc;

namespace JuniorHub.Api.Controllers;

/// <summary>Endpoints about the signed-in student. They need the Student role (the fallback policy).</summary>
[ApiController]
[Route("api/v1")]
public sealed class StudentController : ControllerBase
{
    /// <summary>The current student's profile.</summary>
    [HttpGet("me")]
    [ProducesResponseType<MeResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Me([FromServices] GetMeHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(cancellationToken)).ToActionResult(this);

    /// <summary>The services hub: XP, streak, the four services and "This week at school" (US-04, US-06).</summary>
    [HttpGet("hub")]
    [ProducesResponseType<HubResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Hub([FromServices] GetHubHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(cancellationToken)).ToActionResult(this);
}
