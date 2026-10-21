using System.Net;
using System.Text.Json;

namespace JuniorHub.Tests.Api;

/// <summary>My Projects: the current squad project first, then the completed ones, each with its monitor.</summary>
public sealed class MyProjectsApiTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private readonly HttpClient _client = factory.CreateApiClient();

    private static List<JsonElement> Projects(JsonElement list) => list.GetProperty("projects").EnumerateArray().ToList();

    [Fact]
    public async Task The_current_project_comes_first_then_the_completed_ones()
    {
        // Omar is in the demo squad, which also has two seeded past projects.
        var list = await (await _client.GetAsync("/api/v1/student/projects", await _client.LoginForTokenAsync("omar.khaled@juniorhub.demo"))).JsonAsync();

        var projects = Projects(list);
        Assert.Equal(3, projects.Count);
        var current = list.GetProperty("current");
        Assert.Equal(projects[0].GetProperty("id").GetGuid(), current.GetProperty("id").GetGuid());
        Assert.True(current.GetProperty("isCurrent").GetBoolean());
        Assert.Equal("InProgress", current.GetProperty("status").GetString());
        Assert.Equal(JsonValueKind.Null, current.GetProperty("endedUtc").ValueKind);
        Assert.Equal("Backend", current.GetProperty("role").GetString());

        foreach (var past in projects.Skip(1))
        {
            Assert.False(past.GetProperty("isCurrent").GetBoolean());
            Assert.Equal("Completed", past.GetProperty("status").GetString());
            Assert.Equal(100, past.GetProperty("progressPercent").GetInt32());
            Assert.NotEqual(JsonValueKind.Null, past.GetProperty("endedUtc").ValueKind);
            Assert.True(past.GetProperty("myTasksDone").GetInt32() > 0);
            Assert.Equal(JsonValueKind.Object, past.GetProperty("monitor").ValueKind);
        }
        // Newest past project first.
        Assert.True(projects[1].GetProperty("startedUtc").GetDateTime() > projects[2].GetProperty("startedUtc").GetDateTime());
    }

    [Fact]
    public async Task A_project_shows_its_sprint_and_the_students_tasks()
    {
        var token = await _client.LoginForTokenAsync("omar.khaled@juniorhub.demo");
        var list = await (await _client.GetAsync("/api/v1/student/projects", token)).JsonAsync();
        var id = list.GetProperty("current").GetProperty("id").GetGuid();

        var detail = await (await _client.GetAsync($"/api/v1/student/projects/{id}", token)).JsonAsync();

        Assert.Equal(id, detail.GetProperty("project").GetProperty("id").GetGuid());
        var sprint = detail.GetProperty("sprint");
        Assert.True(sprint.GetProperty("tasksTotal").GetInt32() > 0);
        Assert.True(detail.GetProperty("myTasks").GetArrayLength() > 0);
        Assert.All(detail.GetProperty("project").GetProperty("monitor").GetProperty("skills").EnumerateArray(),
            s => Assert.False(string.IsNullOrWhiteSpace(s.GetString())));
    }

    [Fact]
    public async Task Another_squads_project_is_not_found()
    {
        var token = await _client.LoginForTokenAsync("omar.khaled@juniorhub.demo");
        var response = await _client.GetAsync($"/api/v1/student/projects/{Guid.NewGuid()}", token);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("PROJECT_NOT_FOUND", (await response.JsonAsync()).GetProperty("code").GetString());
    }

    [Fact]
    public async Task Completed_projects_stay_off_the_leaderboard()
    {
        var board = await (await _client.GetAsync("/api/v1/interns/leaderboard", await _client.LoginForTokenAsync("omar.khaled@juniorhub.demo"))).JsonAsync();

        Assert.DoesNotContain("Quiz Questers", board.ToString());
        Assert.DoesNotContain("Bug Busters", board.ToString());
    }
}
