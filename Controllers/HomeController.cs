using Microsoft.AspNetCore.Mvc;

namespace JuniorHub.Api.Controllers;

[ApiController]
public sealed class HomeController : ControllerBase
{
    [HttpGet("/")]
    public IActionResult Get() => Ok(new
    {
        name = "Junior Hub API", version = "1.0", docs = "/swagger",
        routes = new[] { "POST /api/auth/login", "GET /api/auth/me", "GET /api/tracks", "GET /api/mentors", "GET /api/squads/current", "GET /api/jobs", "GET /api/dashboard" }
    });
}
