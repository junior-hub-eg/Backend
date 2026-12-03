using System.Text.Json.Serialization;
using JuniorHub.Api.Demo;
using JuniorHub.Api.Http;
using JuniorHub.Api.Live;
using JuniorHub.Application;
using JuniorHub.Application.Abstractions;
using JuniorHub.Application.Common;
using JuniorHub.Application.Interns;
using JuniorHub.Infrastructure;
using JuniorHub.Infrastructure.Auth;
using JuniorHub.Infrastructure.Seeding;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

var builder = WebApplication.CreateBuilder(args);

builder.Services
    .AddApplication()
    .AddInfrastructure(builder.Configuration, builder.Environment.IsProduction());

builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ICurrentStudent, HttpCurrentStudent>();
builder.Services.AddScoped<ICurrentMentor, HttpCurrentMentor>();
builder.Services.AddScoped<ICurrentAdmin, HttpCurrentAdmin>();
builder.Services.AddScoped<IRequestInfo, HttpRequestInfo>();
builder.Services.AddScoped<JuniorHub.Application.Teachers.ICurrentTeacher, HttpCurrentTeacher>();
builder.Services.AddScoped<JuniorHub.Application.Chat.ICurrentUser, HttpCurrentUser>();

// Student access tokens (JH-SRS §3.2). Read lazily from JwtOptions so tests and environments can override them.
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();
builder.Services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
    .Configure<IOptions<JwtOptions>>((bearer, jwt) =>
    {
        bearer.MapInboundClaims = false;
        bearer.TokenValidationParameters = jwt.Value.ValidationParameters();
        bearer.Events = new JwtBearerEvents
        {
            // WebSockets and server-sent events cannot send a header, so the live channel takes the token from the URL.
            OnMessageReceived = context =>
            {
                var token = context.Request.Query["access_token"].ToString();
                if (token.Length > 0 && context.HttpContext.Request.Path.StartsWithSegments(LiveHub.Path))
                    context.Token = token;
                return Task.CompletedTask;
            },
            // Errors are ProblemDetails with a code, also for a missing or expired token.
            OnChallenge = async context =>
            {
                context.HandleResponse();
                var error = new Error("UNAUTHENTICATED", "Please sign in to continue.", ErrorType.Unauthorized);
                await error.ToProblem(context.HttpContext).ExecuteResultAsync(new ActionContext { HttpContext = context.HttpContext });
            },
            OnForbidden = async context =>
            {
                var error = new Error("FORBIDDEN", "You do not have access to this.", ErrorType.Forbidden);
                await error.ToProblem(context.HttpContext).ExecuteResultAsync(new ActionContext { HttpContext = context.HttpContext });
            },
        };
    });

// FR-AUTH-06: every endpoint needs a signed-in student unless it says [AllowAnonymous].
builder.Services.AddAuthorizationBuilder()
    .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().RequireRole(JwtClaims.StudentRole).Build());

// NFR-06: only the frontend origin, with credentials for the refresh cookie.
builder.Services.AddCors(options => options.AddDefaultPolicy(policy => policy
    .WithOrigins(builder.Configuration.GetSection("AllowedOrigins").Get<string[]>() ?? [])
    .AllowAnyHeader()
    .AllowAnyMethod()
    .AllowCredentials()));

builder.Services.AddControllers(options =>
    {
        options.Filters.Add<RequireTrackFilter>();
        options.Filters.Add<AdminPermissionFilter>();
        options.Filters.Add<DashboardPermissionFilter>();
    })
    .AddJsonOptions(options => options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()))
    .ConfigureApiBehaviorOptions(options => options.InvalidModelStateResponseFactory = context =>
        Error.Validation(context.ModelState
                .Where(e => e.Value?.Errors.Count > 0)
                .ToDictionary(e => e.Key, e => e.Value!.Errors.Select(x => "This value is not valid.").Distinct().ToArray()))
            .ToProblem(context.HttpContext));
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<ExceptionHandler>();
builder.Services.AddAuthRateLimits(builder.Configuration);
builder.Services.Configure<DemoOptions>(builder.Configuration.GetSection(DemoOptions.SectionName));
builder.Services.AddSwagger();

// FR-INT-05: live board and leaderboard updates.
builder.Services.AddSignalR();
builder.Services.AddScoped<ILiveUpdates, SignalRLiveUpdates>();

if (builder.Environment.IsProduction())
{
    var origins = builder.Configuration.GetSection("AllowedOrigins").Get<string[]>() ?? [];
    if (origins.Length == 0 || origins.Any(origin => !Uri.TryCreate(origin, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps))
        throw new InvalidOperationException("Production requires one or more HTTPS AllowedOrigins.");

    if (builder.Configuration["AllowedHosts"] is null or "*" or "")
        throw new InvalidOperationException("Production requires explicit AllowedHosts.");

    if (builder.Configuration.GetValue<bool>("Demo:Enabled"))
        throw new InvalidOperationException("Demo mode must not be enabled in Production.");
}

// BR-05: an uploaded voice answer must never touch the disk. Form files are buffered to temp files above
// MemoryBufferThreshold, so keep the whole answer (up to the 10 MB limit) in memory.
builder.Services.Configure<Microsoft.AspNetCore.Http.Features.FormOptions>(options =>
{
    options.MemoryBufferThreshold = 11 * 1024 * 1024;
    options.MultipartBodyLengthLimit = 11 * 1024 * 1024;
});

// The fixed demo email code must never reach Production.
if (builder.Environment.IsProduction() && !string.IsNullOrEmpty(builder.Configuration[$"{OneTimeCodeOptions.SectionName}:DemoCode"]))
    throw new InvalidOperationException($"{OneTimeCodeOptions.SectionName}:DemoCode is set in Production. Remove it.");

// The mentors' scheduled announcements (26 Oct 2026); tests send them themselves.
if (!builder.Environment.IsEnvironment("Testing")) builder.Services.AddHostedService<JuniorHub.Api.Live.AnnouncementDispatchService>();
if (!builder.Environment.IsEnvironment("Testing")) builder.Services.AddHostedService<JuniorHub.Api.Live.CertificateScanService>();
if (!builder.Environment.IsEnvironment("Testing")) builder.Services.AddHostedService<JuniorHub.Api.Live.InternWatchService>();
if (!builder.Environment.IsEnvironment("Testing")) builder.Services.AddHostedService<JuniorHub.Api.Live.FigmaPollService>();
// Scheduled report emails (26 Oct 2026); ReportEmails:Enabled=false turns them off, tests send them themselves.
if (!builder.Environment.IsEnvironment("Testing") && builder.Configuration.GetValue("ReportEmails:Enabled", true))
    builder.Services.AddHostedService<JuniorHub.Api.Live.ReportEmailService>();

var app = builder.Build();

// IIS and other reverse proxies terminate TLS before the request reaches the app.
// Forwarded headers must be processed before HTTPS redirection and rate limiting.
app.UseForwardedHeaders(new ForwardedHeadersOptions
{
    ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto,
});

if (app.Environment.IsProduction())
{
    app.UseHsts();
    app.UseHttpsRedirection();
}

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

// dotnet run --project src/JuniorHub.Api -- showcase
//   Adds the showcase data (demo schools, their history and the platform's activity) where it is missing, then stops.
if (args.Contains("showcase"))
{
    await using var scope = app.Services.CreateAsyncScope();
    var started = TimeProvider.System.GetTimestamp();
    await scope.ServiceProvider.GetRequiredService<ShowcaseDataService>().FillAsync();
    app.Logger.LogInformation("Showcase data filled in {Seconds:0.0} s.", TimeProvider.System.GetElapsedTime(started).TotalSeconds);
    return;
}

// With Database:MigrateOnStartup (on in Production, 26 Oct 2026) the API brings the database schema up to date itself
// before anything reads it, so a deploy does not run new code against old tables. A database that has tables but no
// migration history was not made by these migrations: it is left alone. A failure is logged and the site still starts.
if (app.Configuration.GetValue<bool>("Database:MigrateOnStartup"))
{
    try
    {
        await using var scope = app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<JuniorHub.Infrastructure.Persistence.JuniorHubDbContext>();
        if (db.Database.IsRelational())
        {
            var applied = (await db.Database.GetAppliedMigrationsAsync()).ToList();
            var pending = (await db.Database.GetPendingMigrationsAsync()).ToList();
            if (applied.Count == 0 && await db.Database.CanConnectAsync() && await HasTablesAsync(db))
                app.Logger.LogWarning("The database has tables but no migration history; run migrations_update.sql instead.");
            else if (pending.Count > 0)
            {
                app.Logger.LogInformation("Applying {Count} database migrations: {Names}", pending.Count, string.Join(", ", pending));
                await db.Database.MigrateAsync();
                app.Logger.LogInformation("Database migrations applied.");
            }
        }
    }
    catch (Exception exception)
    {
        app.Logger.LogError(exception, "Could not apply the database migrations.");
    }
}

// On a host where no command can be run (MonsterASP), demo mode prepares the database at start-up:
// pending migrations, then the seed if the database is empty.
if (app.Services.GetRequiredService<IOptions<DemoOptions>>().Value is { Enabled: true, PrepareDatabaseOnStartup: true })
{
    await using var scope = app.Services.CreateAsyncScope();
    var loaded = await scope.ServiceProvider.GetRequiredService<IDemoDataService>().SeedAsync();
    app.Logger.LogInformation(loaded ? "Database prepared and demo data loaded." : "Database prepared; existing data kept.");
}

// The admin account (Seed:Admin, 23 Oct 2026) is added at start-up in every environment when it is set and missing,
// so the live server, which has no demo seed, gets it too. A failure is logged and does not stop the site.
try
{
    await using var scope = app.Services.CreateAsyncScope();
    if (await scope.ServiceProvider.GetRequiredService<IDemoDataService>().EnsureAdminAsync())
        app.Logger.LogInformation("Admin account added from Seed:Admin.");
}
catch (Exception exception)
{
    app.Logger.LogError(exception, "Could not add the admin account from Seed:Admin.");
}

// Production can initialize public catalog content without creating demo accounts or activity.
// The operation is atomic and only runs while the tracks table is empty; it never resets user data.
if (!app.Services.GetRequiredService<IOptions<DemoOptions>>().Value.Enabled
    && app.Configuration.GetValue<bool>("CatalogSeed:Enabled"))
{
    await using var scope = app.Services.CreateAsyncScope();
    var loaded = await scope.ServiceProvider.GetRequiredService<CatalogDataService>().SeedIfEmptyAsync();
    app.Logger.LogInformation(loaded ? "Catalog data loaded." : "Catalog data already exists; nothing was changed.");
}

// The XP rulebook (admin rewards, 26 Oct 2026): one rule per reason with the default amounts, only where missing, so the
// admin's edits are kept. A failure is logged and the defaults still apply.
try
{
    await using var scope = app.Services.CreateAsyncScope();
    var added = await XpRuleSeed.EnsureAsync(
        scope.ServiceProvider.GetRequiredService<JuniorHub.Infrastructure.Persistence.JuniorHubDbContext>(),
        scope.ServiceProvider.GetRequiredService<IOptions<JuniorHub.Application.Common.XpOptions>>().Value,
        TimeProvider.System.GetUtcNow().UtcDateTime);
    if (added > 0) app.Logger.LogInformation("Added {Count} XP rules.", added);
}
catch (Exception exception)
{
    app.Logger.LogError(exception, "Could not add the XP rules.");
}

// The project catalog (27 Oct 2026): the first time, the projects of seed/projects.json and of the squads, every squad
// linked to its project. After that the admin keeps the catalog on the Projects page.
try
{
    await using var scope = app.Services.CreateAsyncScope();
    var added = await ProjectSeed.EnsureAsync(
        scope.ServiceProvider.GetRequiredService<JuniorHub.Infrastructure.Persistence.JuniorHubDbContext>(),
        TimeProvider.System.GetUtcNow().UtcDateTime);
    if (added > 0) app.Logger.LogInformation("Added {Count} projects to the catalog.", added);
}
catch (Exception exception)
{
    app.Logger.LogError(exception, "Could not fill the project catalog.");
}

// The one chat (27 Oct 2026): the messages of the chats it replaced are copied in, only those not copied yet. A failure is
// logged and the site still starts.
try
{
    await using var scope = app.Services.CreateAsyncScope();
    var copied = await ChatHistoryImport.EnsureAsync(scope.ServiceProvider.GetRequiredService<JuniorHub.Infrastructure.Persistence.JuniorHubDbContext>());
    if (copied > 0) app.Logger.LogInformation("Copied {Count} messages into the chat.", copied);
}
catch (Exception exception)
{
    app.Logger.LogError(exception, "Could not copy the old messages into the chat.");
}

// Showcase data (26 Oct 2026): with Showcase:Enabled the live server gets the demo school, its history and full workspaces
// for the mentors in Showcase:MentorEmails, only where missing. It runs after start-up so the site does not wait for it.
if (app.Configuration.GetValue<bool>($"{ShowcaseOptions.SectionName}:{nameof(ShowcaseOptions.Enabled)}"))
{
    app.Lifetime.ApplicationStarted.Register(() => _ = Task.Run(async () =>
    {
        try
        {
            await using var scope = app.Services.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<ShowcaseDataService>().FillAsync(app.Lifetime.ApplicationStopping);
        }
        catch (Exception exception)
        {
            app.Logger.LogError(exception, "Could not add the showcase data.");
        }
    }));
}

app.UseExceptionHandler();
app.UseSwaggerOutsideProduction();
app.UseCors();
app.UseRateLimiter();
app.UseAuthentication();
// Before authorization, so refused admin requests are audited too.
app.UseMiddleware<AdminAuditMiddleware>();
app.UseMiddleware<MaintenanceMiddleware>();
app.UseAuthorization();

app.MapControllers();
app.MapHub<LiveHub>(LiveHub.Path);
app.MapGet("/health", () => Results.Ok(new { status = "ok" })).AllowAnonymous().ExcludeFromDescription();
app.MapGet("/", () => app.Environment.IsProduction()
    ? Results.Ok(new { status = "ok" })
    : Results.Redirect("/swagger")).AllowAnonymous().ExcludeFromDescription();

app.Run();

// Whether the app's schema already has its tables (the users table is there from the first migration).
static async Task<bool> HasTablesAsync(JuniorHub.Infrastructure.Persistence.JuniorHubDbContext db)
{
    try
    {
        await db.Users.AnyAsync();
        return true;
    }
    catch
    {
        return false;
    }
}

/// <summary>Exposed for integration and architecture tests.</summary>
public partial class Program;
