using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using static JuniorHub.Tests.Api.TracksApiTests;

namespace JuniorHub.Tests.Api;

public sealed class WebhookApiFactory : ApiFactory
{
    public const string GitHubSecret = "test-github-webhook-secret";
    public const string FigmaPasscode = "test-figma-passcode";

    protected override IEnumerable<KeyValuePair<string, string>> ExtraSettings =>
    [
        new("GitHub:WebhookSecret", GitHubSecret),
        new("Figma:WebhookPasscode", FigmaPasscode),
    ];
}

/// <summary>
/// Phase C (decisions of 2 Dec 2026): GitHub and Figma webhooks tell the platform about every commit, merged pull
/// request and saved Figma version on a squad's project. Each is shown in the squad's activity and gives the student XP,
/// capped per day by the admin's XP rules.
/// </summary>
public sealed class WorkActivityApiTests
{
    private const string Repo = "https://github.com/junior-hub-eg/demo-frontend";
    private const string FigmaUrl = "https://www.figma.com/design/AbC123xyz/demo-design";

    private static HttpRequestMessage GitHubHook(string @event, object payload, string? secret = WebhookApiFactory.GitHubSecret)
    {
        var body = JsonSerializer.Serialize(payload);
        var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/webhooks/github")
        {
            Content = new StringContent(body, Encoding.UTF8, "application/json"),
        };
        request.Headers.Add("X-GitHub-Event", @event);
        request.Headers.Add("X-GitHub-Delivery", Guid.NewGuid().ToString());
        if (secret is not null)
        {
            var hash = HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), Encoding.UTF8.GetBytes(body));
            request.Headers.Add("X-Hub-Signature-256", "sha256=" + Convert.ToHexStringLower(hash));
        }
        return request;
    }

    private static object Push(params (string Sha, string Login)[] commits) => new
    {
        @ref = "refs/heads/main",
        repository = new { full_name = "junior-hub-eg/demo-frontend", name = "demo-frontend", owner = new { login = "junior-hub-eg" } },
        pusher = new { name = "hana-dev" },
        sender = new { login = "hana-dev" },
        commits = commits.Select(c => new
        {
            id = c.Sha,
            distinct = true,
            message = $"Commit {c.Sha}\n\nlonger body",
            timestamp = "2026-12-03T10:00:00+02:00",
            url = $"{Repo}/commit/{c.Sha}",
            author = new { name = c.Login, email = $"{c.Login}@example.com", username = c.Login },
        }).ToArray(),
    };

    private static object PullRequest(string action, bool merged, int number = 7) => new
    {
        action,
        number,
        repository = new { full_name = "junior-hub-eg/demo-frontend", name = "demo-frontend", owner = new { login = "junior-hub-eg" } },
        sender = new { login = "hana-dev" },
        pull_request = new
        {
            number,
            title = "Login page",
            html_url = $"{Repo}/pull/{number}",
            merged,
            merged_at = merged ? "2026-12-03T11:00:00Z" : null,
            created_at = "2026-12-03T09:00:00Z",
            user = new { login = "hana-dev" },
        },
    };

    private static HttpRequestMessage FigmaHook(object payload) => new(HttpMethod.Post, "/api/v1/webhooks/figma")
    {
        Content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json"),
    };

    private static object FigmaVersion(string versionId, string passcode = WebhookApiFactory.FigmaPasscode) => new
    {
        event_type = "FILE_VERSION_UPDATE",
        passcode,
        file_key = "AbC123xyz",
        file_name = "demo-design",
        version_id = versionId,
        label = "Login screens",
        description = "First draft",
        triggered_by = new { id = "1234", handle = "Some Designer" },
        timestamp = "2026-12-03T12:00:00Z",
        webhook_id = "55",
    };

    private static async Task<(Guid SquadId, Guid Me, Guid Mate, string Admin)> ProjectAsync(ApiFactory factory, HttpClient client, string student)
    {
        var admin = await client.AdminTokenAsync();
        var (squadId, me, _) = await InternTaskFlow.SquadAsync(client, student);
        var mate = (await (await client.GetAsync("/api/v1/interns/squad", student)).JsonAsync()).GetProperty("members").EnumerateArray()
            .Select(m => m.GetProperty("studentId").GetGuid()).First(id => id != me);
        var links = new object[]
        {
            new { studentId = me, kind = "GitHub", url = Repo },
            new { studentId = mate, kind = "Figma", url = FigmaUrl },
        };
        (await SendAsync(client, HttpMethod.Put, $"/api/v1/admin/squads/{squadId}/links", admin, new { links })).EnsureSuccessStatusCode();
        (await SendAsync(client, HttpMethod.Put, "/api/v1/student/accounts", student, new { githubUsername = "Hana-Dev" })).EnsureSuccessStatusCode();
        return (squadId, me, mate, admin);
    }

    private static async Task<JsonElement> ActivityAsync(HttpClient client, string student) =>
        await (await client.GetAsync("/api/v1/interns/squad/activity", student)).JsonAsync();

    /// <summary>What the webhooks of the test reported (the demo data has activity without an actor).</summary>
    private static List<JsonElement> Hooked(JsonElement activity) =>
        activity.GetProperty("items").EnumerateArray().Where(i => i.GetProperty("actor").ValueKind == JsonValueKind.String).ToList();

    [Fact]
    public async Task Github_hooks_need_the_secret_signature()
    {
        await using var factory = new WebhookApiFactory();
        var client = factory.CreateApiClient();

        Assert.Equal(HttpStatusCode.OK, (await client.SendAsync(GitHubHook("ping", new { zen = "Keep it simple." }))).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.SendAsync(GitHubHook("push", Push(("a1", "hana-dev")), secret: "wrong"))).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.SendAsync(GitHubHook("push", Push(("a1", "hana-dev")), secret: null))).StatusCode);

        // A server without the secret refuses every hook.
        await using var plain = new ApiFactory();
        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await plain.CreateApiClient().SendAsync(GitHubHook("push", Push(("a1", "hana-dev"))))).StatusCode);
    }

    [Fact]
    public async Task Commits_show_in_the_squad_activity_and_give_xp_up_to_the_daily_cap()
    {
        await using var factory = new WebhookApiFactory();
        var client = factory.CreateApiClient();
        var student = await client.LoginWithTrackAsync(trackCode: "FRONTEND");
        var (squadId, _, _, admin) = await ProjectAsync(factory, client, student);
        var before = (await ActivityAsync(client, student)).GetProperty("xpToday").GetInt32();

        // Twelve commits by the student (the GitHub login matches whatever its case) and one by someone else.
        var commits = Enumerable.Range(1, 12).Select(i => ($"sha{i:00}", "hana-dev")).Append(("stranger1", "someone-else")).ToArray();
        Assert.Equal(HttpStatusCode.OK, (await client.SendAsync(GitHubHook("push", Push(commits)))).StatusCode);

        var activity = await ActivityAsync(client, student);
        var items = Hooked(activity);
        Assert.Equal(13, items.Count);
        Assert.All(items, i => Assert.Equal("GitHub", i.GetProperty("source").GetString()));
        Assert.Equal("Commit sha12", items.First(i => i.GetProperty("url").GetString()!.EndsWith("sha12")).GetProperty("title").GetString());
        // 3 XP a commit, at most 10 commits a day.
        Assert.Equal(10, items.Count(i => i.GetProperty("xpAwarded").GetInt32() == 3));
        Assert.Equal(before + 30, activity.GetProperty("xpToday").GetInt32());
        var stranger = items.Single(i => i.GetProperty("actor").GetString() == "someone-else");
        Assert.Equal(JsonValueKind.Null, stranger.GetProperty("studentId").ValueKind);
        Assert.Equal(0, stranger.GetProperty("xpAwarded").GetInt32());

        // GitHub sends a delivery again: nothing is counted twice.
        (await client.SendAsync(GitHubHook("push", Push(commits)))).EnsureSuccessStatusCode();
        Assert.Equal(13, Hooked(await ActivityAsync(client, student)).Count);

        // The admin sees the same activity and owns the cap in the XP rules.
        var adminView = await (await client.GetAsync($"/api/v1/admin/squads/{squadId}/activity", admin)).JsonAsync();
        Assert.Equal(13, Hooked(adminView).Count);
        var rules = (await (await client.GetAsync("/api/v1/admin/xp-rules", admin)).JsonAsync()).EnumerateArray().ToList();
        var commitRule = rules.Single(r => r.GetProperty("reason").GetString() == "CommitPushed");
        Assert.Equal(3, commitRule.GetProperty("points").GetInt32());
        Assert.Equal(10, commitRule.GetProperty("dailyLimit").GetInt32());
    }

    [Fact]
    public async Task A_merged_pull_request_gives_xp_and_an_opened_one_is_only_shown()
    {
        await using var factory = new WebhookApiFactory();
        var client = factory.CreateApiClient();
        var student = await client.LoginWithTrackAsync(trackCode: "FRONTEND");
        var (_, me, _, _) = await ProjectAsync(factory, client, student);
        var before = (await ActivityAsync(client, student)).GetProperty("xpToday").GetInt32();

        (await client.SendAsync(GitHubHook("pull_request", PullRequest("opened", merged: false)))).EnsureSuccessStatusCode();
        (await client.SendAsync(GitHubHook("pull_request", PullRequest("closed", merged: true)))).EnsureSuccessStatusCode();
        (await client.SendAsync(GitHubHook("pull_request", PullRequest("closed", merged: true)))).EnsureSuccessStatusCode();

        var activity = await ActivityAsync(client, student);
        var items = Hooked(activity);
        Assert.Equal(2, items.Count);
        var merged = items.Single(i => i.GetProperty("kind").GetString() == "PullRequestMerged");
        Assert.Equal(me, merged.GetProperty("studentId").GetGuid());
        Assert.Equal(15, merged.GetProperty("xpAwarded").GetInt32());
        Assert.Equal(0, items.Single(i => i.GetProperty("kind").GetString() == "PullRequestOpened").GetProperty("xpAwarded").GetInt32());
        Assert.Equal(before + 15, activity.GetProperty("xpToday").GetInt32());
    }

    [Fact]
    public async Task A_saved_figma_version_gives_the_file_holder_xp_and_needs_the_passcode()
    {
        await using var factory = new WebhookApiFactory();
        var client = factory.CreateApiClient();
        var student = await client.LoginWithTrackAsync(trackCode: "FRONTEND");
        var (squadId, _, mate, admin) = await ProjectAsync(factory, client, student);

        Assert.Equal(HttpStatusCode.Unauthorized, (await client.SendAsync(FigmaHook(FigmaVersion("v1", passcode: "wrong")))).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.SendAsync(FigmaHook(new { event_type = "PING", passcode = WebhookApiFactory.FigmaPasscode }))).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.SendAsync(FigmaHook(FigmaVersion("v1")))).StatusCode);
        (await client.SendAsync(FigmaHook(FigmaVersion("v1")))).EnsureSuccessStatusCode();
        (await client.SendAsync(FigmaHook(new
        {
            event_type = "FILE_COMMENT",
            passcode = WebhookApiFactory.FigmaPasscode,
            file_key = "AbC123xyz",
            file_name = "demo-design",
            comment_id = "c9",
            comment = new[] { new { text = "Looks good" } },
            triggered_by = new { id = "1234", handle = "Some Designer" },
            timestamp = "2026-12-03T12:30:00Z",
        }))).EnsureSuccessStatusCode();

        var items = Hooked(await (await client.GetAsync($"/api/v1/admin/squads/{squadId}/activity", admin)).JsonAsync());
        Assert.Equal(2, items.Count);
        var version = items.Single(i => i.GetProperty("kind").GetString() == "FigmaVersion");
        Assert.Equal("Figma", version.GetProperty("source").GetString());
        // The only member with this file gets it: Figma sends a handle, not an e-mail.
        Assert.Equal(mate, version.GetProperty("studentId").GetGuid());
        Assert.Equal(5, version.GetProperty("xpAwarded").GetInt32());
        Assert.Equal("Login screens", version.GetProperty("title").GetString());
        Assert.Equal(0, items.Single(i => i.GetProperty("kind").GetString() == "FigmaComment").GetProperty("xpAwarded").GetInt32());
    }
}
