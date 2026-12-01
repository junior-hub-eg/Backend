using JuniorHub.Api.Http;
using JuniorHub.Application.Auth;
using JuniorHub.Application.Auth.Activation;
using JuniorHub.Application.Auth.PasswordReset;
using JuniorHub.Application.Auth.Registration;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace JuniorHub.Api.Controllers;

[ApiController]
[Route("api/v1/auth")]
[AllowAnonymous]
[EnableRateLimiting(RateLimits.Auth)]
public sealed class AuthController : ControllerBase
{
    /// <summary>
    /// Log in with email and password (US-01). With rememberMe, also sets the refresh cookie (US-02). The admin is not signed in
    /// here; they use admin/login.
    /// </summary>
    [HttpPost("login")]
    [ProducesResponseType<AuthResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Login(LoginRequest request, [FromServices] LoginHandler handler, CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(request, cancellationToken);
        if (!result.IsSuccess) return result.Error!.ToProblem(HttpContext);

        if (result.Value!.RefreshToken is { } refreshToken) RefreshCookie.Write(Response, refreshToken);
        return Ok(result.Value.Response);
    }

    /// <summary>What the sign-up page offers (23 Oct 2026): tracks for mentors; schools, subjects and grades for teachers.</summary>
    [HttpGet("signup-options")]
    [DisableRateLimiting]
    [ProducesResponseType<JuniorHub.Application.Auth.Registration.SignupOptionsDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> SignupOptions(
        [FromServices] JuniorHub.Application.Auth.Registration.GetSignupOptionsHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(cancellationToken)).ToActionResult(this);

    /// <summary>The admin login page (23 Oct 2026): only the admin account can sign in here.</summary>
    [HttpPost("admin/login")]
    [ProducesResponseType<AuthResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> AdminLogin(LoginRequest request, [FromServices] LoginHandler handler, CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(request, cancellationToken, adminOnly: true);
        if (!result.IsSuccess) return result.Error!.ToProblem(HttpContext);

        if (result.Value!.RefreshToken is { } refreshToken) RefreshCookie.Write(Response, refreshToken);
        return Ok(result.Value.Response);
    }

    /// <summary>
    /// A new access token from the refresh cookie. The cookie is replaced each time. Not limited per IP: the cookie is a long
    /// random secret that cannot be guessed, and every signed-in student of a school renews through the school's one IP.
    /// </summary>
    [HttpPost("refresh")]
    [DisableRateLimiting]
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

    // School activation: code or link, confirm details, create login ------------------------------

    /// <summary>Steps 1–2: check the activation code or link and return the student's details from the school.</summary>
    [HttpPost("activation/check")]
    [ProducesResponseType<ActivationDetailsResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> CheckActivation(
        CheckActivationRequest request, [FromServices] CheckActivationHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(request, cancellationToken)).ToActionResult(this);

    /// <summary>Step 3: choose a password. The account is then active and the student signs in.</summary>
    [HttpPost("activation/complete")]
    [ProducesResponseType<ActivationCompletedResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> CompleteActivation(
        CompleteActivationRequest request, [FromServices] CompleteActivationHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(request, cancellationToken)).ToActionResult(this);

    // Self sign-up ----------------------------------------------------------------------------------

    /// <summary>Create an independent student account and email a 6-digit code.</summary>
    [HttpPost("register")]
    [ProducesResponseType<CodeSentResponse>(StatusCodes.Status202Accepted)]
    public async Task<IActionResult> Register(
        RegisterRequest request, [FromServices] RegisterHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(request, cancellationToken)).ToAcceptedResult(this);

    /// <summary>Confirm the email code; the account is then active and the student signs in.</summary>
    [HttpPost("register/confirm")]
    [ProducesResponseType<CodeSentResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> ConfirmEmail(
        ConfirmEmailRequest request, [FromServices] ConfirmEmailHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(request, cancellationToken)).ToActionResult(this);

    /// <summary>Send the code again (sign-up or password reset). The same answer for unknown emails.</summary>
    [HttpPost("codes/resend")]
    [ProducesResponseType<CodeSentResponse>(StatusCodes.Status202Accepted)]
    public async Task<IActionResult> ResendCode(
        ResendCodeRequest request, [FromServices] ResendCodeHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(request, cancellationToken)).ToAcceptedResult(this);

    // Forgot password -------------------------------------------------------------------------------

    /// <summary>Email a reset code. The same answer for unknown emails.</summary>
    [HttpPost("password/forgot")]
    [ProducesResponseType<CodeSentResponse>(StatusCodes.Status202Accepted)]
    public async Task<IActionResult> ForgotPassword(
        ForgotPasswordRequest request, [FromServices] ForgotPasswordHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(request, cancellationToken)).ToAcceptedResult(this);

    /// <summary>Check the reset code; returns a short-lived token for the new password.</summary>
    [HttpPost("password/verify-code")]
    [ProducesResponseType<ResetTicketResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> VerifyResetCode(
        VerifyResetCodeRequest request, [FromServices] VerifyResetCodeHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(request, cancellationToken)).ToActionResult(this);

    /// <summary>Set the new password. Every session of the account is signed out.</summary>
    [HttpPost("password/reset")]
    [ProducesResponseType<CodeSentResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> ResetPassword(
        ResetPasswordRequest request, [FromServices] ResetPasswordHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(request, cancellationToken)).ToActionResult(this);

    /// <summary>Log out (US-03): revokes the refresh token and clears the cookie.</summary>
    [HttpPost("logout")]
    [DisableRateLimiting]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Logout([FromServices] LogoutHandler handler, CancellationToken cancellationToken)
    {
        await handler.HandleAsync(RefreshCookie.Read(Request), cancellationToken);
        RefreshCookie.Delete(Response);
        return NoContent();
    }
}
