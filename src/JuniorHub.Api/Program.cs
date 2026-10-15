using JuniorHub.Application;
using JuniorHub.Application.Abstractions;
using JuniorHub.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

builder.Services
    .AddApplication()
    .AddInfrastructure(builder.Configuration);

builder.Services.AddControllers();
builder.Services.AddProblemDetails();

var app = builder.Build();

// dotnet run --project src/JuniorHub.Api -- seed
//   Brings the schema up to date and loads the demo data into an empty database (FR-DEMO-01).
// dotnet run --project src/JuniorHub.Api -- reset
//   Deletes everything and loads the demo data again, before a rehearsal (FR-DEMO-02).
if (args.Contains("seed") || args.Contains("reset"))
{
    await using var scope = app.Services.CreateAsyncScope();
    var demoData = scope.ServiceProvider.GetRequiredService<IDemoDataService>();
    if (args.Contains("reset"))
    {
        var started = TimeProvider.System.GetTimestamp();
        await demoData.ResetAsync();
        app.Logger.LogInformation("Demo data reset in {Seconds:0.0} s.", TimeProvider.System.GetElapsedTime(started).TotalSeconds);
    }
    else
    {
        var loaded = await demoData.SeedAsync();
        app.Logger.LogInformation(loaded ? "Demo data loaded." : "The database already has data; nothing was loaded.");
    }
    return;
}

app.UseExceptionHandler();
app.MapControllers();
app.MapGet("/health", () => Results.Ok(new { status = "ok" }));

app.Run();

/// <summary>Exposed for integration and architecture tests.</summary>
public partial class Program;
