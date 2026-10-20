using System.Text.Json;

namespace JuniorHub.Tests.Api;

/// <summary>Decision of 21 Oct 2026: each squad has a monitor, a mentor picked at random to supervise the project.</summary>
public sealed class SquadMonitorApiTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private readonly HttpClient _client = factory.CreateApiClient();

    [Fact]
    public async Task The_squad_shows_its_monitor_on_the_squad_and_session_pages()
    {
        var token = await _client.LoginWithTrackAsync();

        var squad = await (await _client.GetAsync("/api/v1/interns/squad", token)).JsonAsync();
        var monitor = squad.GetProperty("monitor");
        Assert.Equal(JsonValueKind.Object, monitor.ValueKind);
        Assert.False(string.IsNullOrWhiteSpace(monitor.GetProperty("fullName").GetString()));

        // The monitor is one of the mentors.
        var mentors = await (await _client.GetAsync("/api/v1/mentors?all=true", token)).JsonAsync();
        Assert.Contains(mentors.EnumerateArray(), m => m.GetProperty("id").GetGuid() == monitor.GetProperty("id").GetGuid());

        var links = await (await _client.GetAsync("/api/v1/interns/squad/links", token)).JsonAsync();
        Assert.Equal(monitor.GetProperty("id").GetGuid(), links.GetProperty("monitor").GetProperty("id").GetGuid());
    }

}
