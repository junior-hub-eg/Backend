using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace JuniorHub.Infrastructure;

public static class DependencyInjection
{
    /// <summary>
    /// Registers implementations of the Application layer's interfaces: EF Core (SQL Server),
    /// the Discovery AI client, the live-update publisher. Filled in feature by feature.
    /// </summary>
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration) => services;
}
