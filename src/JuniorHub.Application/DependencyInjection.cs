using FluentValidation;
using JuniorHub.Application.Auth;
using JuniorHub.Application.Hub;
using JuniorHub.Application.Students;
using Microsoft.Extensions.DependencyInjection;

namespace JuniorHub.Application;

public static class DependencyInjection
{
    /// <summary>Registers the use cases and validators.</summary>
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddValidatorsFromAssembly(typeof(DependencyInjection).Assembly, includeInternalTypes: true);

        services.AddScoped<LoginHandler>();
        services.AddScoped<RefreshHandler>();
        services.AddScoped<LogoutHandler>();
        services.AddScoped<GetMeHandler>();
        services.AddScoped<GetHubHandler>();

        return services;
    }
}
