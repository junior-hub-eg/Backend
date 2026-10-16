using JuniorHub.Application.Abstractions;
using JuniorHub.Application.Auth;
using JuniorHub.Application.Auth.Activation;
using JuniorHub.Application.Common;
using JuniorHub.Application.Discovery;
using JuniorHub.Application.Hub;
using JuniorHub.Application.Students;
using JuniorHub.Infrastructure.Auth;
using JuniorHub.Infrastructure.DiscoveryAi;
using JuniorHub.Infrastructure.Email;
using JuniorHub.Infrastructure.Persistence;
using JuniorHub.Infrastructure.Persistence.Repositories;
using JuniorHub.Infrastructure.Security;
using JuniorHub.Infrastructure.Seeding;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace JuniorHub.Infrastructure;

public static class DependencyInjection
{
    public const string ConnectionStringName = "JuniorHub";

    /// <summary>
    /// Registers implementations of the Application layer's interfaces. The connection string is read
    /// when the DbContext is first used, so tools and tests can build the app without a database.
    /// </summary>
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddDbContext<JuniorHubDbContext>(options => options.UseSqlServer(
            configuration.GetConnectionString(ConnectionStringName)
                ?? throw new InvalidOperationException(
                    $"Connection string '{ConnectionStringName}' is missing. Set ConnectionStrings__{ConnectionStringName} or use dotnet user-secrets."),
            sql => sql.MigrationsHistoryTable("__EFMigrationsHistory", JuniorHubDbContext.Schema)));

        services.AddScoped<IUnitOfWork>(sp => sp.GetRequiredService<JuniorHubDbContext>());
        services.AddSingleton<IPasswordHasher, PasswordHasher>();
        services.AddSingleton(TimeProvider.System);

        services.Configure<XpOptions>(configuration.GetSection(XpOptions.SectionName));
        services.Configure<SeedOptions>(configuration.GetSection(SeedOptions.SectionName));
        services.AddScoped<IDemoDataService, DemoDataService>();

        services.AddOptions<JwtOptions>().Bind(configuration.GetSection(JwtOptions.SectionName)).ValidateDataAnnotations().ValidateOnStart();
        services.AddSingleton<ITokenService, JwtTokenService>();
        services.AddScoped<IRefreshTokenStore, RefreshTokenStore>();
        services.AddOptions<OneTimeCodeOptions>().Bind(configuration.GetSection(OneTimeCodeOptions.SectionName)).ValidateDataAnnotations().ValidateOnStart();
        services.AddScoped<IOneTimeCodeStore, OneTimeCodeStore>();
        services.AddSingleton<IEmailSender, DemoEmailSender>();

        services.AddScoped<IUserRepository, UserRepository>();
        services.AddScoped<IStudentRepository, StudentRepository>();
        services.AddScoped<IActivationInviteRepository, ActivationInviteRepository>();
        services.AddScoped<IDiscoveryRepository, DiscoveryRepository>();

        // Track Discovery: the in-process mock until the AI service is ready, then DiscoveryAi__Mode=Http.
        services.Configure<DiscoveryOptions>(configuration.GetSection(DiscoveryOptions.SectionName));
        services.AddOptions<DiscoveryAiOptions>().Bind(configuration.GetSection(DiscoveryAiOptions.SectionName)).ValidateDataAnnotations();
        var ai = configuration.GetSection(DiscoveryAiOptions.SectionName).Get<DiscoveryAiOptions>() ?? new DiscoveryAiOptions();
        if (ai.Mode == DiscoveryAiMode.Http)
        {
            services.AddSingleton<ServiceTokenSigner>();
            services.AddHttpClient<IDiscoveryAiClient, HttpDiscoveryAiClient>(http =>
            {
                http.BaseAddress = new Uri((ai.BaseUrl ?? throw new InvalidOperationException("DiscoveryAi:BaseUrl is not set.")).TrimEnd('/') + "/");
                http.Timeout = Timeout.InfiniteTimeSpan; // each call sets its own timeout
            });
        }
        else
        {
            services.AddSingleton<IDiscoveryAiClient, MockDiscoveryAiClient>();
        }
        services.AddScoped<IHubReader, HubReader>();

        return services;
    }
}
