using JuniorHub.Api.Http;
using JuniorHub.Application.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace JuniorHub.Api.Controllers;

[ApiController]
[Route("api/v1/auth")]
[AllowAnonymous]
public sealed class AuthController : ControllerBase
{
    /// <summary>Log in with email and password (US-01). With rememberMe, also sets the refresh cookie (US-02).</summary>
    [HttpPost("login")]
    [ProducesResponseType<AuthResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Login(LoginRequest request, [FromServices] LoginHandler handler, CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(request, cancellationToken);
        if (!result.IsSuccess) return result.Error!.ToProblem(HttpContext);

        if (result.Value!.RefreshToken is { } refreshToken) RefreshCookie.Write(Response, refreshToken);
        return Ok(result.Value.Response);
    }

    /// <summary>A new access token from the refresh cookie. The cookie is replaced each time.</summary>
    [HttpPost("refresh")]
    [ProducesResponseType<AuthResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Refresh([FromServices] RefreshHandler handler, CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(RefreshCookie.Read(Request), cancellationToken);
        if (!result.IsSuccess)
        {
            RefreshCookie.Delete(Response);
            return result.Error!.ToProblem(HttpContext);
        }

        RefreshCookie.Write(Response, result.Value!.RefreshToken!);
        return Ok(result.Value.Response);
    }

    /// <summary>Log out (US-03): revokes the refresh token and clears the cookie.</summary>
    [HttpPost("logout")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Logout([FromServices] LogoutHandler handler, CancellationToken cancellationToken)
    {
        await handler.HandleAsync(RefreshCookie.Read(Request), cancellationToken);
        RefreshCookie.Delete(Response);
        return NoContent();
    }
}
