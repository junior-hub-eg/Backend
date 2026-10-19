using System.Security.Cryptography;
using System.Text;
using JuniorHub.Application.Abstractions;
using JuniorHub.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace JuniorHub.Infrastructure.Auth;

internal sealed class OneTimeCodeStore(JuniorHubDbContext db, IOptions<OneTimeCodeOptions> options) : IOneTimeCodeStore
{
    private OneTimeCodeOptions Settings => options.Value;

    public async Task<string?> IssueCodeAsync(Guid userId, OneTimeCodePurpose purpose, DateTime nowUtc, CancellationToken cancellationToken)
    {
        var kind = KindOf(purpose);
        var open = await db.OneTimeCodes
            .Where(c => c.UserId == userId && c.Kind == kind && c.ConsumedUtc == null)
            .ToListAsync(cancellationToken);

        if (open.Any(c => c.CreatedUtc > nowUtc.AddSeconds(-Settings.ResendCooldownSeconds))) return null;

        // A new code replaces the old ones.
        foreach (var old in open) old.ConsumedUtc = nowUtc;

        var code = string.IsNullOrEmpty(Settings.DemoCode) ? RandomNumberGenerator.GetInt32(0, 1_000_000).ToString("D6") : Settings.DemoCode;
        db.OneTimeCodes.Add(new StoredOneTimeCode
        {
            UserId = userId,
            Kind = kind,
            SecretHash = HashCode(userId, code),
            CreatedUtc = nowUtc,
            ExpiresUtc = nowUtc.AddMinutes(Settings.CodeMinutes),
        });
        return code;
    }

    public async Task<OneTimeCodeCheck> CheckCodeAsync(
        Guid userId, OneTimeCodePurpose purpose, string code, DateTime nowUtc, CancellationToken cancellationToken)
    {
        var kind = KindOf(purpose);
        var current = await db.OneTimeCodes
            .Where(c => c.UserId == userId && c.Kind == kind && c.ConsumedUtc == null)
            .OrderByDescending(c => c.CreatedUtc)
            .FirstOrDefaultAsync(cancellationToken);

        if (current is null) return OneTimeCodeCheck.Invalid;
        if (current.ExpiresUtc <= nowUtc) return OneTimeCodeCheck.Expired;
        if (current.FailedAttempts >= Settings.MaxAttempts) return OneTimeCodeCheck.TooManyAttempts;

        var entered = code.Trim();
        var isBackup = purpose == OneTimeCodePurpose.EmailConfirmation
                       && !string.IsNullOrEmpty(Settings.SignupBackupCode)
                       && CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(entered), Encoding.ASCII.GetBytes(Settings.SignupBackupCode));
        if (isBackup || CryptographicOperations.FixedTimeEquals(
                Encoding.ASCII.GetBytes(current.SecretHash), Encoding.ASCII.GetBytes(HashCode(userId, entered))))
        {
            current.ConsumedUtc = nowUtc;
            return OneTimeCodeCheck.Valid;
        }

        current.FailedAttempts++;
        return current.FailedAttempts >= Settings.MaxAttempts ? OneTimeCodeCheck.TooManyAttempts : OneTimeCodeCheck.Invalid;
    }

    public string IssueResetTicket(Guid userId, DateTime nowUtc)
    {
        var ticket = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)).Replace('+', '-').Replace('/', '_').TrimEnd('=');
        db.OneTimeCodes.Add(new StoredOneTimeCode
        {
            UserId = userId,
            Kind = OneTimeCodeKind.ResetTicket,
            SecretHash = Hash(ticket),
            CreatedUtc = nowUtc,
            ExpiresUtc = nowUtc.AddMinutes(Settings.ResetTicketMinutes),
        });
        return ticket;
    }

    public async Task<Guid?> UseResetTicketAsync(string ticket, DateTime nowUtc, CancellationToken cancellationToken)
    {
        var hash = Hash(ticket);
        var stored = await db.OneTimeCodes.SingleOrDefaultAsync(
            c => c.Kind == OneTimeCodeKind.ResetTicket && c.SecretHash == hash, cancellationToken);
        if (stored is null || stored.ConsumedUtc is not null || stored.ExpiresUtc <= nowUtc) return null;

        stored.ConsumedUtc = nowUtc;
        return stored.UserId;
    }

    private static OneTimeCodeKind KindOf(OneTimeCodePurpose purpose) => purpose switch
    {
        OneTimeCodePurpose.EmailConfirmation => OneTimeCodeKind.EmailConfirmation,
        OneTimeCodePurpose.PasswordReset => OneTimeCodeKind.PasswordReset,
        _ => throw new ArgumentOutOfRangeException(nameof(purpose)),
    };

    // Codes are short, so the user id is mixed in: the same code for two users gives two different hashes.
    private static string HashCode(Guid userId, string code) => Hash($"{userId:N}:{code}");

    private static string Hash(string value) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value)));
}
