using JuniorHub.Api.Demo;
using Microsoft.OpenApi.Models;

namespace JuniorHub.Api.Http;

/// <summary>
/// The OpenAPI document and Swagger UI at /swagger (JH-SRS §3.2, NFR-14), generated from the code so it stays
/// current. Shown in every environment except Production.
/// </summary>
internal static class SwaggerSetup
{
    private const string BearerScheme = "Bearer";
    private const string DemoKeyScheme = "DemoKey";

    public static IServiceCollection AddSwagger(this IServiceCollection services) =>
        services.AddEndpointsApiExplorer().AddSwaggerGen(options =>
        {
            options.SwaggerDoc("v1", new OpenApiInfo
            {
                Title = "Junior Hub API",
                Version = "v1",
                Description = "The Junior Hub demo API. Sign in with POST /api/v1/auth/login, then press Authorize and paste the accessToken.",
            });

            var xml = Path.Combine(AppContext.BaseDirectory, $"{typeof(SwaggerSetup).Assembly.GetName().Name}.xml");
            if (File.Exists(xml)) options.IncludeXmlComments(xml);

            options.AddSecurityDefinition(BearerScheme, new OpenApiSecurityScheme
            {
                Type = SecuritySchemeType.Http,
                Scheme = "bearer",
                BearerFormat = "JWT",
                Description = "The accessToken from /api/v1/auth/login, without the word Bearer.",
            });
            options.AddSecurityDefinition(DemoKeyScheme, new OpenApiSecurityScheme
            {
                Type = SecuritySchemeType.ApiKey,
                In = ParameterLocation.Header,
                Name = DemoOptions.KeyHeader,
                Description = "Only for /api/v1/demo endpoints.",
            });
            options.AddSecurityRequirement(new OpenApiSecurityRequirement
            {
                [new OpenApiSecurityScheme { Reference = new OpenApiReference { Type = ReferenceType.SecurityScheme, Id = BearerScheme } }] = [],
                [new OpenApiSecurityScheme { Reference = new OpenApiReference { Type = ReferenceType.SecurityScheme, Id = DemoKeyScheme } }] = [],
            });
        });

    public static WebApplication UseSwaggerOutsideProduction(this WebApplication app)
    {
        if (app.Environment.IsProduction()) return app;

        app.UseSwagger();
        app.UseSwaggerUI(options =>
        {
            options.SwaggerEndpoint("/swagger/v1/swagger.json", "Junior Hub API v1");
            options.DocumentTitle = "Junior Hub API";
        });
        return app;
    }
}
