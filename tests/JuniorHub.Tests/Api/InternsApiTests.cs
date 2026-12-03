using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using JuniorHub.Application.Common;

namespace JuniorHub.Tests.Api;

public sealed class InternsApiTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private readonly HttpClient _client = factory.CreateApiClient();

    private async Task<JsonElement> GetOkAsync(string path, string email = ApiFactory.DemoEmail)
    {
        var response = await _client.GetAsync(path, await _client.LoginWithTrackAsync(email));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.JsonAsync();
    }

    private async Task<HttpResponseMessage> MoveAsync(Guid taskId, string status, string email = ApiFactory.DemoEmail)
    {
        var request = new HttpRequestMessage(HttpMethod.Patch, $"/api/v1/interns/tasks/{taskId}")
        {
            Content = JsonContent.Create(new { status }),
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", await _client.LoginWithTrackAsync(email));
        return await _client.SendAsync(request);
    }

    private static IEnumerable<JsonElement> AllTasks(JsonElement board) =>
        board.GetProperty("columns").EnumerateArray().SelectMany(c => c.GetProperty("tasks").EnumerateArray());

    private async Task<Guid> TaskIdAsync(string title)
    {
        var board = await GetOkAsync("/api/v1/interns/tasks");
        return AllTasks(board).Single(t => t.GetProperty("title").GetString() == title).GetProperty("id").GetGuid();
    }

    [Fact]
    public async Task The_squad_has_its_project_and_members_with_roles()
    {
        // FR-INT-01
        var squad = await GetOkAsync("/api/v1/interns/squad");

        Assert.Equal("Code Hunters", squad.GetProperty("name").GetString());
        Assert.Equal("School Events App", squad.GetProperty("projectTitle").GetString());

        var members = squad.GetProperty("members").EnumerateArray().ToList();
        Assert.Equal(4, members.Count);
        var me = Assert.Single(members, m => m.GetProperty("isMe").GetBoolean());
        Assert.Equal("Mohammed", me.GetProperty("firstName").GetString());
        Assert.Equal("Frontend", me.GetProperty("role").GetString());
        Assert.Contains(members, m => m.GetProperty("firstName").GetString() == "Nour" && m.GetProperty("role").GetString() == "UIUX");
    }

    [Fact]
    public async Task The_active_sprint_has_progress_tasks_and_story_points()
    {
        // FR-INT-02: 5 of 8 tasks done; 16 of 29 story points.
        var sprint = await GetOkAsync("/api/v1/interns/sprint");

        Assert.Equal("Sprint 04", sprint.GetProperty("name").GetString());
        Assert.Equal(62.5m, sprint.GetProperty("progressPercent").GetDecimal());
        Assert.Equal(5, sprint.GetProperty("tasksDone").GetInt32());
        Assert.Equal(8, sprint.GetProperty("tasksTotal").GetInt32());
        Assert.Equal(16, sprint.GetProperty("storyPointsDone").GetInt32());
        Assert.Equal(29, sprint.GetProperty("storyPointsTotal").GetInt32());

        // Seeded as a 14-day sprint; days left count from today in Cairo.
        var start = DateOnly.Parse(sprint.GetProperty("startDate").GetString()!);
        var end = DateOnly.Parse(sprint.GetProperty("endDate").GetString()!);
        Assert.Equal(13, end.DayNumber - start.DayNumber);
        Assert.Equal(end.DayNumber - SchoolCalendar.Today(TimeProvider.System).DayNumber, sprint.GetProperty("daysLeft").GetInt32());
    }

    [Fact]
    public async Task Tasks_are_grouped_by_status_in_board_order_and_mark_the_students_own()
    {
        // FR-INT-03
        var board = await GetOkAsync("/api/v1/interns/tasks");

        var columns = board.GetProperty("columns").EnumerateArray().ToList();
        Assert.Equal(["ToDo", "InProgress", "Review", "Done"], columns.Select(c => c.GetProperty("status").GetString()));
        Assert.Equal(5, columns[3].GetProperty("tasks").GetArrayLength());

        var review = Assert.Single(columns[2].GetProperty("tasks").EnumerateArray());
        Assert.Equal("Build the sign-up form", review.GetProperty("title").GetString());
        Assert.True(review.GetProperty("isMine").GetBoolean());
        Assert.Equal(5, review.GetProperty("storyPoints").GetInt32());
        Assert.Equal("Mohammed", review.GetProperty("assignee").GetProperty("firstName").GetString());
        Assert.Equal("Frontend", review.GetProperty("assignee").GetProperty("role").GetString());

        var others = AllTasks(board).Where(t => t.GetProperty("assignee").GetProperty("firstName").GetString() != "Mohammed");
        Assert.All(others, t => Assert.False(t.GetProperty("isMine").GetBoolean()));
    }

    [Fact]
    public async Task Moving_an_own_task_to_done_awards_xp_once_and_updates_the_sprint()
    {
        // FR-INT-04, uses its own database because it changes the board.
        await using var own = new ApiFactory();
        var client = own.CreateApiClient();
        var token = await client.LoginWithTrackAsync();
        var board = await (await client.GetAsync("/api/v1/interns/tasks", token)).JsonAsync();
        var taskId = AllTasks(board).Single(t => t.GetProperty("title").GetString() == "Build the sign-up form").GetProperty("id").GetGuid();

        // Decision of 1 Dec 2026: the monitor approves the task in Review; Done awards the XP.
        var monitor = await InternTaskFlow.MonitorTokenAsync(own, client, (await InternTaskFlow.SquadAsync(client, token)).MonitorId);
        var approved = await TracksApiTests.SendAsync(client, HttpMethod.Post, $"/api/v1/monitor/tasks/{taskId}/approve", monitor);
        Assert.Equal(HttpStatusCode.OK, approved.StatusCode);
        var done = await approved.JsonAsync();
        Assert.Equal("Done", done.GetProperty("status").GetString());
        Assert.Equal(20, done.GetProperty("xpAwarded").GetInt32());
        Assert.Equal(75.0m, done.GetProperty("sprint").GetProperty("progressPercent").GetDecimal());
        Assert.Equal(6, done.GetProperty("sprint").GetProperty("tasksDone").GetInt32());
        Assert.Equal(8, done.GetProperty("sprint").GetProperty("tasksTotal").GetInt32());

        var hub = await (await client.GetAsync("/api/v1/hub", token)).JsonAsync();
        Assert.Equal(60, hub.GetProperty("totalXp").GetInt32());

        // An approved task stays Done: the student cannot move it, and it is not approved twice.
        var back = await TracksApiTests.SendAsync(client, HttpMethod.Patch, $"/api/v1/interns/tasks/{taskId}", token, new { status = "Review" });
        Assert.Equal("TASK_ALREADY_DONE", (await back.JsonAsync()).GetProperty("code").GetString());
        var again = await TracksApiTests.SendAsync(client, HttpMethod.Post, $"/api/v1/monitor/tasks/{taskId}/approve", monitor);
        Assert.Equal("TASK_NOT_IN_REVIEW", (await again.JsonAsync()).GetProperty("code").GetString());
        hub = await (await client.GetAsync("/api/v1/hub", token)).JsonAsync();
        Assert.Equal(60, hub.GetProperty("totalXp").GetInt32());
    }

    [Fact]
    public async Task Only_the_assignee_can_move_a_task()
    {
        var omarsTask = await TaskIdAsync("Create the sign-up API");

        var response = await MoveAsync(omarsTask, "Review");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal("NOT_TASK_OWNER", (await response.JsonAsync()).GetProperty("code").GetString());
    }

    [Fact]
    public async Task A_task_cannot_be_dropped_on_its_own_column()
    {
        await using var own = new ApiFactory();
        var client = own.CreateApiClient();
        var token = await client.LoginWithTrackAsync();
        var board = await (await client.GetAsync("/api/v1/interns/tasks", token)).JsonAsync();
        var taskId = AllTasks(board).Single(t => t.GetProperty("title").GetString() == "Build the sign-up form").GetProperty("id").GetGuid();
        // Taken back from Review to In progress, then dropped on In progress again.
        Assert.Equal(HttpStatusCode.OK,
            (await TracksApiTests.SendAsync(client, HttpMethod.Patch, $"/api/v1/interns/tasks/{taskId}", token, new { status = "InProgress" })).StatusCode);

        var response = await TracksApiTests.SendAsync(client, HttpMethod.Patch, $"/api/v1/interns/tasks/{taskId}", token, new { status = "InProgress" });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("INVALID_TRANSITION", (await response.JsonAsync()).GetProperty("code").GetString());
    }

    [Fact]
    public async Task A_task_of_another_squad_is_not_found()
    {
        var response = await MoveAsync(Guid.NewGuid(), "Done");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("TASK_NOT_FOUND", (await response.JsonAsync()).GetProperty("code").GetString());
    }

    [Fact]
    public async Task The_leaderboard_ranks_the_top_5_squads_by_progress_then_name()
    {
        // FR-INT-06: the two squads waiting for review (100%), then 87.5, 75 and 62.5; the rest are left out.
        var board = await GetOkAsync("/api/v1/interns/leaderboard");

        var top = board.GetProperty("top").EnumerateArray().ToList();
        Assert.Equal(["Fitness Trackers", "Wedding Planners", "Pixel Pirates", "Debug Divas", "Code Hunters"],
            top.Select(s => s.GetProperty("name").GetString()));
        Assert.Equal([1, 2, 3, 4, 5], top.Select(s => s.GetProperty("rank").GetInt32()));
        Assert.Equal(87.5m, top[2].GetProperty("progressPercent").GetDecimal());
        Assert.Equal(140, top[2].GetProperty("xp").GetInt32());
        Assert.True(top[4].GetProperty("isMine").GetBoolean());

        // Already in the top 5, so not repeated.
        Assert.Equal(JsonValueKind.Null, board.GetProperty("mine").ValueKind);
    }

    [Fact]
    public async Task A_squad_outside_the_top_5_is_added_with_its_rank()
    {
        var board = await GetOkAsync("/api/v1/interns/leaderboard", "hana.magdy@juniorhub.demo");

        Assert.Equal(5, board.GetProperty("top").GetArrayLength());
        var mine = board.GetProperty("mine");
        Assert.Equal("Array Avengers", mine.GetProperty("name").GetString());
        Assert.Equal(8, mine.GetProperty("rank").GetInt32());
        Assert.True(mine.GetProperty("isMine").GetBoolean());
    }

    private async Task<Guid> SquadIdOnBoardAsync(string name)
    {
        var board = await GetOkAsync("/api/v1/interns/leaderboard");
        return board.GetProperty("top").EnumerateArray().Single(s => s.GetProperty("name").GetString() == name)
            .GetProperty("squadId").GetGuid();
    }

    [Fact]
    public async Task A_rival_squad_shows_its_rank_project_members_work_and_tasks()
    {
        // Squad competition: Pixel Pirates, third with 7 of 8 tasks done.
        var squad = await GetOkAsync($"/api/v1/interns/leaderboard/{await SquadIdOnBoardAsync("Pixel Pirates")}");

        var entry = squad.GetProperty("entry");
        Assert.Equal(3, entry.GetProperty("rank").GetInt32());
        Assert.Equal("Pixel Pirates", entry.GetProperty("name").GetString());
        Assert.Equal(140, entry.GetProperty("xp").GetInt32());
        Assert.False(entry.GetProperty("isMine").GetBoolean());
        Assert.Equal("Library Book Finder", squad.GetProperty("projectTitle").GetString());

        var sprint = squad.GetProperty("sprint");
        Assert.Equal(7, sprint.GetProperty("tasksDone").GetInt32());
        Assert.Equal(8, sprint.GetProperty("tasksTotal").GetInt32());

        var members = squad.GetProperty("members").EnumerateArray().ToList();
        Assert.Equal(["Ahmed", "Karim", "Mariam", "Salma"], members.Select(m => m.GetProperty("firstName").GetString()));
        Assert.Equal(7, members.Sum(m => m.GetProperty("tasksDone").GetInt32()));
        Assert.DoesNotContain(members, m => m.GetProperty("isMe").GetBoolean());

        var columns = squad.GetProperty("columns").EnumerateArray().ToList();
        Assert.Equal(["ToDo", "InProgress", "Review", "Done"], columns.Select(c => c.GetProperty("status").GetString()));
        Assert.Equal(7, columns[3].GetProperty("tasks").GetArrayLength());
    }

    [Fact]
    public async Task The_students_own_squad_can_be_opened_from_the_board()
    {
        var squad = await GetOkAsync($"/api/v1/interns/leaderboard/{await SquadIdOnBoardAsync("Code Hunters")}");

        Assert.True(squad.GetProperty("entry").GetProperty("isMine").GetBoolean());
        Assert.Single(squad.GetProperty("members").EnumerateArray(), m => m.GetProperty("isMe").GetBoolean());
    }

    [Fact]
    public async Task A_squad_that_is_not_on_the_board_is_not_found()
    {
        var response = await _client.GetAsync($"/api/v1/interns/leaderboard/{Guid.NewGuid()}",
            await _client.LoginWithTrackAsync(ApiFactory.DemoEmail));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("SQUAD_NOT_ON_BOARD", (await response.JsonAsync()).GetProperty("code").GetString());
    }

    [Fact]
    public async Task The_intern_endpoints_need_a_signed_in_student()
    {
        var response = await _client.GetAsync("/api/v1/interns/squad");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }
}
