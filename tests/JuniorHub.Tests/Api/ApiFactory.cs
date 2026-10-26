using JuniorHub.Application.Abstractions;
using JuniorHub.Application.Common;
using JuniorHub.Infrastructure.Persistence;
using JuniorHub.Infrastructure.Seeding;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;

namespace JuniorHub.Tests.Api;

/// <summary>
/// The real API in memory, with an in-memory database loaded with the full demo seed.
/// Each factory has its own database, so tests in different classes do not share state.
/// </summary>
public class ApiFactory : WebApplicationFactory<Program>
{
    public const string Password = "Demo-password-1!";
    public const string DemoEmail = "mohammed.yasser@juniorhub.demo";
    public const string DemoCode = "123456";
    public const string AdminEmail = "admin@juniorhub.test";
    public const string AdminPassword = "Admin-password-1!";

    /// <summary>High by default so tests are not slowed by the limit; <see cref="LowRateLimitApiFactory"/> tests it.</summary>
    protected virtual int AuthPerMinute => 10_000;

    /// <summary>Extra settings for a test class, applied after the defaults.</summary>
    protected virtual void ConfigureTestServices(IServiceCollection services) { }

    protected virtual IEnumerable<KeyValuePair<string, string>> ExtraSettings => [];

    private readonly string _databaseName = $"jh-tests-{Guid.NewGuid()}";

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        // "Testing", not Development, so the developer's user-secrets (real database) are never loaded.
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:JuniorHub", "Server=unused;Database=unused");
        builder.UseSetting("Jwt:SigningKey", "test-signing-key-that-is-long-enough-1234567890");
        builder.UseSetting("OneTimeCodes:DemoCode", DemoCode);
        builder.UseSetting("RateLimiting:AuthPerMinute", AuthPerMinute.ToString());
        builder.UseSetting("Seed:Admin:Email", AdminEmail);
        builder.UseSetting("Seed:Admin:Password", AdminPassword);
        builder.UseSetting("Seed:Admin:FullName", "Hub Admin");
        foreach (var (key, value) in ExtraSettings) builder.UseSetting(key, value);

        builder.ConfigureServices(services =>
        {
            services.RemoveAll<DbContextOptions<JuniorHubDbContext>>();
            services.RemoveAll(typeof(IDbContextOptionsConfiguration<JuniorHubDbContext>));
            services.AddDbContext<JuniorHubDbContext>(o => o.UseInMemoryDatabase(_databaseName));
            // Live tests wait for "Ready" before acting (see LiveReady).
            services.Configure<HubOptions>(o => o.AddFilter(new ReadyHubFilter()));
            ConfigureTestServices(services);
        });
    }

    protected override IHost CreateHost(IHostBuilder builder)
    {
        var host = base.CreateHost(builder);

        using var scope = host.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<JuniorHubDbContext>();
        var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher>();
        var seed = DemoSeedBuilder.Build(SeedContent.Load(), new XpOptions(), hasher.Hash(Password), DateTime.UtcNow);
        db.AddRange(seed.All());
        db.SaveChanges();
        ChatHistoryImport.EnsureAsync(db).GetAwaiter().GetResult();
        scope.ServiceProvider.GetRequiredService<IDemoDataService>().EnsureAdminAsync().GetAwaiter().GetResult();

        return host;
    }

    public HttpClient CreateApiClient() =>
        CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost"), HandleCookies = false });
}

public sealed class LowRateLimitApiFactory : ApiFactory
{
    protected override int AuthPerMinute => 3;
}
