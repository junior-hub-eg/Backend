using System.Net;
using System.Text.Json;
using static JuniorHub.Tests.Api.TracksApiTests;

namespace JuniorHub.Tests.Api;

/// <summary>Decision of 21 Oct 2026: students book 1:1 or group sessions at their mentors' weekly times.</summary>
public sealed class MentorSessionsApiTests
{
    private const string Omar = "omar.khaled@juniorhub.demo"; // learns Frontend

    private static async Task<(HttpClient Client, string Omar, string Demo, Guid Sara)> SetUpAsync(ApiFactory factory)
    {
        var client = factory.CreateApiClient();
        var omar = await client.LoginForTokenAsync(Omar);
        var demo = await client.LoginWithTrackAsync(trackCode: "FRONTEND");
        var mentors = await (await client.GetAsync("/api/v1/mentors", omar)).JsonAsync();
        var sara = mentors.EnumerateArray().Single(m => m.GetProperty("fullName").GetString() == "Sara El-Masry").GetProperty("id").GetGuid();
        return (client, omar, demo, sara);
    }

    private static async Task<JsonElement> SlotsAsync(HttpClient client, string token, Guid mentor) =>
        (await (await client.GetAsync($"/api/v1/mentors/{mentor}/slots", token)).JsonAsync()).GetProperty("slots");

    private static Task<HttpResponseMessage> BookAsync(HttpClient client, string token, Guid mentor, DateTime startsUtc, string type) =>
        SendAsync(client, HttpMethod.Post, "/api/v1/student/sessions", token, new { mentorId = mentor, startsUtc, type });

    [Fact]
    public async Task A_one_to_one_session_takes_the_time_and_can_be_cancelled()
    {
        await using var factory = new ApiFactory();
        var (client, omar, demo, sara) = await SetUpAsync(factory);

        var slots = await SlotsAsync(client, omar, sara);
        Assert.True(slots.GetArrayLength() >= 4); // two evenings a week, three times each, for two weeks
        var first = slots[0].GetProperty("startsUtc").GetDateTime();

        var booked = await BookAsync(client, omar, sara, first, "OneToOne");
        Assert.Equal(HttpStatusCode.OK, booked.StatusCode);
        var session = await booked.JsonAsync();
        Assert.Equal("Sara El-Masry", session.GetProperty("mentor").GetProperty("fullName").GetString());

        var after = (await SlotsAsync(client, demo, sara))[0];
        Assert.False(after.GetProperty("oneToOneAvailable").GetBoolean());
        Assert.Equal(0, after.GetProperty("groupSpotsLeft").GetInt32());
        Assert.Equal("OneToOne", (await SlotsAsync(client, omar, sara))[0].GetProperty("bookedByMe").GetString());

        // Nobody else can take that time, alone or in a group.
        foreach (var type in new[] { "OneToOne", "Group" })
        {
            var taken = await BookAsync(client, demo, sara, first, type);
            Assert.Equal(HttpStatusCode.Conflict, taken.StatusCode);
            Assert.Equal("SESSION_TIME_TAKEN", (await taken.JsonAsync()).GetProperty("code").GetString());
        }

        var id = session.GetProperty("id").GetGuid();
        var mine = await (await client.GetAsync("/api/v1/student/sessions", omar)).JsonAsync();
        Assert.Contains(mine.EnumerateArray(), s => s.GetProperty("id").GetGuid() == id);

        var cancel = await SendAsync(client, HttpMethod.Delete, $"/api/v1/student/sessions/{session.GetProperty("id").GetGuid()}", omar);
        Assert.Equal(HttpStatusCode.OK, cancel.StatusCode);
        Assert.True((await SlotsAsync(client, demo, sara))[0].GetProperty("oneToOneAvailable").GetBoolean());
        Assert.DoesNotContain((await (await client.GetAsync("/api/v1/student/sessions", omar)).JsonAsync()).EnumerateArray(),
            s => s.GetProperty("id").GetGuid() == id);
    }

    [Fact]
    public async Task A_group_session_is_shared_until_it_is_full_but_never_with_a_one_to_one()
    {
        await using var factory = new ApiFactory();
        var (client, omar, demo, sara) = await SetUpAsync(factory);
        var first = (await SlotsAsync(client, omar, sara))[0].GetProperty("startsUtc").GetDateTime();

        Assert.Equal(HttpStatusCode.OK, (await BookAsync(client, omar, sara, first, "Group")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await BookAsync(client, demo, sara, first, "Group")).StatusCode);

        var slot = (await SlotsAsync(client, omar, sara))[0];
        Assert.Equal(3, slot.GetProperty("groupSpotsLeft").GetInt32());
        Assert.False(slot.GetProperty("oneToOneAvailable").GetBoolean());

        // The same student cannot be in two sessions at once.
        var twice = await BookAsync(client, omar, sara, first, "Group");
        Assert.Equal(HttpStatusCode.Conflict, twice.StatusCode);
    }

    [Fact]
    public async Task Only_the_mentors_times_and_the_students_tracks_can_be_booked()
    {
        await using var factory = new ApiFactory();
        var (client, omar, _, sara) = await SetUpAsync(factory);
        var first = (await SlotsAsync(client, omar, sara))[0].GetProperty("startsUtc").GetDateTime();

        var odd = await BookAsync(client, omar, sara, first.AddMinutes(17), "OneToOne");
        Assert.Equal(HttpStatusCode.BadRequest, odd.StatusCode);
        Assert.Equal("NOT_A_MENTOR_TIME", (await odd.JsonAsync()).GetProperty("code").GetString());

        var all = await (await client.GetAsync("/api/v1/mentors?all=true", omar)).JsonAsync();
        var gaming = all.EnumerateArray().First(m => m.GetProperty("trackCode").GetString() == "GAMING").GetProperty("id").GetGuid();
        var gamingTime = (await SlotsAsync(client, omar, gaming))[0].GetProperty("startsUtc").GetDateTime();
        var other = await BookAsync(client, omar, gaming, gamingTime, "OneToOne");
        Assert.Equal(HttpStatusCode.Conflict, other.StatusCode);
        Assert.Equal("MENTOR_NOT_IN_YOUR_TRACKS", (await other.JsonAsync()).GetProperty("code").GetString());
    }
}
