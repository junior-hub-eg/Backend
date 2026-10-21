using System.Net;
using System.Text.Json;
using JuniorHub.Domain.Mentorship;
using JuniorHub.Infrastructure.Persistence;
using JuniorHub.Infrastructure.Seeding;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static JuniorHub.Tests.Api.TracksApiTests;

namespace JuniorHub.Tests.Api;

/// <summary>
/// A student learning Frontend with an old mentor of another track (from before mentors were per track) must never see
/// that mentor as theirs; they get a Frontend mentor.
/// </summary>
public sealed class MentorTrackMatchApiTests
{
    private const string Omar = "omar.khaled@juniorhub.demo";

    /// <summary>Omar's Frontend mentor is replaced by Nadia Hassan (Backend), a track he does not learn.</summary>
    private static async Task GiveOldBackendMentorAsync(ApiFactory factory)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<JuniorHubDbContext>();
        var omar = await db.Users.Where(u => u.Email == Omar).Select(u => u.Id).SingleAsync();
        foreach (var open in await db.MentorAssignments.Where(a => a.StudentId == omar && a.EndedUtc == null).ToListAsync())
            open.End(DateTime.UtcNow.AddDays(-1));
        var nadia = await db.Mentors.SingleAsync(m => m.FullName == "Nadia Hassan");
        db.MentorAssignments.Add(new MentorAssignment(omar, nadia.Id, nadia.TrackId, DateTime.UtcNow.AddDays(-1)));
        await db.SaveChangesAsync();
    }

    private static async Task<JsonElement> MyMentorAsync(HttpClient client, string token)
    {
        var response = await client.GetAsync("/api/v1/student/mentor", token);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.JsonAsync();
    }

    [Fact]
    public async Task A_mentor_of_a_track_the_student_does_not_learn_is_not_shown_and_startup_assigns_one_of_their_track()
    {
        await using var factory = new ApiFactory();
        var client = factory.CreateApiClient();
        var token = await client.LoginWithTrackAsync(Omar);
        await GiveOldBackendMentorAsync(factory);

        Assert.Equal(JsonValueKind.Null, (await MyMentorAsync(client, token)).GetProperty("current").ValueKind);
        var hub = await (await client.GetAsync("/api/v1/hub", token)).JsonAsync();
        Assert.Equal(JsonValueKind.Null, hub.GetProperty("mentorship").GetProperty("mentor").ValueKind);

        using (var scope = factory.Services.CreateScope())
            await ActivatorUtilities.CreateInstance<DemoDataService>(scope.ServiceProvider).AssignMissingMentorsAsync(CancellationToken.None);

        var current = (await MyMentorAsync(client, token)).GetProperty("current").GetProperty("mentor");
        Assert.Equal("FRONTEND", current.GetProperty("trackCode").GetString());
        hub = await (await client.GetAsync("/api/v1/hub", token)).JsonAsync();
        Assert.Equal(current.GetProperty("fullName").GetString(), hub.GetProperty("mentorship").GetProperty("mentor").GetProperty("fullName").GetString());
    }

    [Fact]
    public async Task Choosing_the_same_track_again_assigns_a_mentor_when_there_is_none_in_it()
    {
        await using var factory = new ApiFactory();
        var client = factory.CreateApiClient();
        var token = await client.LoginWithTrackAsync(Omar);
        await GiveOldBackendMentorAsync(factory);

        (await SendAsync(client, HttpMethod.Put, "/api/v1/student/track", token, new { trackCode = "FRONTEND" })).EnsureSuccessStatusCode();

        Assert.Equal("FRONTEND", (await MyMentorAsync(client, token)).GetProperty("current").GetProperty("mentor").GetProperty("trackCode").GetString());
    }
}
