using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using JuniorHub.Application.Admin;

namespace JuniorHub.Tests.Api;

/// <summary>
/// The project catalog (27 Oct 2026): projects live apart from the squads. The admin writes each one in full (name,
/// description, logo, level, team by role and duration) on the Projects page; squads get their project from the catalog.
/// </summary>
public sealed class AdminProjectsApiTests
{
    private const string Logo = "data:image/png;base64,iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mNkYAAAAAYAAjCB0C8AAAAASUVORK5CYII=";

    private static Task<HttpResponseMessage> SendAsync(HttpClient client, HttpMethod method, string path, string token, object? body = null) =>
        client.SendAsync(new HttpRequestMessage(method, path)
        {
            Headers = { Authorization = new("Bearer", token) },
            Content = body is null ? null : JsonContent.Create(body),
        });

    private static async Task<JsonElement> OkAsync(HttpResponseMessage response)
    {
        Assert.True(response.IsSuccessStatusCode, $"{(int)response.StatusCode}: {await response.Content.ReadAsStringAsync()}");
        return await response.JsonAsync();
    }

    private static async Task<string> CodeAsync(HttpResponseMessage response) => (await response.JsonAsync()).GetProperty("code").GetString()!;

    private static readonly object[] Links =
    [
        new { kind = "Chat", label = "Squad chat", url = "https://chat.whatsapp.com/class-radio" },
        new { kind = "Meeting", label = "Daily standup", url = "https://meet.google.com/abc-defg-hij" },
        new { kind = "Figma", label = "", url = "https://www.figma.com/design/class-radio" },
    ];

    private static object Project(string title = "Class Radio", string level = "Intermediate", string seats = "Frontend:2,Backend:1,UIUX:1",
        int weeks = 6, string? logo = Logo, object[]? links = null) =>
        new
        {
            title, description = "A web radio the class runs: playlists, shout-outs and a schedule.", logoUrl = logo, level, seats,
            durationWeeks = weeks, links = links ?? Links,
        };

    [Fact]
    public async Task The_catalog_starts_with_the_seed_projects_and_every_squad_is_linked_to_one()
    {
        await using var factory = new ApiFactory();
        var client = factory.CreateApiClient();
        var admin = await client.AdminTokenAsync();

        var projects = (await OkAsync(await client.GetAsync("/api/v1/admin/projects", admin))).EnumerateArray().ToList();
        foreach (var level in new[] { "Beginner", "Intermediate", "Advanced" })
            Assert.Contains(projects, p => p.GetProperty("level").GetString() == level);
        Assert.All(projects, p =>
        {
            Assert.False(string.IsNullOrWhiteSpace(p.GetProperty("title").GetString()));
            Assert.True(p.GetProperty("durationWeeks").GetInt32() > 0);
        });
        var radio = projects.First(p => p.GetProperty("seats").GetString()!.Length > 0);
        var seats = radio.GetProperty("seats").GetString()!.Split(',').Sum(s => int.Parse(s.Split(':')[1]));
        Assert.Equal(seats, radio.GetProperty("teamSize").GetInt32());

        var squads = (await OkAsync(await client.GetAsync("/api/v1/admin/squads", admin))).EnumerateArray().ToList();
        Assert.NotEmpty(squads);
        var ids = projects.Select(p => p.GetProperty("id").GetGuid()).ToHashSet();
        Assert.All(squads, s => Assert.Contains(s.GetProperty("projectId").GetGuid(), ids));
        Assert.Contains(projects, p => p.GetProperty("activeSquads").GetInt32() > 0);
    }

    [Fact]
    public async Task The_admin_writes_a_project_in_full_edits_it_and_deletes_it()
    {
        await using var factory = new ApiFactory();
        var client = factory.CreateApiClient();
        var admin = await client.AdminTokenAsync();

        var created = await OkAsync(await SendAsync(client, HttpMethod.Post, "/api/v1/admin/projects", admin, Project()));
        var id = created.GetProperty("id").GetGuid();
        Assert.Equal("Class Radio", created.GetProperty("title").GetString());
        Assert.Equal("Intermediate", created.GetProperty("level").GetString());
        Assert.Equal("Frontend:2,Backend:1,UIUX:1", created.GetProperty("seats").GetString());
        Assert.Equal(4, created.GetProperty("teamSize").GetInt32());
        Assert.Equal(6, created.GetProperty("durationWeeks").GetInt32());
        Assert.Equal(Logo, created.GetProperty("logoUrl").GetString());
        Assert.Equal(0, created.GetProperty("squads").GetInt32());
        var links = created.GetProperty("links").EnumerateArray().ToList();
        Assert.Equal(["Chat", "Meeting", "Figma"], links.Select(l => l.GetProperty("kind").GetString()));
        Assert.Equal("Daily standup", links[1].GetProperty("label").GetString());
        Assert.Equal("https://chat.whatsapp.com/class-radio", links[0].GetProperty("url").GetString());

        var list = (await OkAsync(await client.GetAsync("/api/v1/admin/projects", admin))).EnumerateArray();
        Assert.Contains(list, p => p.GetProperty("id").GetGuid() == id);

        var edited = await OkAsync(await SendAsync(client, HttpMethod.Put, $"/api/v1/admin/projects/{id}", admin,
            Project("Class Podcast", "Advanced", "Frontend:1,Backend:1", 8, "https://example.com/podcast.png",
                [new { kind = "Drive", label = "Episodes", url = "https://drive.google.com/drive/folders/podcast" }])));
        Assert.Equal("Drive", Assert.Single(edited.GetProperty("links").EnumerateArray()).GetProperty("kind").GetString());
        Assert.Equal("Class Podcast", edited.GetProperty("title").GetString());
        Assert.Equal("Advanced", edited.GetProperty("level").GetString());
        Assert.Equal(2, edited.GetProperty("teamSize").GetInt32());
        Assert.Equal(8, edited.GetProperty("durationWeeks").GetInt32());
        Assert.Equal("https://example.com/podcast.png", (await OkAsync(await client.GetAsync($"/api/v1/admin/projects/{id}", admin)))
            .GetProperty("logoUrl").GetString());

        var noLogo = await OkAsync(await SendAsync(client, HttpMethod.Put, $"/api/v1/admin/projects/{id}", admin, Project(logo: "")));
        Assert.Equal(JsonValueKind.Null, noLogo.GetProperty("logoUrl").ValueKind);

        Assert.Equal(HttpStatusCode.NoContent, (await SendAsync(client, HttpMethod.Delete, $"/api/v1/admin/projects/{id}", admin)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/api/v1/admin/projects/{id}", admin)).StatusCode);
    }

    [Theory]
    [InlineData("", "Frontend:1", 4, null)]
    [InlineData("Class Radio", "", 4, null)]
    [InlineData("Class Radio", "Frontend:two", 4, null)]
    [InlineData("Class Radio", "Frontend:31", 4, null)]
    [InlineData("Class Radio", "Frontend:1", 0, null)]
    [InlineData("Class Radio", "Frontend:1", 53, null)]
    [InlineData("Class Radio", "Frontend:1", 4, "javascript:alert(1)")]
    [InlineData("Class Radio", "Frontend:1", 4, "data:text/html;base64,PHNjcmlwdD4=")]
    public async Task A_project_needs_a_name_a_team_a_duration_and_an_image_logo(string title, string seats, int weeks, string? logo)
    {
        await using var factory = new ApiFactory();
        var client = factory.CreateApiClient();
        var admin = await client.AdminTokenAsync();

        var response = await SendAsync(client, HttpMethod.Post, "/api/v1/admin/projects", admin, Project(title, "Beginner", seats, weeks, logo));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Theory]
    [InlineData("Chat", "http://chat.whatsapp.com/insecure")]
    [InlineData("Figma", "https://example.com/not-figma")]
    [InlineData("GitHub", "https://gitlab.com/repo")]
    [InlineData("Meeting", "not a link")]
    public async Task Every_project_link_is_https_and_figma_and_github_links_are_theirs(string kind, string url)
    {
        await using var factory = new ApiFactory();
        var client = factory.CreateApiClient();
        var admin = await client.AdminTokenAsync();

        var response = await SendAsync(client, HttpMethod.Post, "/api/v1/admin/projects", admin, Project(links: [new { kind, label = "", url }]));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task A_project_in_use_keeps_its_level_and_team_and_cannot_be_deleted_but_its_squads_get_its_new_name()
    {
        await using var factory = new ApiFactory();
        var client = factory.CreateApiClient();
        var admin = await client.AdminTokenAsync();
        var project = (await OkAsync(await client.GetAsync("/api/v1/admin/projects", admin))).EnumerateArray()
            .First(p => p.GetProperty("activeSquads").GetInt32() > 0);
        var id = project.GetProperty("id").GetGuid();
        var level = project.GetProperty("level").GetString()!;
        var seats = project.GetProperty("seats").GetString()!;

        var otherLevel = await SendAsync(client, HttpMethod.Put, $"/api/v1/admin/projects/{id}", admin,
            Project("Renamed", level == "Advanced" ? "Beginner" : "Advanced", seats));
        Assert.Equal(HttpStatusCode.Conflict, otherLevel.StatusCode);
        Assert.Equal("PROJECT_IN_USE", await CodeAsync(otherLevel));

        await OkAsync(await SendAsync(client, HttpMethod.Put, $"/api/v1/admin/projects/{id}", admin, Project("Renamed Project", level, seats)));
        var squads = (await OkAsync(await client.GetAsync("/api/v1/admin/squads", admin))).EnumerateArray()
            .Where(s => s.GetProperty("projectId").GetGuid() == id && s.GetProperty("status").GetString() != "Completed").ToList();
        Assert.NotEmpty(squads);
        Assert.All(squads, s => Assert.Equal("Renamed Project", s.GetProperty("projectTitle").GetString()));

        var delete = await SendAsync(client, HttpMethod.Delete, $"/api/v1/admin/projects/{id}", admin);
        Assert.Equal(HttpStatusCode.Conflict, delete.StatusCode);
        Assert.Equal("PROJECT_HAS_SQUADS", await CodeAsync(delete));
    }

    [Fact]
    public async Task A_squad_made_from_a_project_takes_its_name_level_and_team()
    {
        await using var factory = new ApiFactory();
        var client = factory.CreateApiClient();
        var admin = await client.AdminTokenAsync();
        var project = await OkAsync(await SendAsync(client, HttpMethod.Post, "/api/v1/admin/projects", admin, Project()));

        var squad = await OkAsync(await SendAsync(client, HttpMethod.Post, "/api/v1/admin/squads", admin,
            new { name = "Radio Makers", level = "Beginner", seats = "", projectId = project.GetProperty("id").GetGuid() }));

        Assert.Equal(project.GetProperty("id").GetGuid(), squad.GetProperty("projectId").GetGuid());
        Assert.Equal("Class Radio", squad.GetProperty("projectTitle").GetString());
        Assert.Equal("Intermediate", squad.GetProperty("level").GetString());
        Assert.Equal(4, squad.GetProperty("capacity").GetInt32());
        Assert.Equal(Logo, squad.GetProperty("projectLogoUrl").GetString());
        Assert.Equal("Waiting", squad.GetProperty("status").GetString());

        var missing = await SendAsync(client, HttpMethod.Post, "/api/v1/admin/squads", admin,
            new { name = "Nobody", level = "Beginner", projectId = Guid.NewGuid() });
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
    }

    [Fact]
    public async Task The_seeded_student_sees_the_duration_and_links_of_their_project()
    {
        await using var factory = new ApiFactory();
        var client = factory.CreateApiClient();
        var token = await client.LoginWithTrackAsync();

        var squad = await OkAsync(await client.GetAsync("/api/v1/interns/squad", token));
        Assert.True(squad.GetProperty("projectDurationWeeks").GetInt32() > 0);
        var kinds = squad.GetProperty("projectLinks").EnumerateArray().Select(l => l.GetProperty("kind").GetString()).ToList();
        Assert.Contains("Chat", kinds);
        Assert.Contains("Meeting", kinds);

        var projects = await OkAsync(await client.GetAsync("/api/v1/student/projects", token));
        var current = projects.GetProperty("current");
        Assert.True(current.GetProperty("durationWeeks").GetInt32() > 0);
        Assert.Equal(kinds.Count, current.GetProperty("projectLinks").GetArrayLength());
    }

    [Fact]
    public void The_catalog_belongs_to_the_projects_module()
    {
        Assert.Equal("Projects", AdminPermissions.Resolve("GET", "/api/v1/admin/projects").Area);
        Assert.Equal(AdminAction.Create, AdminPermissions.Resolve("POST", "/api/v1/admin/projects").Action);
        Assert.Equal(AdminAction.Delete, AdminPermissions.Resolve("DELETE", $"/api/v1/admin/projects/{Guid.NewGuid()}").Action);
    }
}
