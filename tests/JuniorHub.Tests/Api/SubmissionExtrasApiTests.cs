using System.Net;
using System.Text.Json;
using static JuniorHub.Tests.Api.TracksApiTests;

namespace JuniorHub.Tests.Api;

/// <summary>
/// Phase E (decisions of 3 Dec 2026): one demo video per squad before anyone submits, an optional anonymous peer
/// evaluation that only the monitor and the admin see, an opt-in public portfolio behind a secret link, and the admin
/// squads report.
/// </summary>
public sealed class SubmissionExtrasApiTests
{
    private static readonly string[] Members =
        [ApiFactory.DemoEmail, "omar.khaled@juniorhub.demo", "nour.hassan@juniorhub.demo", "youssef.adel@juniorhub.demo"];

    private static async Task<List<string>> TokensAsync(HttpClient client)
    {
        var tokens = new List<string> { await client.LoginWithTrackAsync(trackCode: "FRONTEND") };
        foreach (var email in Members.Skip(1)) tokens.Add(await client.LoginForTokenAsync(email));
        return tokens;
    }

    private static async Task<string> CodeAsync(HttpResponseMessage response) =>
        (await response.JsonAsync()).GetProperty("code").GetString()!;

    private static async Task<List<JsonElement>> MembersAsync(HttpClient client, string token) =>
        (await (await client.GetAsync("/api/v1/interns/squad", token)).JsonAsync()).GetProperty("members").EnumerateArray().ToList();

    [Fact]
    public async Task No_one_submits_before_the_squad_adds_its_demo_video_which_the_monitor_and_admin_see()
    {
        await using var factory = new ApiFactory();
        var client = factory.CreateApiClient();
        var tokens = await TokensAsync(client);
        var (squadId, _, monitorId) = await InternTaskFlow.SquadAsync(client, tokens[0]);
        var monitor = await InternTaskFlow.MonitorTokenAsync(factory, client, monitorId);
        var admin = await client.AdminTokenAsync();

        await InternTaskFlow.FinishMyTasksAsync(client, tokens[0], monitor);
        var early = await SendAsync(client, HttpMethod.Post, "/api/v1/interns/project/submit", tokens[0]);
        Assert.Equal(HttpStatusCode.Conflict, early.StatusCode);
        Assert.Equal("DEMO_VIDEO_MISSING", await CodeAsync(early));

        Assert.Equal(HttpStatusCode.BadRequest, (await SendAsync(client, HttpMethod.Put, "/api/v1/interns/project/demo", tokens[1], new { url = "ftp://files.example.com/demo.mp4" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await SendAsync(client, HttpMethod.Put, "/api/v1/interns/project/demo", tokens[1], new { url = "not a link" })).StatusCode);
        var set = await SendAsync(client, HttpMethod.Put, "/api/v1/interns/project/demo", tokens[1], new { url = "https://youtu.be/demo-123" });
        Assert.Equal(HttpStatusCode.OK, set.StatusCode);

        // Any member sees the squad's demo and who added it.
        var seen = await (await client.GetAsync("/api/v1/interns/project/demo", tokens[0])).JsonAsync();
        Assert.Equal("https://youtu.be/demo-123", seen.GetProperty("url").GetString());
        var omar = (await MembersAsync(client, tokens[1])).Single(m => m.GetProperty("isMe").GetBoolean()).GetProperty("fullName").GetString();
        Assert.Equal(omar, seen.GetProperty("setByName").GetString());

        Assert.Equal(HttpStatusCode.OK, (await SendAsync(client, HttpMethod.Post, "/api/v1/interns/project/submit", tokens[0])).StatusCode);

        foreach (var who in new[] { monitor, admin })
        {
            var path = who == monitor ? $"/api/v1/monitor/squads/{squadId}/submission" : $"/api/v1/admin/squads/{squadId}/submission";
            var extras = await (await client.GetAsync(path, who)).JsonAsync();
            Assert.Equal("https://youtu.be/demo-123", extras.GetProperty("demoVideoUrl").GetString());
        }
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync($"/api/v1/monitor/squads/{squadId}/submission", tokens[0])).StatusCode);

        // Once the project is in review, the demo is locked.
        foreach (var token in tokens.Skip(1))
        {
            await InternTaskFlow.FinishMyTasksAsync(client, token, monitor);
            (await SendAsync(client, HttpMethod.Post, "/api/v1/interns/project/submit", token)).EnsureSuccessStatusCode();
        }
        Assert.Equal(HttpStatusCode.Conflict, (await SendAsync(client, HttpMethod.Put, "/api/v1/interns/project/demo", tokens[0], new { url = "https://youtu.be/other" })).StatusCode);
    }

    [Fact]
    public async Task Peer_evaluations_are_optional_anonymous_and_seen_only_by_the_monitor_and_admin()
    {
        await using var factory = new ApiFactory();
        var client = factory.CreateApiClient();
        var tokens = await TokensAsync(client);
        var (squadId, me, monitorId) = await InternTaskFlow.SquadAsync(client, tokens[0]);
        var monitor = await InternTaskFlow.MonitorTokenAsync(factory, client, monitorId);
        var admin = await client.AdminTokenAsync();
        var members = await MembersAsync(client, tokens[0]);
        var omarId = (await MembersAsync(client, tokens[1])).Single(m => m.GetProperty("isMe").GetBoolean()).GetProperty("studentId").GetGuid();

        // Hana sees her three teammates to rate, not herself.
        var mine = await (await client.GetAsync("/api/v1/interns/peer-reviews", tokens[0])).JsonAsync();
        Assert.Equal(members.Count - 1, mine.GetArrayLength());
        Assert.DoesNotContain(mine.EnumerateArray(), m => m.GetProperty("studentId").GetGuid() == me);
        Assert.All(mine.EnumerateArray(), m => Assert.Equal(JsonValueKind.Null, m.GetProperty("teamwork").ValueKind));

        Assert.Equal(HttpStatusCode.BadRequest, (await SendAsync(client, HttpMethod.Put, $"/api/v1/interns/peer-reviews/{me}", tokens[0],
            new { teamwork = 5, communication = 5, delivery = 5 })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await SendAsync(client, HttpMethod.Put, $"/api/v1/interns/peer-reviews/{omarId}", tokens[0],
            new { teamwork = 6, communication = 5, delivery = 5 })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await SendAsync(client, HttpMethod.Put, $"/api/v1/interns/peer-reviews/{Guid.NewGuid()}", tokens[0],
            new { teamwork = 4, communication = 4, delivery = 4 })).StatusCode);

        (await SendAsync(client, HttpMethod.Put, $"/api/v1/interns/peer-reviews/{omarId}", tokens[0],
            new { teamwork = 5, communication = 4, delivery = 3, comment = "Great at CSS" })).EnsureSuccessStatusCode();
        // Changing her mind keeps one evaluation.
        (await SendAsync(client, HttpMethod.Put, $"/api/v1/interns/peer-reviews/{omarId}", tokens[0],
            new { teamwork = 4, communication = 4, delivery = 3, comment = "Great at CSS" })).EnsureSuccessStatusCode();
        (await SendAsync(client, HttpMethod.Put, $"/api/v1/interns/peer-reviews/{omarId}", tokens[2],
            new { teamwork = 3, communication = 2, delivery = 5 })).EnsureSuccessStatusCode();

        var hers = (await (await client.GetAsync("/api/v1/interns/peer-reviews", tokens[0])).JsonAsync()).EnumerateArray()
            .Single(m => m.GetProperty("studentId").GetGuid() == omarId);
        Assert.Equal(4, hers.GetProperty("teamwork").GetInt32());

        // Omar never sees what he was given, or by whom.
        var omarView = await (await client.GetAsync("/api/v1/interns/peer-reviews", tokens[1])).JsonAsync();
        Assert.DoesNotContain("Great at CSS", omarView.GetRawText());
        Assert.All(omarView.EnumerateArray(), m => Assert.Equal(JsonValueKind.Null, m.GetProperty("teamwork").ValueKind));

        foreach (var who in new[] { monitor, admin })
        {
            var path = who == monitor ? $"/api/v1/monitor/squads/{squadId}/submission" : $"/api/v1/admin/squads/{squadId}/submission";
            var extras = await (await client.GetAsync(path, who)).JsonAsync();
            Assert.Equal(2, extras.GetProperty("reviewersDone").GetInt32());
            Assert.Equal(members.Count, extras.GetProperty("reviewersTotal").GetInt32());
            var omar = extras.GetProperty("peerReviews").EnumerateArray().Single(p => p.GetProperty("studentId").GetGuid() == omarId);
            Assert.Equal(2, omar.GetProperty("count").GetInt32());
            Assert.Equal(3.5, omar.GetProperty("teamwork").GetDouble());
            Assert.Equal(3.0, omar.GetProperty("communication").GetDouble());
            Assert.Equal(4.0, omar.GetProperty("delivery").GetDouble());
            Assert.Equal(["Great at CSS"], omar.GetProperty("comments").EnumerateArray().Select(c => c.GetString()));
            // Anonymous: nothing says who wrote what.
            Assert.Equal(
                ["comments", "communication", "count", "delivery", "fullName", "photoUrl", "role", "studentId", "teamwork"],
                omar.EnumerateObject().Select(p => p.Name).Order());
        }

        // Optional: an unrated teammate does not stop the submit.
        await InternTaskFlow.FinishMyTasksAsync(client, tokens[3], monitor);
        await InternTaskFlow.AddDemoAsync(client, tokens[3]);
        Assert.Equal(HttpStatusCode.OK, (await SendAsync(client, HttpMethod.Post, "/api/v1/interns/project/submit", tokens[3])).StatusCode);
        // Once submitted, the student's evaluations are closed.
        Assert.Equal(HttpStatusCode.Conflict, (await SendAsync(client, HttpMethod.Put, $"/api/v1/interns/peer-reviews/{omarId}", tokens[3],
            new { teamwork = 4, communication = 4, delivery = 4 })).StatusCode);
    }

    /// <summary>
    /// 3 Dec 2026: a student the admin moved out of the squad is not listed in its peer evaluation, while a finished
    /// project keeps every member who saw it through (they all "leave" when it is approved).
    /// </summary>
    [Fact]
    public async Task The_peer_evaluation_lists_only_current_members_and_a_finished_project_keeps_them_all()
    {
        await using var factory = new ApiFactory();
        var client = factory.CreateApiClient();
        var tokens = await TokensAsync(client);
        var (squadId, _, monitorId) = await InternTaskFlow.SquadAsync(client, tokens[0]);
        var monitor = await InternTaskFlow.MonitorTokenAsync(factory, client, monitorId);
        var admin = await client.AdminTokenAsync();
        var path = $"/api/v1/admin/squads/{squadId}/submission";

        var members = await MembersAsync(client, tokens[0]);
        var before = await (await client.GetAsync(path, admin)).JsonAsync();
        Assert.Equal(members.Count, before.GetProperty("reviewersTotal").GetInt32());

        var leaver = members.First(m => !m.GetProperty("isMe").GetBoolean()).GetProperty("studentId").GetGuid();
        (await SendAsync(client, HttpMethod.Put, $"/api/v1/admin/students/{leaver}/move-squad", admin, new { squadId = (Guid?)null }))
            .EnsureSuccessStatusCode();

        var after = await (await client.GetAsync(path, admin)).JsonAsync();
        Assert.Equal(members.Count - 1, after.GetProperty("reviewersTotal").GetInt32());
        var listed = after.GetProperty("peerReviews").EnumerateArray().Select(p => p.GetProperty("studentId").GetGuid()).ToList();
        Assert.DoesNotContain(leaver, listed);
        Assert.Equal(members.Count - 1, listed.Count);

        // The rest finish the project; once it is approved, they are all still listed.
        await InternTaskFlow.AddDemoAsync(client, tokens[0]);
        var stayed = new List<string>();
        foreach (var token in tokens)
        {
            if ((await client.GetAsync("/api/v1/interns/squad", token)).StatusCode != HttpStatusCode.OK) continue;
            stayed.Add(token);
            await InternTaskFlow.FinishMyTasksAsync(client, token, monitor);
            (await SendAsync(client, HttpMethod.Post, "/api/v1/interns/project/submit", token)).EnsureSuccessStatusCode();
        }
        (await SendAsync(client, HttpMethod.Post, $"/api/v1/monitor/squads/{squadId}/review", monitor,
            new { decision = "Approved", feedback = "Well done." })).EnsureSuccessStatusCode();

        var done = await (await client.GetAsync(path, admin)).JsonAsync();
        Assert.Equal(stayed.Count, done.GetProperty("reviewersTotal").GetInt32());
        Assert.DoesNotContain(leaver, done.GetProperty("peerReviews").EnumerateArray().Select(p => p.GetProperty("studentId").GetGuid()));
    }

    [Fact]
    public async Task The_portfolio_is_private_until_the_student_publishes_it_behind_a_secret_link()
    {
        await using var factory = new ApiFactory();
        var client = factory.CreateApiClient();
        var tokens = await TokensAsync(client);
        var (squadId, _, monitorId) = await InternTaskFlow.SquadAsync(client, tokens[0]);
        var monitor = await InternTaskFlow.MonitorTokenAsync(factory, client, monitorId);
        var title = (await (await client.GetAsync("/api/v1/interns/project", tokens[0])).JsonAsync()).GetProperty("projectTitle").GetString();

        var off = await (await client.GetAsync("/api/v1/student/portfolio", tokens[0])).JsonAsync();
        Assert.False(off.GetProperty("isPublic").GetBoolean());
        Assert.Equal(JsonValueKind.Null, off.GetProperty("slug").ValueKind);

        await InternTaskFlow.AddDemoAsync(client, tokens[0]);
        foreach (var token in tokens)
        {
            await InternTaskFlow.FinishMyTasksAsync(client, token, monitor);
            (await SendAsync(client, HttpMethod.Post, "/api/v1/interns/project/submit", token)).EnsureSuccessStatusCode();
        }
        (await SendAsync(client, HttpMethod.Post, $"/api/v1/monitor/squads/{squadId}/review", monitor,
            new { decision = "Approved", feedback = "Well done." })).EnsureSuccessStatusCode();

        var on = await (await SendAsync(client, HttpMethod.Put, "/api/v1/student/portfolio", tokens[0], new { isPublic = true })).JsonAsync();
        Assert.True(on.GetProperty("isPublic").GetBoolean());
        var slug = on.GetProperty("slug").GetString()!;
        Assert.True(slug.Length >= 12);

        // Anyone with the link, signed in or not.
        var anonymous = factory.CreateApiClient();
        var page = await anonymous.GetAsync($"/api/v1/portfolio/{slug}");
        Assert.Equal(HttpStatusCode.OK, page.StatusCode);
        var portfolio = await page.JsonAsync();
        // The newest first: the project just approved, then the ones finished before.
        var project = portfolio.GetProperty("projects")[0];
        Assert.Equal(title, project.GetProperty("title").GetString());
        Assert.Equal("https://youtu.be/demo-123", project.GetProperty("demoVideoUrl").GetString());
        // Nothing that finds the child: no e-mail, school or class.
        var raw = portfolio.GetRawText();
        Assert.DoesNotContain("@", raw);
        Assert.False(portfolio.TryGetProperty("school", out _));
        Assert.False(portfolio.TryGetProperty("email", out _));

        Assert.Equal(HttpStatusCode.NotFound, (await anonymous.GetAsync("/api/v1/portfolio/no-such-portfolio")).StatusCode);
        (await SendAsync(client, HttpMethod.Put, "/api/v1/student/portfolio", tokens[0], new { isPublic = false })).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.NotFound, (await anonymous.GetAsync($"/api/v1/portfolio/{slug}")).StatusCode);
        // Back on: the same link works again.
        var again = await (await SendAsync(client, HttpMethod.Put, "/api/v1/student/portfolio", tokens[0], new { isPublic = true })).JsonAsync();
        Assert.Equal(slug, again.GetProperty("slug").GetString());
    }

    [Fact]
    public async Task The_admin_squads_report_lists_each_squad_with_progress_and_flags()
    {
        await using var factory = new ApiFactory();
        var client = factory.CreateApiClient();
        var tokens = await TokensAsync(client);
        var (squadId, me, monitorId) = await InternTaskFlow.SquadAsync(client, tokens[0]);
        var monitor = await InternTaskFlow.MonitorTokenAsync(factory, client, monitorId);
        var admin = await client.AdminTokenAsync();

        var added = await InternTaskFlow.AddTaskAsync(client, monitor, squadId, me, "Blocked one", DateOnly.FromDateTime(DateTime.UtcNow).AddDays(3));
        var taskId = (await added.JsonAsync()).GetProperty("id").GetGuid();
        (await SendAsync(client, HttpMethod.Post, $"/api/v1/interns/tasks/{taskId}/block", tokens[0], new { reason = "Waiting for the API." })).EnsureSuccessStatusCode();
        await InternTaskFlow.AddDemoAsync(client, tokens[0]);

        var report = await client.GetAsync("/api/v1/admin/reports/squads", admin);
        Assert.Equal(HttpStatusCode.OK, report.StatusCode);
        var rows = (await report.JsonAsync()).EnumerateArray().ToList();
        var row = rows.Single(r => r.GetProperty("squadId").GetGuid() == squadId);
        Assert.Equal("InProgress", row.GetProperty("status").GetString());
        Assert.Equal(Members.Length, row.GetProperty("members").GetInt32());
        Assert.Equal(1, row.GetProperty("blockedTasks").GetInt32());
        Assert.True(row.GetProperty("hasDemo").GetBoolean());
        Assert.True(row.GetProperty("tasksTotal").GetInt32() >= row.GetProperty("tasksDone").GetInt32());
        Assert.False(string.IsNullOrEmpty(row.GetProperty("monitorName").GetString()));

        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/v1/admin/reports/squads", monitor)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/v1/admin/reports/squads", tokens[0])).StatusCode);
    }
}
