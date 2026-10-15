using JuniorHub.Application.Abstractions;
using JuniorHub.Infrastructure.Persistence;
using JuniorHub.Infrastructure.Security;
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
                    $"Connection string '{ConnectionStringName}' is missing. Set ConnectionStrings__{ConnectionStringName} or use dotnet user-secrets.")));

        services.AddScoped<IUnitOfWork>(sp => sp.GetRequiredService<JuniorHubDbContext>());
        services.AddSingleton<IPasswordHasher, PasswordHasher>();
        services.AddSingleton(TimeProvider.System);

        return services;
    }
}
