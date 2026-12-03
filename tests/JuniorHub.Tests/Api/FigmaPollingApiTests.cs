using System.Text.Json;
using JuniorHub.Application.Interns;
using JuniorHub.Domain.Enums;
using JuniorHub.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using static JuniorHub.Tests.Api.TracksApiTests;

namespace JuniorHub.Tests.Api;

/// <summary>What the fake Figma API answers, per file key, and which files were asked for.</summary>
public sealed class FakeFigmaApi : IFigmaApi
{
    public bool IsConfigured { get; set; } = true;
    public Dictionary<string, List<FigmaVersionInfo>> Versions { get; } = [];
    public Dictionary<string, List<FigmaCommentInfo>> Comments { get; } = [];
    public HashSet<string> Failing { get; } = [];
    public List<string> Asked { get; } = [];

    public Task<IReadOnlyList<FigmaVersionInfo>?> GetVersionsAsync(string fileKey, CancellationToken cancellationToken)
    {
        Asked.Add(fileKey);
        return Task.FromResult<IReadOnlyList<FigmaVersionInfo>?>(Failing.Contains(fileKey) ? null : Versions.GetValueOrDefault(fileKey) ?? []);
    }

    public Task<IReadOnlyList<FigmaCommentInfo>?> GetCommentsAsync(string fileKey, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<FigmaCommentInfo>?>(Failing.Contains(fileKey) ? null : Comments.GetValueOrDefault(fileKey) ?? []);
}

public sealed class FigmaPollingApiFactory : ApiFactory
{
    public FakeFigmaApi Figma { get; } = new();

    protected override void ConfigureTestServices(IServiceCollection services)
    {
        services.RemoveAll<IFigmaApi>();
        services.AddSingleton<IFigmaApi>(Figma);
    }
}

/// <summary>
/// 3 Dec 2026: Figma webhooks need a paid Figma plan, so the server reads each running squad's Figma file through the
/// Figma API on a schedule instead. Named versions and comments are recorded once, like a webhook delivery would, and a
/// named version gives the file holder XP.
/// </summary>
public sealed class FigmaPollingApiTests
{
    private const string FileKey = "PoLL123key";
    private const string FigmaUrl = $"https://www.figma.com/design/{FileKey}/squad-design";

    private static async Task<(Guid SquadId, Guid Mate, string Admin)> ProjectAsync(HttpClient client, string student)
    {
        var admin = await client.AdminTokenAsync();
        var (squadId, me, _) = await InternTaskFlow.SquadAsync(client, student);
        var mate = (await (await client.GetAsync("/api/v1/interns/squad", student)).JsonAsync()).GetProperty("members").EnumerateArray()
            .Select(m => m.GetProperty("studentId").GetGuid()).First(id => id != me);
        var links = new object[] { new { studentId = mate, kind = "Figma", url = FigmaUrl } };
        (await SendAsync(client, HttpMethod.Put, $"/api/v1/admin/squads/{squadId}/links", admin, new { links })).EnsureSuccessStatusCode();
        return (squadId, mate, admin);
    }

    private static async Task<int> PollAsync(ApiFactory factory)
    {
        using var scope = factory.Services.CreateScope();
        return (await scope.ServiceProvider.GetRequiredService<FigmaPollJob>().RunAsync(CancellationToken.None)).Recorded;
    }

    private static List<JsonElement> FigmaItems(JsonElement activity) =>
        activity.GetProperty("items").EnumerateArray().Where(i => i.GetProperty("source").GetString() == "Figma"
            && i.GetProperty("url").GetString()?.Contains(FileKey) == true).ToList();

    [Fact]
    public async Task Named_versions_and_comments_are_recorded_once_and_the_file_holder_gets_xp()
    {
        await using var factory = new FigmaPollingApiFactory();
        var client = factory.CreateApiClient();
        var student = await client.LoginWithTrackAsync(trackCode: "FRONTEND");
        var (squadId, mate, admin) = await ProjectAsync(client, student);

        var at = DateTime.UtcNow.AddMinutes(-30);
        factory.Figma.Versions[FileKey] =
        [
            new("101", "Login screens", "First pass", "Some Designer", at),
            // An autosave has no name: Figma's own webhook ignores it too.
            new("102", null, null, "Some Designer", at.AddMinutes(5)),
        ];
        factory.Figma.Comments[FileKey] = [new("c1", "Make the button bigger", "Sara", at.AddMinutes(10))];

        Assert.Equal(2, await PollAsync(factory));
        Assert.Equal(0, await PollAsync(factory));

        var items = FigmaItems(await (await client.GetAsync($"/api/v1/admin/squads/{squadId}/activity", admin)).JsonAsync());
        Assert.Equal(2, items.Count);
        var version = items.Single(i => i.GetProperty("kind").GetString() == "FigmaVersion");
        Assert.Equal("Login screens", version.GetProperty("title").GetString());
        Assert.Equal(mate, version.GetProperty("studentId").GetGuid());
        Assert.True(version.GetProperty("xpAwarded").GetInt32() > 0);
        var comment = items.Single(i => i.GetProperty("kind").GetString() == "FigmaComment");
        Assert.Equal("Make the button bigger", comment.GetProperty("title").GetString());
        Assert.Equal(0, comment.GetProperty("xpAwarded").GetInt32());
    }

    [Fact]
    public async Task A_webhook_delivery_and_a_poll_of_the_same_version_count_once()
    {
        await using var factory = new FigmaPollingApiFactory();
        var client = factory.CreateApiClient();
        var student = await client.LoginWithTrackAsync(trackCode: "FRONTEND");
        var (squadId, _, admin) = await ProjectAsync(client, student);

        using (var scope = factory.Services.CreateScope())
        {
            var recorder = scope.ServiceProvider.GetRequiredService<RecordWorkActivityHandler>();
            await recorder.FigmaAsync(FileKey,
                [new WorkEvent(WorkActivityKind.FigmaVersion, "version:201", "Home page", FigmaUrl, "Some Designer", DateTime.UtcNow)],
                CancellationToken.None);
        }
        factory.Figma.Versions[FileKey] = [new("201", "Home page", null, "Some Designer", DateTime.UtcNow)];

        Assert.Equal(0, await PollAsync(factory));
        Assert.Single(FigmaItems(await (await client.GetAsync($"/api/v1/admin/squads/{squadId}/activity", admin)).JsonAsync()));
    }

    [Fact]
    public async Task Only_running_squads_are_read_and_a_failing_file_does_not_stop_the_others()
    {
        await using var factory = new FigmaPollingApiFactory();
        var client = factory.CreateApiClient();
        var student = await client.LoginWithTrackAsync(trackCode: "FRONTEND");
        var (squadId, _, _) = await ProjectAsync(client, student);

        // Every Figma file of a finished squad is left alone; the others are asked for once each.
        List<string> finishedKeys, runningKeys;
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<JuniorHubDbContext>();
            var links = await (
                from l in db.SquadWorkLinks
                where l.Kind == WorkLinkKind.Figma
                join s in db.Squads on l.SquadId equals s.Id
                select new { l.Url, s.ProjectStatus }).ToListAsync();
            finishedKeys = links.Where(l => l.ProjectStatus == ProjectStatus.Completed)
                .Select(l => FigmaFile.TryParseKey(l.Url, out var k) ? k : "").Where(k => k.Length > 0).ToList();
            runningKeys = links.Where(l => l.ProjectStatus != ProjectStatus.Completed)
                .Select(l => FigmaFile.TryParseKey(l.Url, out var k) ? k : "").Where(k => k.Length > 0).Distinct().ToList();
        }
        Assert.Contains(FileKey, runningKeys);
        foreach (var key in runningKeys.Where(k => k != FileKey)) factory.Figma.Failing.Add(key);
        factory.Figma.Versions[FileKey] = [new("301", "Profile page", null, "Some Designer", DateTime.UtcNow)];

        Assert.Equal(1, await PollAsync(factory));
        Assert.Equal(runningKeys.OrderBy(k => k), factory.Figma.Asked.Distinct().OrderBy(k => k));
        Assert.DoesNotContain(factory.Figma.Asked, k => finishedKeys.Contains(k) && !runningKeys.Contains(k));
        Assert.Equal(factory.Figma.Asked.Count, factory.Figma.Asked.Distinct().Count());
    }

    [Fact]
    public async Task Without_a_figma_token_nothing_is_read()
    {
        await using var factory = new FigmaPollingApiFactory();
        factory.Figma.IsConfigured = false;
        var client = factory.CreateApiClient();
        var student = await client.LoginWithTrackAsync(trackCode: "FRONTEND");
        await ProjectAsync(client, student);
        factory.Figma.Versions[FileKey] = [new("401", "Ignored", null, "Some Designer", DateTime.UtcNow)];

        Assert.Equal(0, await PollAsync(factory));
        Assert.Empty(factory.Figma.Asked);
    }
}
