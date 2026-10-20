using System.Net;
using System.Text.Json;
using JuniorHub.Domain.Enums;
using JuniorHub.Domain.Interns;
using static JuniorHub.Tests.Api.TracksApiTests;

namespace JuniorHub.Tests.Api;

/// <summary>The session page: each squad member shares the links of their role, and is ready once all are there.</summary>
public sealed class WorkLinksApiTests
{
    private static string LinkFor(string kind) => kind switch
    {
        "Figma" => "https://www.figma.com/design/abc/Junior-Hub",
        "GitHub" => "https://github.com/junior-hub-eg/demo",
        _ => "https://demo-project.vercel.app",
    };

    private static JsonElement Me(JsonElement squad) => squad.GetProperty("members").EnumerateArray().Single(m => m.GetProperty("isMe").GetBoolean());

    [Fact]
    public async Task Members_share_the_links_of_their_role_and_are_ready_when_all_are_there()
    {
        await using var factory = new ApiFactory();
        var client = factory.CreateApiClient();
        var token = await client.LoginWithTrackAsync();

        var squad = await (await client.GetAsync("/api/v1/interns/squad/links", token)).JsonAsync();
        Assert.True(squad.GetProperty("members").GetArrayLength() > 1);
        Assert.All(squad.GetProperty("members").EnumerateArray(), m => Assert.False(m.GetProperty("ready").GetBoolean()));
        var kinds = Me(squad).GetProperty("kinds").EnumerateArray().Select(k => k.GetString()!).ToList();

        var saved = await SendAsync(client, HttpMethod.Put, "/api/v1/interns/squad/links", token,
            new { links = kinds.Select(k => new { kind = k, url = LinkFor(k) }) });
        Assert.Equal(HttpStatusCode.OK, saved.StatusCode);
        var me = Me(await saved.JsonAsync());
        Assert.True(me.GetProperty("ready").GetBoolean());
        Assert.Equal(kinds, me.GetProperty("links").EnumerateArray().Select(l => l.GetProperty("kind").GetString()));

        // Teammates see the links on their page.
        var again = await (await client.GetAsync("/api/v1/interns/squad/links", token)).JsonAsync();
        Assert.True(Me(again).GetProperty("ready").GetBoolean());

        // An empty url removes the link.
        var removed = await SendAsync(client, HttpMethod.Put, "/api/v1/interns/squad/links", token, new { links = new[] { new { kind = kinds[0], url = "" } } });
        Assert.False(Me(await removed.JsonAsync()).GetProperty("ready").GetBoolean());
    }

    [Fact]
    public async Task Another_roles_link_or_a_wrong_address_is_refused()
    {
        await using var factory = new ApiFactory();
        var client = factory.CreateApiClient();
        var token = await client.LoginWithTrackAsync();
        var kinds = Me(await (await client.GetAsync("/api/v1/interns/squad/links", token)).JsonAsync())
            .GetProperty("kinds").EnumerateArray().Select(k => k.GetString()!).ToList();
        var other = Enum.GetNames<WorkLinkKind>().First(k => !kinds.Contains(k));

        var wrongKind = await SendAsync(client, HttpMethod.Put, "/api/v1/interns/squad/links", token, new { links = new[] { new { kind = other, url = LinkFor(other) } } });
        Assert.Equal(HttpStatusCode.BadRequest, wrongKind.StatusCode);

        var notHttps = await SendAsync(client, HttpMethod.Put, "/api/v1/interns/squad/links", token, new { links = new[] { new { kind = kinds[0], url = "http://example.com" } } });
        Assert.Equal(HttpStatusCode.BadRequest, notHttps.StatusCode);
        Assert.Equal("VALIDATION_FAILED", (await notHttps.JsonAsync()).GetProperty("code").GetString());
    }
}

public sealed class SquadWorkLinkTests
{
    [Theory]
    [InlineData(WorkLinkKind.Figma, "https://www.figma.com/design/abc", true)]
    [InlineData(WorkLinkKind.Figma, "https://figma.evil.com/abc", false)]
    [InlineData(WorkLinkKind.GitHub, "https://github.com/a/b", true)]
    [InlineData(WorkLinkKind.GitHub, "https://gitlab.com/a/b", false)]
    [InlineData(WorkLinkKind.LiveSite, "https://app.vercel.app", true)]
    [InlineData(WorkLinkKind.Api, "http://api.example.com", false)]
    [InlineData(WorkLinkKind.Demo, "not a link", false)]
    public void Links_are_https_and_figma_or_github_where_needed(WorkLinkKind kind, string url, bool valid) =>
        Assert.Equal(valid, SquadWorkLink.IsValid(kind, url));

    [Fact]
    public void Each_role_shares_its_own_links()
    {
        Assert.Equal([WorkLinkKind.Figma], SquadWorkLink.For(SquadRole.UIUX));
        Assert.Equal([WorkLinkKind.GitHub, WorkLinkKind.LiveSite], SquadWorkLink.For(SquadRole.Frontend));
        Assert.Equal([WorkLinkKind.GitHub, WorkLinkKind.Api], SquadWorkLink.For(SquadRole.Backend));
    }
}
