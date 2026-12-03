using System.Net;
using System.Text.Json;
using JuniorHub.Domain.Enums;
using JuniorHub.Domain.Interns;
using static JuniorHub.Tests.Api.TracksApiTests;

namespace JuniorHub.Tests.Api;

/// <summary>
/// The session and project pages show every member's links. Since 2 Dec 2026 the admin writes them (see
/// <see cref="ProjectAccessApiTests"/>); a member is ready with one.
/// </summary>
public sealed class WorkLinksApiTests
{
    [Fact]
    public async Task Members_see_the_squads_links_and_who_is_ready()
    {
        await using var factory = new ApiFactory();
        var client = factory.CreateApiClient();
        var token = await client.LoginWithTrackAsync();

        var squad = await (await client.GetAsync("/api/v1/interns/squad/links", token)).JsonAsync();
        Assert.True(squad.GetProperty("members").GetArrayLength() > 1);
        // Most teammates have links in the seed (21 Oct 2026), each with its access.
        var withLinks = squad.GetProperty("members").EnumerateArray().First(m => m.GetProperty("ready").GetBoolean());
        Assert.All(withLinks.GetProperty("links").EnumerateArray(), l => Assert.False(string.IsNullOrEmpty(l.GetProperty("access").GetString())));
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
