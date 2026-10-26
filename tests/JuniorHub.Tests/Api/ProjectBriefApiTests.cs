using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace JuniorHub.Tests.Api;

/// <summary>
/// The project page as a PRD (27 Oct 2026): the admin writes the brief and the links each role submits with the project;
/// the squad reads it with each teammate's links and whether they handed in their work.
/// </summary>
public sealed class ProjectBriefApiTests
{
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

    private static List<string?> Strings(JsonElement list) => list.EnumerateArray().Select(x => x.GetString()).ToList();

    [Fact]
    public async Task The_admin_writes_the_brief_and_the_links_each_role_submits()
    {
        await using var factory = new ApiFactory();
        var client = factory.CreateApiClient();
        var admin = await client.AdminTokenAsync();

        var created = await OkAsync(await SendAsync(client, HttpMethod.Post, "/api/v1/admin/projects", admin, new
        {
            title = "Class Radio", description = "A web radio the class runs.", level = "Beginner", seats = "UIUX:1,Frontend:2,Testing:1",
            durationWeeks = 6,
            brief = new
            {
                problem = "Announcements get lost in chat groups.",
                goals = "Every class has a show\n\n  Shows start on time  ",
                targetUsers = "Students\nTeachers",
                useCases = "A student requests a song",
                requirements = "As a student I can see the schedule\nAs a host I can start a show",
                deliverables = "Figma design\nLive site",
                acceptanceCriteria = "A show starts in one click",
            },
            requiredLinks = new[] { new { role = "Frontend", kinds = new[] { "GitHub", "LiveSite", "Demo" } } },
        }));

        var brief = created.GetProperty("brief");
        Assert.Equal("Announcements get lost in chat groups.", brief.GetProperty("problem").GetString());
        Assert.Equal("Every class has a show\nShows start on time", brief.GetProperty("goals").GetString());
        var required = created.GetProperty("requiredLinks").EnumerateArray().ToDictionary(r => r.GetProperty("role").GetString()!);
        Assert.Equal(["GitHub", "LiveSite", "Demo"], Strings(required["Frontend"].GetProperty("kinds")));
        // Roles left out submit their usual links.
        Assert.Equal(["Figma"], Strings(required["UIUX"].GetProperty("kinds")));
        Assert.Equal(["TestReport"], Strings(required["Testing"].GetProperty("kinds")));

        var invalid = await SendAsync(client, HttpMethod.Post, "/api/v1/admin/projects", admin, new
        {
            title = "Too long", description = "x", level = "Beginner", seats = "Frontend:1", durationWeeks = 4,
            brief = new { problem = new string('x', 2001) },
        });
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
    }

    [Fact]
    public async Task The_squad_reads_its_project_as_a_prd_with_each_teammates_links()
    {
        await using var factory = new ApiFactory();
        var client = factory.CreateApiClient();
        var token = await client.LoginWithTrackAsync();
        var squadId = (await OkAsync(await client.GetAsync("/api/v1/interns/squad", token))).GetProperty("id").GetGuid();

        var brief = await OkAsync(await client.GetAsync($"/api/v1/student/projects/{squadId}/brief", token));

        Assert.False(string.IsNullOrWhiteSpace(brief.GetProperty("title").GetString()));
        Assert.False(string.IsNullOrWhiteSpace(brief.GetProperty("problem").GetString()));
        foreach (var section in new[] { "goals", "targetUsers", "useCases", "requirements", "deliverables", "acceptanceCriteria" })
            Assert.NotEmpty(brief.GetProperty(section).EnumerateArray());
        Assert.True(brief.GetProperty("durationWeeks").GetInt32() > 0);
        Assert.Equal(JsonValueKind.String, brief.GetProperty("dueUtc").ValueKind);
        Assert.Contains("Chat", brief.GetProperty("links").EnumerateArray().Select(l => l.GetProperty("kind").GetString()));

        var members = brief.GetProperty("members").EnumerateArray().ToList();
        Assert.Single(members, m => m.GetProperty("isMe").GetBoolean());
        Assert.All(members, m => Assert.Contains(m.GetProperty("links").EnumerateArray(), l => l.GetProperty("required").GetBoolean()));
        var designer = members.FirstOrDefault(m => m.GetProperty("role").GetString() == "UIUX");
        if (designer.ValueKind != JsonValueKind.Undefined)
            Assert.Equal("Figma", designer.GetProperty("links").EnumerateArray().First().GetProperty("kind").GetString());
    }

    [Fact]
    public async Task A_student_reads_only_the_brief_of_their_own_squads()
    {
        await using var factory = new ApiFactory();
        var client = factory.CreateApiClient();
        var admin = await client.AdminTokenAsync();
        var token = await client.LoginWithTrackAsync();
        var mine = (await OkAsync(await client.GetAsync("/api/v1/interns/squad", token))).GetProperty("id").GetGuid();
        var other = (await OkAsync(await client.GetAsync("/api/v1/admin/squads", admin))).EnumerateArray()
            .Select(s => s.GetProperty("id").GetGuid()).First(id => id != mine);

        var response = await client.GetAsync($"/api/v1/student/projects/{other}/brief", token);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }
}
