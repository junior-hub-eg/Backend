using JuniorHub.Domain.Enums;
using JuniorHub.Infrastructure.Persistence;
using JuniorHub.Infrastructure.Seeding;
using Microsoft.EntityFrameworkCore;

namespace JuniorHub.Tests.Infrastructure;

/// <summary>The admin account comes from Seed:Admin on the server; there is no admin sign-up.</summary>
public sealed class AdminAccountTests
{
    private static readonly DateTime Now = new(2026, 10, 23, 9, 0, 0, DateTimeKind.Utc);

    private static JuniorHubDbContext NewDb() =>
        new(new DbContextOptionsBuilder<JuniorHubDbContext>().UseInMemoryDatabase($"admin-{Guid.NewGuid()}").Options);

    private static string Hash(string password) => $"hash:{password}";

    [Fact]
    public async Task The_admin_is_created_from_the_settings()
    {
        await using var db = NewDb();

        var added = await AdminAccount.EnsureAsync(db, new SeedAdmin { Email = " Admin@JuniorHub.Test ", FullName = "Hub Admin", Password = "Admin-pass-1!" }, Hash, Now, default);

        Assert.True(added);
        var admin = Assert.Single(await db.Users.ToListAsync());
        Assert.Equal("admin@juniorhub.test", admin.Email);
        Assert.Equal(UserRole.Admin, admin.Role);
        Assert.Equal(UserStatus.Active, admin.Status);
        Assert.Equal("hash:Admin-pass-1!", admin.PasswordHash);
        Assert.Equal("Hub Admin", admin.FullName);
    }

    [Fact]
    public async Task Nothing_is_created_without_an_email_or_a_password()
    {
        await using var db = NewDb();

        Assert.False(await AdminAccount.EnsureAsync(db, null, Hash, Now, default));
        Assert.False(await AdminAccount.EnsureAsync(db, new SeedAdmin { Email = "admin@juniorhub.test" }, Hash, Now, default));
        Assert.False(await AdminAccount.EnsureAsync(db, new SeedAdmin { Password = "Admin-pass-1!" }, Hash, Now, default));

        Assert.Empty(await db.Users.ToListAsync());
    }

    [Fact]
    public async Task Running_it_again_keeps_the_existing_admin()
    {
        await using var db = NewDb();
        var settings = new SeedAdmin { Email = "admin@juniorhub.test", Password = "Admin-pass-1!" };
        await AdminAccount.EnsureAsync(db, settings, Hash, Now, default);

        var again = await AdminAccount.EnsureAsync(db, settings with { Password = "Another-pass-2!" }, Hash, Now, default);

        Assert.False(again);
        var admin = Assert.Single(await db.Users.ToListAsync());
        Assert.Equal("hash:Admin-pass-1!", admin.PasswordHash);
        Assert.Equal("Admin", admin.FullName); // the default name
    }
}
