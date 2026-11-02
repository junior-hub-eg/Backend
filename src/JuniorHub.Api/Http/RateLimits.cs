using System.Threading.RateLimiting;
using JuniorHub.Application.Common;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace JuniorHub.Api.Http;

/// <summary>
/// Limits on the sign-in and sign-up endpoints, per client IP, so passwords, activation codes and email
/// codes cannot be guessed by trying many times. Set in "RateLimiting:AuthPerMinute". A school's students all come from
/// one IP and sign in together at the start of a class, so the limit is high (2 Nov 2026); one account is protected by
/// its own lockout after wrong passwords, and each email code by its own tries. Refreshing the session is not limited.
/// The assistant is limited per signed-in session ("RateLimiting:AssistantPerMinute"), not per IP, because a whole
/// school class shares one IP.
/// </summary>
internal static class RateLimits
{
    public const string Auth = "auth";
    public const string Assistant = "assistant";

    public static IServiceCollection AddAuthRateLimits(this IServiceCollection services, IConfiguration configuration)
    {
        var perMinute = configuration.GetValue("RateLimiting:AuthPerMinute", 150);
        var assistantPerMinute = configuration.GetValue("RateLimiting:AssistantPerMinute", 20);

        return services.AddRateLimiter(options =>
        {
            options.AddPolicy(Auth, context => RateLimitPartition.GetFixedWindowLimiter(
                context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                _ => new FixedWindowRateLimiterOptions { PermitLimit = perMinute, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));

            // The limiter runs before authentication, so the session is told apart by its access token. A request
            // without a token is rejected by authorization anyway.
            options.AddPolicy(Assistant, context => RateLimitPartition.GetFixedWindowLimiter(
                context.Request.Headers.Authorization.ToString() is { Length: > 0 } token ? token : "anonymous",
                _ => new FixedWindowRateLimiterOptions { PermitLimit = assistantPerMinute, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));

            options.OnRejected = async (context, cancellationToken) =>
            {
                var error = new Error("TOO_MANY_REQUESTS", "Too many tries. Please wait a minute and try again.", ErrorType.TooManyRequests);
                await error.ToProblem(context.HttpContext).ExecuteResultAsync(new ActionContext { HttpContext = context.HttpContext });
            };
        });
    }
}
