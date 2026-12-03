using System.Collections.Concurrent;
using System.Net;
using System.Text.Json;
using JuniorHub.Application.Interns;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using static JuniorHub.Tests.Api.TracksApiTests;

namespace JuniorHub.Tests.Api;

/// <summary>Records every GitHub call; answers with <see cref="Next"/> (Invited by default).</summary>
public sealed class FakeGitHub : IGitHubAccess
{
    public ConcurrentQueue<(string Owner, string Repo, string Username, RepoPermission Permission)> Calls { get; } = new();
    public RepoAccessResult Next { get; set; } = new(RepoAccessOutcome.Invited);

    public Task<RepoAccessResult> GrantAsync(string owner, string repo, string username, RepoPermission permission, CancellationToken cancellationToken)
    {
        Calls.Enqueue((owner, repo, username, permission));
        return Task.FromResult(Next);
    }
}

public sealed class GitHubApiFactory : ApiFactory
{
    public FakeGitHub GitHub { get; } = new();

    protected override void ConfigureTestServices(IServiceCollection services)
    {
        services.RemoveAll<IGitHubAccess>();
        services.AddSingleton<IGitHubAccess>(GitHub);
    }
}

/// <summary>
/// Decisions of 2 Dec 2026: the admin sets the project's links (GitHub repository in the Junior Hub organisation, Figma
/// file, live site) for each member; the student only gives their accounts (GitHub username, Figma e-mail). GitHub
/// access is an automatic invite; Figma access is shared by the admin by hand and marked here. When the project is
/// completed the student keeps read-only access to the repository.
/// </summary>
public sealed class ProjectAccessApiTests
{
    private static async Task<string> CodeAsync(HttpResponseMessage response) =>
        (await response.JsonAsync()).GetProperty("code").GetString()!;

    private static JsonElement Member(JsonElement links, Guid studentId) =>
        links.GetProperty("members").EnumerateArray().Single(m => m.GetProperty("studentId").GetGuid() == studentId);

    private static JsonElement Link(JsonElement member, string kind) =>
        member.GetProperty("links").EnumerateArray().First(l => l.GetProperty("kind").GetString() == kind);

    [Fact]
    public async Task Students_give_their_accounts_and_cannot_write_the_links()
    {
        await using var factory = new GitHubApiFactory();
        var client = factory.CreateApiClient();
        var student = await client.LoginWithTrackAsync(trackCode: "FRONTEND");

        var own = await SendAsync(client, HttpMethod.Put, "/api/v1/interns/squad/links", student,
            new { links = new[] { new { kind = "GitHub", url = "https://github.com/me/mine" } } });
        Assert.Equal(HttpStatusCode.Forbidden, own.StatusCode);
        Assert.Equal("LINKS_BY_ADMIN", await CodeAsync(own));

        Assert.Equal(HttpStatusCode.BadRequest, (await SendAsync(client, HttpMethod.Put, "/api/v1/student/accounts", student,
            new { githubUsername = "not a name!" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await SendAsync(client, HttpMethod.Put, "/api/v1/student/accounts", student,
            new { figmaEmail = "nope" })).StatusCode);

        var saved = await SendAsync(client, HttpMethod.Put, "/api/v1/student/accounts", student,
            new { githubUsername = "hana-dev", figmaEmail = "hana@example.com" });
        Assert.Equal(HttpStatusCode.OK, saved.StatusCode);
        var accounts = await (await client.GetAsync("/api/v1/student/accounts", student)).JsonAsync();
        Assert.Equal("hana-dev", accounts.GetProperty("githubUsername").GetString());
        Assert.Equal("hana@example.com", accounts.GetProperty("figmaEmail").GetString());

        // An empty value removes it; a missing one keeps it.
        (await SendAsync(client, HttpMethod.Put, "/api/v1/student/accounts", student, new { figmaEmail = "" })).EnsureSuccessStatusCode();
        accounts = await (await client.GetAsync("/api/v1/student/accounts", student)).JsonAsync();
        Assert.Equal("hana-dev", accounts.GetProperty("githubUsername").GetString());
        Assert.Equal(JsonValueKind.Null, accounts.GetProperty("figmaEmail").ValueKind);
    }

    [Fact]
    public async Task The_admin_sets_the_links_and_github_invites_the_member_once_they_give_their_username()
    {
        await using var factory = new GitHubApiFactory();
        var client = factory.CreateApiClient();
        var student = await client.LoginWithTrackAsync(trackCode: "FRONTEND");
        var admin = await client.AdminTokenAsync();
        var (squadId, me, monitorId) = await InternTaskFlow.SquadAsync(client, student);
        var monitor = await InternTaskFlow.MonitorTokenAsync(factory, client, monitorId);
        var mate = (await (await client.GetAsync("/api/v1/interns/squad", student)).JsonAsync()).GetProperty("members").EnumerateArray()
            .Select(m => m.GetProperty("studentId").GetGuid()).First(id => id != me);

        var links = new object[]
        {
            new { studentId = me, kind = "GitHub", url = "https://github.com/junior-hub-eg/demo-frontend" },
            new { studentId = me, kind = "LiveSite", url = "https://demo-frontend.vercel.app" },
            new { studentId = mate, kind = "Figma", url = "https://www.figma.com/design/abc/demo" },
        };
        var set = await SendAsync(client, HttpMethod.Put, $"/api/v1/admin/squads/{squadId}/links", admin, new { links });
        Assert.Equal(HttpStatusCode.OK, set.StatusCode);
        var mine = Member(await set.JsonAsync(), me);
        Assert.Equal(2, mine.GetProperty("links").GetArrayLength());
        // No GitHub username yet: the invite waits.
        Assert.Equal("Pending", Link(mine, "GitHub").GetProperty("access").GetString());
        Assert.Empty(factory.GitHub.Calls);

        // The student gives their username: the invite goes out at once.
        (await SendAsync(client, HttpMethod.Put, "/api/v1/student/accounts", student, new { githubUsername = "hana-dev" })).EnsureSuccessStatusCode();
        var call = Assert.Single(factory.GitHub.Calls);
        Assert.Equal(("junior-hub-eg", "demo-frontend", "hana-dev", RepoPermission.Write), call);
        var seen = await (await client.GetAsync("/api/v1/interns/squad/links", student)).JsonAsync();
        var myLinks = seen.GetProperty("members").EnumerateArray().Single(m => m.GetProperty("isMe").GetBoolean());
        Assert.Equal("Invited", Link(myLinks, "GitHub").GetProperty("access").GetString());

        // The admin sees it too, with the member's accounts.
        var view = await (await client.GetAsync($"/api/v1/admin/squads/{squadId}/links", admin)).JsonAsync();
        Assert.Equal("hana-dev", Member(view, me).GetProperty("githubUsername").GetString());
        Assert.Equal("Invited", Link(Member(view, me), "GitHub").GetProperty("access").GetString());
        Assert.Equal("None", Link(Member(view, mate), "Figma").GetProperty("access").GetString());

        // Wrong links are refused: not a repository, or someone outside the squad.
        Assert.Equal(HttpStatusCode.BadRequest, (await SendAsync(client, HttpMethod.Put, $"/api/v1/admin/squads/{squadId}/links", admin,
            new { links = new[] { new { studentId = me, kind = "GitHub", url = "https://github.com/junior-hub-eg" } } })).StatusCode);
        Assert.Equal("NOT_A_SQUAD_MEMBER", await CodeAsync(await SendAsync(client, HttpMethod.Put, $"/api/v1/admin/squads/{squadId}/links", admin,
            new { links = new[] { new { studentId = Guid.NewGuid(), kind = "LiveSite", url = "https://x.vercel.app" } } })));

        // Only the admin.
        Assert.Equal(HttpStatusCode.Forbidden, (await SendAsync(client, HttpMethod.Put, $"/api/v1/admin/squads/{squadId}/links", monitor, new { links })).StatusCode);
    }

    [Fact]
    public async Task The_admin_marks_figma_access_and_retries_a_failed_invite()
    {
        await using var factory = new GitHubApiFactory();
        var client = factory.CreateApiClient();
        var student = await client.LoginWithTrackAsync(trackCode: "FRONTEND");
        var admin = await client.AdminTokenAsync();
        var (squadId, me, _) = await InternTaskFlow.SquadAsync(client, student);
        (await SendAsync(client, HttpMethod.Put, "/api/v1/student/accounts", student, new { githubUsername = "hana-dev" })).EnsureSuccessStatusCode();

        factory.GitHub.Next = new(RepoAccessOutcome.Failed, "The repository was not found.");
        var set = await (await SendAsync(client, HttpMethod.Put, $"/api/v1/admin/squads/{squadId}/links", admin, new
        {
            links = new object[]
            {
                new { studentId = me, kind = "GitHub", url = "https://github.com/junior-hub-eg/missing" },
                new { studentId = me, kind = "Figma", url = "https://www.figma.com/design/abc/demo" },
            },
        })).JsonAsync();
        var github = Link(Member(set, me), "GitHub");
        Assert.Equal("Failed", github.GetProperty("access").GetString());
        Assert.Equal("The repository was not found.", github.GetProperty("accessNote").GetString());

        factory.GitHub.Next = new(RepoAccessOutcome.Granted);
        var synced = await (await SendAsync(client, HttpMethod.Post, $"/api/v1/admin/squads/{squadId}/links/sync", admin)).JsonAsync();
        Assert.Equal("Granted", Link(Member(synced, me), "GitHub").GetProperty("access").GetString());

        // Figma: the admin shares the file in Figma, then marks it here.
        var figma = Link(Member(synced, me), "Figma").GetProperty("id").GetGuid();
        var marked = await (await SendAsync(client, HttpMethod.Put, $"/api/v1/admin/links/{figma}/access", admin, new { granted = true })).JsonAsync();
        Assert.Equal("Granted", Link(Member(marked, me), "Figma").GetProperty("access").GetString());
        var unmarked = await (await SendAsync(client, HttpMethod.Put, $"/api/v1/admin/links/{figma}/access", admin, new { granted = false })).JsonAsync();
        Assert.Equal("None", Link(Member(unmarked, me), "Figma").GetProperty("access").GetString());

        // GitHub access comes from the invite, not by hand.
        var githubId = github.GetProperty("id").GetGuid();
        Assert.Equal("ACCESS_BY_INVITE", await CodeAsync(await SendAsync(client, HttpMethod.Put, $"/api/v1/admin/links/{githubId}/access", admin, new { granted = true })));
        Assert.Equal(HttpStatusCode.NotFound, (await SendAsync(client, HttpMethod.Put, $"/api/v1/admin/links/{Guid.NewGuid()}/access", admin, new { granted = true })).StatusCode);
    }

    [Fact]
    public async Task Without_github_connected_the_invite_waits()
    {
        await using var factory = new GitHubApiFactory();
        var client = factory.CreateApiClient();
        var student = await client.LoginWithTrackAsync(trackCode: "FRONTEND");
        var admin = await client.AdminTokenAsync();
        var (squadId, me, _) = await InternTaskFlow.SquadAsync(client, student);
        (await SendAsync(client, HttpMethod.Put, "/api/v1/student/accounts", student, new { githubUsername = "hana-dev" })).EnsureSuccessStatusCode();

        factory.GitHub.Next = new(RepoAccessOutcome.NotConfigured);
        var set = await (await SendAsync(client, HttpMethod.Put, $"/api/v1/admin/squads/{squadId}/links", admin,
            new { links = new[] { new { studentId = me, kind = "GitHub", url = "https://github.com/junior-hub-eg/demo" } } })).JsonAsync();
        var github = Link(Member(set, me), "GitHub");
        Assert.Equal("Pending", github.GetProperty("access").GetString());
        Assert.Contains("GitHub", github.GetProperty("accessNote").GetString());
    }

    [Fact]
    public async Task Submitting_no_longer_needs_links_and_a_completed_project_leaves_read_only_access()
    {
        await using var factory = new GitHubApiFactory();
        var client = factory.CreateApiClient();
        string[] members = [ApiFactory.DemoEmail, "omar.khaled@juniorhub.demo", "nour.hassan@juniorhub.demo", "youssef.adel@juniorhub.demo"];
        var tokens = new List<string> { await client.LoginWithTrackAsync(trackCode: "FRONTEND") };
        foreach (var email in members.Skip(1)) tokens.Add(await client.LoginForTokenAsync(email));
        var (squadId, me, monitorId) = await InternTaskFlow.SquadAsync(client, tokens[0]);
        var monitor = await InternTaskFlow.MonitorTokenAsync(factory, client, monitorId);
        var admin = await client.AdminTokenAsync();

        (await SendAsync(client, HttpMethod.Put, "/api/v1/student/accounts", tokens[0], new { githubUsername = "hana-dev" })).EnsureSuccessStatusCode();
        (await SendAsync(client, HttpMethod.Put, $"/api/v1/admin/squads/{squadId}/links", admin,
            new { links = new[] { new { studentId = me, kind = "GitHub", url = "https://github.com/junior-hub-eg/demo" } } })).EnsureSuccessStatusCode();

        await InternTaskFlow.AddDemoAsync(client, tokens[0]);
        foreach (var token in tokens)
        {
            await InternTaskFlow.FinishMyTasksAsync(client, token, monitor);
            Assert.Equal(HttpStatusCode.OK, (await SendAsync(client, HttpMethod.Post, "/api/v1/interns/project/submit", token)).StatusCode);
        }
        factory.GitHub.Calls.Clear();
        (await SendAsync(client, HttpMethod.Post, $"/api/v1/monitor/squads/{squadId}/review", monitor,
            new { decision = "Approved", feedback = "Well done." })).EnsureSuccessStatusCode();

        Assert.Contains(factory.GitHub.Calls, c => c is ("junior-hub-eg", "demo", "hana-dev", RepoPermission.Read));
        var view = await (await client.GetAsync($"/api/v1/admin/squads/{squadId}/links", admin)).JsonAsync();
        Assert.Equal("ReadOnly", Link(Member(view, me), "GitHub").GetProperty("access").GetString());
    }
}

public sealed class ProjectAccessRulesTests
{
    [Theory]
    [InlineData("https://github.com/junior-hub-eg/demo", "junior-hub-eg", "demo")]
    [InlineData("https://github.com/junior-hub-eg/demo.git", "junior-hub-eg", "demo")]
    [InlineData("https://github.com/junior-hub-eg/demo/tree/main/src", "junior-hub-eg", "demo")]
    public void A_repository_link_gives_its_owner_and_name(string url, string owner, string repo)
    {
        Assert.True(GitHubRepo.TryParse(url, out var o, out var r));
        Assert.Equal((owner, repo), (o, r));
    }

    [Theory]
    [InlineData("https://github.com/junior-hub-eg")]
    [InlineData("https://gitlab.com/a/b")]
    [InlineData("http://github.com/a/b")]
    public void Other_links_are_not_repositories(string url) => Assert.False(GitHubRepo.TryParse(url, out _, out _));

    [Theory]
    [InlineData("hana-dev", true)]
    [InlineData("a", true)]
    [InlineData("-hana", false)]
    [InlineData("hana--dev", false)]
    [InlineData("hana dev", false)]
    [InlineData("a123456789012345678901234567890123456789", false)]
    public void Github_usernames_follow_githubs_rule(string name, bool valid) =>
        Assert.Equal(valid, JuniorHub.Domain.People.Student.IsValidGithubUsername(name));

    [Fact]
    public void The_app_token_is_an_rs256_jwt_signed_with_the_apps_key()
    {
        using var rsa = System.Security.Cryptography.RSA.Create(2048);
        var settings = new JuniorHub.Infrastructure.Interns.GitHubOptions { AppId = "12345", InstallationId = "9", PrivateKey = rsa.ExportRSAPrivateKeyPem() };
        var now = DateTimeOffset.UtcNow;
        var jwt = JuniorHub.Infrastructure.Interns.GitHubAppAccess.AppJwt(settings, now).Split('.');
        Assert.Equal(3, jwt.Length);

        static byte[] Decode(string s) => Convert.FromBase64String(s.Replace('-', '+').Replace('_', '/').PadRight(s.Length + (4 - s.Length % 4) % 4, '='));
        var payload = JsonDocument.Parse(Decode(jwt[1])).RootElement;
        Assert.Equal("12345", payload.GetProperty("iss").GetString());
        Assert.True(payload.GetProperty("exp").GetInt64() - payload.GetProperty("iat").GetInt64() <= 600);
        Assert.True(rsa.VerifyData(System.Text.Encoding.ASCII.GetBytes($"{jwt[0]}.{jwt[1]}"), Decode(jwt[2]),
            System.Security.Cryptography.HashAlgorithmName.SHA256, System.Security.Cryptography.RSASignaturePadding.Pkcs1));
    }
}
