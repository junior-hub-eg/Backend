using JuniorHub.Domain.People;
using JuniorHub.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace JuniorHub.Infrastructure.Seeding;

/// <summary>The admin login (Seed:Admin). The password is never committed: it lives in the server settings or user-secrets.</summary>
public sealed record SeedAdmin
{
    public string? Email { get; init; }
    public string? FullName { get; init; }
    public string? Password { get; init; }
}

/// <summary>
/// Creates the admin account (23 Oct 2026). Nobody can sign up as an admin: the only admin is the one in the settings.
/// An existing account with the same email is left as it is, so running it again changes nothing.
/// </summary>
internal static class AdminAccount
{
    public const string DefaultFullName = "Admin";

    public static async Task<bool> EnsureAsync(
        JuniorHubDbContext db, SeedAdmin? admin, Func<string, string> hash, DateTime nowUtc, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(admin?.Email) || string.IsNullOrWhiteSpace(admin.Password)) return false;

        var email = User.NormalizeEmail(admin.Email);
        if (await db.Users.AnyAsync(u => u.Email == email, cancellationToken)) return false;

        var fullName = string.IsNullOrWhiteSpace(admin.FullName) ? DefaultFullName : admin.FullName;
        db.Users.Add(User.CreateAdmin(SeedIds.For("admin", email), email, hash(admin.Password), fullName, nowUtc));
        await db.SaveChangesAsync(cancellationToken);
        return true;
    }
}
