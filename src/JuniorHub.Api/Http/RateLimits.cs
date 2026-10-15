using System.Threading.RateLimiting;
using JuniorHub.Application.Common;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace JuniorHub.Api.Http;

/// <summary>
/// Limits on the sign-in and sign-up endpoints, per client IP, so passwords, activation codes and email
/// codes cannot be guessed by trying many times. Set in "RateLimiting:AuthPerMinute".
/// </summary>
internal static class RateLimits
{
    public const string Auth = "auth";

    public static IServiceCollection AddAuthRateLimits(this IServiceCollection services, IConfiguration configuration)
    {
        var perMinute = configuration.GetValue("RateLimiting:AuthPerMinute", 30);

        return services.AddRateLimiter(options =>
        {
            options.AddPolicy(Auth, context => RateLimitPartition.GetFixedWindowLimiter(
                context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                _ => new FixedWindowRateLimiterOptions { PermitLimit = perMinute, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));

            options.OnRejected = async (context, cancellationToken) =>
            {
                var error = new Error("TOO_MANY_REQUESTS", "Too many tries. Please wait a minute and try again.", ErrorType.TooManyRequests);
                await error.ToProblem(context.HttpContext).ExecuteResultAsync(new ActionContext { HttpContext = context.HttpContext });
            };
        });
    }
}
