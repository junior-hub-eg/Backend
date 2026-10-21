using System.Net;
using System.Text.Json;
using JuniorHub.Domain.Enums;
using JuniorHub.Domain.Interns;
using static JuniorHub.Tests.Api.TracksApiTests;

namespace JuniorHub.Tests.Api;

/// <summary>The session and project pages: each member shares any number of links of any kind, and is ready with one.</summary>
public sealed class WorkLinksApiTests
{
    private static JsonElement Me(JsonElement squad) => squad.GetProperty("members").EnumerateArray().Single(m => m.GetProperty("isMe").GetBoolean());

    [Fact]
    public async Task Members_share_several_links_of_any_kind_and_are_ready_with_one()
    {
        await using var factory = new ApiFactory();
        var client = factory.CreateApiClient();
        var token = await client.LoginWithTrackAsync();

        var squad = await (await client.GetAsync("/api/v1/interns/squad/links", token)).JsonAsync();
        Assert.True(squad.GetProperty("members").GetArrayLength() > 1);
        // The demo student has not shared yet; most teammates have (seed of 21 Oct 2026).
        Assert.False(Me(squad).GetProperty("ready").GetBoolean());
        Assert.Contains(squad.GetProperty("members").EnumerateArray(), m => m.GetProperty("ready").GetBoolean());
        Assert.NotEmpty(Me(squad).GetProperty("kinds").EnumerateArray()); // suggestions for the role

        var links = new object[]
        {
            new { kind = "Figma", url = "https://www.figma.com/design/abc/Junior-Hub" },
            new { kind = "GitHub", url = "https://github.com/junior-hub-eg/demo" },
            new { kind = "LiveSite", url = "https://demo-project.vercel.app" },
            new { kind = "Standup", url = "https://meet.google.com/abc-defg-hij" },
            new { kind = "Grooming", url = "https://us02web.zoom.us/j/123456789" },
            new { kind = "Other", url = "https://docs.example.com/plan" },
        };
        var saved = await SendAsync(client, HttpMethod.Put, "/api/v1/interns/squad/links", token, new { links });
        Assert.Equal(HttpStatusCode.OK, saved.StatusCode);
        var me = Me(await saved.JsonAsync());
        Assert.True(me.GetProperty("ready").GetBoolean());
        Assert.Equal(["Figma", "GitHub", "LiveSite", "Standup", "Grooming", "Other"], me.GetProperty("links").EnumerateArray().Select(l => l.GetProperty("kind").GetString()));

        // Saving again replaces the list; an empty list removes every link.
        var two = await SendAsync(client, HttpMethod.Put, "/api/v1/interns/squad/links", token, new { links = links.Take(2) });
        Assert.Equal(2, Me(await two.JsonAsync()).GetProperty("links").GetArrayLength());
        var none = await SendAsync(client, HttpMethod.Put, "/api/v1/interns/squad/links", token, new { links = Array.Empty<object>() });
        Assert.False(Me(await none.JsonAsync()).GetProperty("ready").GetBoolean());
    }

    [Fact]
    public async Task A_wrong_address_or_too_many_links_are_refused()
    {
        await using var factory = new ApiFactory();
        var client = factory.CreateApiClient();
        var token = await client.LoginWithTrackAsync();

        var notHttps = await SendAsync(client, HttpMethod.Put, "/api/v1/interns/squad/links", token, new { links = new[] { new { kind = "Other", url = "http://example.com" } } });
        Assert.Equal(HttpStatusCode.BadRequest, notHttps.StatusCode);
        Assert.Equal("VALIDATION_FAILED", (await notHttps.JsonAsync()).GetProperty("code").GetString());

        var notFigma = await SendAsync(client, HttpMethod.Put, "/api/v1/interns/squad/links", token, new { links = new[] { new { kind = "Figma", url = "https://example.com/x" } } });
        Assert.Equal(HttpStatusCode.BadRequest, notFigma.StatusCode);

        var many = Enumerable.Range(1, SquadWorkLink.MaxPerMember + 1).Select(i => new { kind = "Other", url = $"https://example.com/{i}" });
        Assert.Equal(HttpStatusCode.BadRequest, (await SendAsync(client, HttpMethod.Put, "/api/v1/interns/squad/links", token, new { links = many })).StatusCode);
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
    [InlineData(WorkLinkKind.Standup, "https://meet.google.com/abc-defg-hij", true)]
    [InlineData(WorkLinkKind.Grooming, "http://zoom.us/j/123", false)]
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
