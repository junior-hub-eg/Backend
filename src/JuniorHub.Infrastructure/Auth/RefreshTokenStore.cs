using System.Security.Cryptography;
using System.Text;
using JuniorHub.Application.Abstractions;
using JuniorHub.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace JuniorHub.Infrastructure.Auth;

internal sealed class RefreshTokenStore(JuniorHubDbContext db, IOptions<JwtOptions> options) : IRefreshTokenStore
{
    public RefreshToken Issue(Guid userId, DateTime nowUtc)
    {
        var token = Convert.ToBase64String(RandomNumberGenerator.GetBytes(48))
            .Replace('+', '-').Replace('/', '_').TrimEnd('=');
        var expires = nowUtc.AddDays(options.Value.RefreshTokenDays);

        db.RefreshTokens.Add(new StoredRefreshToken
        {
            UserId = userId,
            TokenHash = Hash(token),
            CreatedUtc = nowUtc,
            ExpiresUtc = expires,
        });
        return new RefreshToken(token, expires);
    }

    public async Task<Guid?> UseAsync(string token, DateTime nowUtc, CancellationToken cancellationToken)
    {
        var stored = await FindAsync(token, cancellationToken);
        if (stored is null || !stored.IsActive(nowUtc)) return null;

        stored.RevokedUtc = nowUtc;
        return stored.UserId;
    }

    public async Task RevokeAsync(string token, DateTime nowUtc, CancellationToken cancellationToken)
    {
        if (await FindAsync(token, cancellationToken) is { RevokedUtc: null } stored) stored.RevokedUtc = nowUtc;
    }

    public async Task RevokeAllAsync(Guid userId, DateTime nowUtc, CancellationToken cancellationToken)
    {
        var active = await db.RefreshTokens.Where(t => t.UserId == userId && t.RevokedUtc == null).ToListAsync(cancellationToken);
        foreach (var token in active) token.RevokedUtc = nowUtc;
    }

    private Task<StoredRefreshToken?> FindAsync(string token, CancellationToken cancellationToken)
    {
        var hash = Hash(token);
        return db.RefreshTokens.SingleOrDefaultAsync(t => t.TokenHash == hash, cancellationToken);
    }

    private static string Hash(string token) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));
}
