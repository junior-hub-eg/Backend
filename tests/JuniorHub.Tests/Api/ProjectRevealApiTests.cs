using System.Net;
using System.Text.Json;
using JuniorHub.Application.Interns;
using JuniorHub.Domain.Enums;
using JuniorHub.Domain.Interns;
using JuniorHub.Infrastructure.Persistence;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using static JuniorHub.Tests.Api.MatchmakingApiTests;
using static JuniorHub.Tests.Api.TracksApiTests;

namespace JuniorHub.Tests.Api;

/// <summary>The API with one project per level that needs only the seats given, so a test can fill a squad quickly.</summary>
public sealed class CatalogApiFactory(params (SquadRole Role, int Count)[] seats) : ApiFactory
{
    public const string Title = "Class Recycling Tracker";
    public const string LogoUrl = "/images/projects/recycling.webp";
    public const int DurationWeeks = 6;

    protected override void ConfigureTestServices(IServiceCollection services)
    {
        services.RemoveAll<IProjectCatalog>();
        services.AddSingleton<IProjectCatalog>(new SmallCatalog());
    }

    /// <summary>The catalog (27 Oct 2026) has only this project, one per level; the seeded squads keep their titles.</summary>
    protected override IHost CreateHost(IHostBuilder builder)
    {
        var host = base.CreateHost(builder);
        using var scope = host.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<JuniorHubDbContext>();
        foreach (var squad in db.Squads) squad.ProjectId = null;
        db.Projects.RemoveRange(db.Projects);
        db.Projects.AddRange(Enum.GetValues<TrackLevel>().Select(level => new Project
        {
            Title = Title,
            Description = "Track what the class recycles each week.",
            LogoUrl = LogoUrl,
            Level = level,
            Seats = Squad.FormatSeats(seats.ToDictionary(s => s.Role, s => s.Count)),
            DurationWeeks = DurationWeeks,
        }));
        db.SaveChanges();
        return host;
    }

    private sealed class SmallCatalog : IProjectCatalog
    {
        public IReadOnlyList<ProjectIdea> For(TrackLevel level) => [];
        public IReadOnlyList<string> SquadNames => ["Green Coders"];
    }
}

/// <summary>
/// Decisions of 22 Oct 2026: a new squad gets a random project of its level that stays hidden; the project lists the
/// seats it needs (a Beginner project one of every track). When the last seat is taken the cube rolls for everyone, the
/// project is revealed and its first sprint starts. Until then the Internship dashboard is closed (PROJECT_NOT_READY).
/// </summary>
public sealed class ProjectRevealApiTests
{
    private static readonly TimeSpan Within = LiveReady.Within;

    [Fact]
    public async Task Every_project_lists_its_seats_by_level()
    {
        await using var factory = new ApiFactory();
        var catalog = factory.Services.GetRequiredService<IProjectCatalog>();
        var tracks = Enum.GetValues<SquadRole>();

        foreach (var level in Enum.GetValues<TrackLevel>())
        {
            var projects = catalog.For(level);
            Assert.NotEmpty(projects);
            foreach (var project in projects)
            {
                // Every project needs every track at least once ...
                Assert.All(tracks, role => Assert.True(project.Seats.GetValueOrDefault(role) >= 1, $"{project.Title} needs {role}"));
                // ... and harder projects need bigger squads.
                var expected = level switch { TrackLevel.Beginner => 8, TrackLevel.Intermediate => 10, _ => 12 };
                Assert.Equal(expected, project.Seats.Values.Sum());
            }
        }
    }

    [Fact]
    public async Task The_project_stays_hidden_and_the_dashboard_closed_until_the_squad_is_full()
    {
        await using var factory = new CatalogApiFactory((SquadRole.UIUX, 1), (SquadRole.Backend, 1));
        var client = factory.CreateApiClient();
        var designer = await NewStudentAsync(client, "designer@example.com", "UIUX");
        var builder = await NewStudentAsync(client, "builder@example.com", "BACKEND");
        await CoursesApiTests.FinishFirstCourseAsync(factory, client, designer, "uiux");
        await CoursesApiTests.FinishFirstCourseAsync(factory, client, builder, "backend");

        var waiting = await JoinAsync(client, designer);
        Assert.False(waiting.GetProperty("projectRevealed").GetBoolean());
        Assert.Equal(JsonValueKind.Null, waiting.GetProperty("projectTitle").ValueKind);
        Assert.Equal(JsonValueKind.Null, waiting.GetProperty("projectDescription").ValueKind);
        Assert.Equal(JsonValueKind.Null, waiting.GetProperty("projectLogoUrl").ValueKind);
        Assert.Equal(JsonValueKind.Null, waiting.GetProperty("projectDurationWeeks").ValueKind);
        Assert.Equal(2, waiting.GetProperty("seatsTotal").GetInt32());
        var seats = waiting.GetProperty("seats").EnumerateArray().ToDictionary(s => s.GetProperty("role").GetString()!);
        Assert.Equal(1, seats["UIUX"].GetProperty("filled").GetInt32());
        Assert.Equal(0, seats["Backend"].GetProperty("filled").GetInt32());

        var access = await (await client.GetAsync("/api/v1/interns/access", designer)).JsonAsync();
        Assert.True(access.GetProperty("inSquad").GetBoolean());
        Assert.False(access.GetProperty("projectRevealed").GetBoolean());

        foreach (var path in new[] { "sprint", "tasks", "leaderboard", "project", "squad/links", "chat/threads" })
        {
            var closed = await client.GetAsync($"/api/v1/interns/{path}", designer);
            Assert.Equal(HttpStatusCode.Conflict, closed.StatusCode);
            Assert.Equal("PROJECT_NOT_READY", (await closed.JsonAsync()).GetProperty("code").GetString());
        }
        // Students never write tasks (1 Dec 2026), revealed or not.
        var write = await SendAsync(client, HttpMethod.Post, "/api/v1/interns/tasks", designer, new { title = "Too early" });
        Assert.Equal("TASKS_BY_MENTOR", (await write.JsonAsync()).GetProperty("code").GetString());

        // The last seat: the same project for both, with its first sprint.
        var full = await JoinAsync(client, builder);
        Assert.Equal(waiting.GetProperty("id").GetGuid(), full.GetProperty("id").GetGuid());
        Assert.True(full.GetProperty("projectRevealed").GetBoolean());
        Assert.Equal(CatalogApiFactory.Title, full.GetProperty("projectTitle").GetString());

        var mine = await (await client.GetAsync("/api/v1/interns/squad", designer)).JsonAsync();
        Assert.True(mine.GetProperty("projectRevealed").GetBoolean());
        Assert.Equal(CatalogApiFactory.Title, mine.GetProperty("projectTitle").GetString());
        Assert.Equal(JsonValueKind.String, mine.GetProperty("projectRevealedUtc").ValueKind);
        // The catalog project's logo and duration come with it (27 Oct 2026).
        Assert.Equal(CatalogApiFactory.LogoUrl, mine.GetProperty("projectLogoUrl").GetString());
        Assert.Equal(CatalogApiFactory.DurationWeeks, mine.GetProperty("projectDurationWeeks").GetInt32());
        Assert.True((await (await client.GetAsync("/api/v1/interns/access", designer)).JsonAsync()).GetProperty("projectRevealed").GetBoolean());
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/v1/interns/sprint", designer)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/v1/interns/sprint", builder)).StatusCode);
    }

    [Fact]
    public async Task A_full_squad_takes_no_one_else_and_a_taken_seat_starts_a_new_squad()
    {
        await using var factory = new CatalogApiFactory((SquadRole.UIUX, 1), (SquadRole.Backend, 1));
        var client = factory.CreateApiClient();
        var first = await NewStudentAsync(client, "first@example.com", "UIUX");
        var second = await NewStudentAsync(client, "second@example.com", "BACKEND");
        var third = await NewStudentAsync(client, "third@example.com", "BACKEND");
        foreach (var (token, track) in new[] { (first, "uiux"), (second, "backend"), (third, "backend") })
            await CoursesApiTests.FinishFirstCourseAsync(factory, client, token, track);

        var a = (await JoinAsync(client, first)).GetProperty("id").GetGuid();
        Assert.Equal(a, (await JoinAsync(client, second)).GetProperty("id").GetGuid());
        var other = await JoinAsync(client, third);

        Assert.NotEqual(a, other.GetProperty("id").GetGuid());
        Assert.False(other.GetProperty("projectRevealed").GetBoolean());
    }

    [Fact]
    public async Task Seeded_squads_already_work_on_their_project()
    {
        await using var factory = new ApiFactory();
        var client = factory.CreateApiClient();
        var token = await client.LoginWithTrackAsync();

        var squad = await (await client.GetAsync("/api/v1/interns/squad", token)).JsonAsync();

        Assert.True(squad.GetProperty("projectRevealed").GetBoolean());
        Assert.False(string.IsNullOrEmpty(squad.GetProperty("projectTitle").GetString()));
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/v1/interns/sprint", token)).StatusCode);
    }

    [Fact]
    public async Task Waiting_members_hear_when_a_seat_is_taken_and_the_project_is_revealed()
    {
        await using var factory = new CatalogApiFactory((SquadRole.UIUX, 1), (SquadRole.Backend, 1));
        var client = factory.CreateApiClient();
        var designer = await NewStudentAsync(client, "designer@example.com", "UIUX");
        var builder = await NewStudentAsync(client, "builder@example.com", "BACKEND");
        await CoursesApiTests.FinishFirstCourseAsync(factory, client, designer, "uiux");
        await CoursesApiTests.FinishFirstCourseAsync(factory, client, builder, "backend");
        await JoinAsync(client, designer);

        await using var page = new HubConnectionBuilder()
            .WithUrl(new Uri(factory.Server.BaseAddress, "hubs/live"), options =>
            {
                options.HttpMessageHandlerFactory = _ => factory.Server.CreateHandler();
                options.Transports = HttpTransportType.LongPolling;
                options.AccessTokenProvider = () => Task.FromResult<string?>(designer);
            })
            .Build();
        var heard = new TaskCompletionSource<JsonElement>(TaskCreationOptions.RunContinuationsAsynchronously);
        page.On<JsonElement>("SquadUpdated", update => heard.TrySetResult(update));
        await page.StartLiveAsync();

        await JoinAsync(client, builder);

        var update = await heard.Task.WaitAsync(Within);
        Assert.True(update.GetProperty("projectRevealed").GetBoolean());
        Assert.Equal(2, update.GetProperty("members").GetInt32());
        Assert.Equal(2, update.GetProperty("seatsTotal").GetInt32());
    }
}
