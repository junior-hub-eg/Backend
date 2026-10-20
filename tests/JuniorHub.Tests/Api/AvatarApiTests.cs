using System.Net;
using JuniorHub.Application.Students;
using static JuniorHub.Tests.Api.TracksApiTests;

namespace JuniorHub.Tests.Api;

public sealed class AvatarApiTests
{
    [Fact]
    public async Task A_student_chooses_an_avatar_and_it_shows_on_the_profile_and_to_the_squad()
    {
        await using var api = new ApiFactory();
        var client = api.CreateApiClient();
        var token = await client.LoginForTokenAsync();

        var chosen = await SendAsync(client, HttpMethod.Put, "/api/v1/me/avatar", token, new { avatar = "girl-1-strong" });

        Assert.Equal(HttpStatusCode.OK, chosen.StatusCode);
        Assert.Equal("/images/avatars/girl-1-strong.webp", (await chosen.JsonAsync()).GetProperty("photoUrl").GetString());
        var me = await (await client.GetAsync("/api/v1/me", token)).JsonAsync();
        Assert.Equal("/images/avatars/girl-1-strong.webp", me.GetProperty("photoUrl").GetString());

        // Teammates see it on the squad.
        var squad = await (await client.GetAsync("/api/v1/interns/squad", await client.LoginForTokenAsync("omar.khaled@juniorhub.demo"))).JsonAsync();
        Assert.Contains(squad.GetProperty("members").EnumerateArray(),
            m => m.GetProperty("photoUrl").GetString() == "/images/avatars/girl-1-strong.webp");
    }

    [Theory]
    [InlineData("https://evil.example/x.png")]
    [InlineData("boy-laughing")] // the first catalogue, replaced by character + emotion
    [InlineData("boy-5-smile")]
    [InlineData("girl-1-angry")]
    [InlineData("mentors/man-1")]
    public async Task Only_the_avatars_of_the_catalogue_can_be_chosen(string avatar)
    {
        await using var api = new ApiFactory();
        var client = api.CreateApiClient();

        var response = await SendAsync(client, HttpMethod.Put, "/api/v1/me/avatar", await client.LoginForTokenAsync(), new { avatar });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("AVATAR_UNKNOWN", (await response.JsonAsync()).GetProperty("code").GetString());
    }

    [Fact]
    public void The_catalogue_is_every_young_character_with_every_emotion()
    {
        Assert.Equal(8 * 16, ChangeAvatarHandler.Avatars.Count);
        Assert.Equal(ChangeAvatarHandler.Avatars.Count, ChangeAvatarHandler.Avatars.Distinct().Count());
        Assert.Contains("boy-1-smile", ChangeAvatarHandler.Avatars);
        Assert.Contains("girl-4-in-love", ChangeAvatarHandler.Avatars);
    }
}
