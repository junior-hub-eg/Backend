using JuniorHub.Application.Abstractions;
using JuniorHub.Application.Admin.Security;
using JuniorHub.Domain.People;
using JuniorHub.Domain.Platform;
using JuniorHub.Infrastructure.Persistence;
using JuniorHub.Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace JuniorHub.Infrastructure.Auth;

/// <summary>Writes each sign-in attempt. A failure is logged and never stops the sign-in.</summary>
internal sealed class LoginAttemptLog(JuniorHubDbContext db, TimeProvider clock, ILogger<LoginAttemptLog> logger, IRequestInfo? requestInfo = null)
    : ILoginAttemptLog
{
    public async Task RecordAsync(string email, User? user, bool succeeded, string? failureReason, bool adminLogin, CancellationToken cancellationToken)
    {
        if (succeeded && user is not null && requestInfo is not null)
            requestInfo.SignedIn = new SignedInActor(user.Id, user.FullName, user.Role.ToString());

        var attempt = new LoginAttempt
        {
            Email = AdminSecurityRepository.Clip(email.ToLowerInvariant(), 256) ?? "",
            UserId = user?.Id,
            Role = user?.Role.ToString(),
            Succeeded = succeeded,
            FailureReason = AdminSecurityRepository.Clip(failureReason, 60),
            AdminLogin = adminLogin,
            Ip = AdminSecurityRepository.Clip(requestInfo?.Ip, 64),
            UserAgent = AdminSecurityRepository.Clip(requestInfo?.UserAgent, 400),
            CreatedUtc = clock.GetUtcNow().UtcDateTime,
        };
        try
        {
            db.LoginAttempts.Add(attempt);
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (Exception exception)
        {
            db.Entry(attempt).State = EntityState.Detached;
            logger.LogWarning(exception, "Could not record a sign-in attempt.");
        }
    }
}
