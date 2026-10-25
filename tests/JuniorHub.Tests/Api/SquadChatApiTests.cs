using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.SignalR.Client;
using static JuniorHub.Tests.Api.TracksApiTests;

namespace JuniorHub.Tests.Api;

/// <summary>
/// Decisions of 22 Oct 2026: the team page has a group chat for the whole squad and its monitor, and a private chat with
/// the monitor or any teammate. Each chat shows its unread count and the last 50 messages, with older ones on request.
/// New messages reach open pages through the live channel (/hubs/live, "ChatMessage").
/// </summary>
public sealed class SquadChatApiTests
{
    private const string Omar = "omar.khaled@juniorhub.demo";
    private const string Nour = "nour.hassan@juniorhub.demo";
    private const string OtherSquad = "hana.magdy@juniorhub.demo";
    private static readonly TimeSpan Within = LiveReady.Within;

    private static async Task<JsonElement> PostAsync(HttpClient client, string token, Guid? with, string body)
    {
        var response = await SendAsync(client, HttpMethod.Post, "/api/v1/interns/chat/messages", token, new { with, body });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.JsonAsync();
    }

    private static async Task<JsonElement> MessagesAsync(HttpClient client, string token, Guid? with = null, string? before = null)
    {
        var query = new List<string>();
        if (with is { } id) query.Add($"with={id}");
        if (before is not null) query.Add($"before={Uri.EscapeDataString(before)}");
        var response = await client.GetAsync("/api/v1/interns/chat/messages" + (query.Count > 0 ? "?" + string.Join('&', query) : ""), token);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.JsonAsync();
    }

    private static async Task<JsonElement> ThreadAsync(HttpClient client, string token, Guid? with)
    {
        var threads = await (await client.GetAsync("/api/v1/interns/chat/threads", token)).JsonAsync();
        return threads.GetProperty("threads").EnumerateArray().Single(t =>
            with is { } id ? t.GetProperty("with").ValueKind == JsonValueKind.String && t.GetProperty("with").GetGuid() == id
                : t.GetProperty("with").ValueKind == JsonValueKind.Null);
    }

    private static async Task<Guid> IdOfAsync(HttpClient client, string token) =>
        (await (await client.GetAsync("/api/v1/interns/squad", token)).JsonAsync()).GetProperty("members").EnumerateArray()
            .Single(m => m.GetProperty("isMe").GetBoolean()).GetProperty("studentId").GetGuid();

    private static HubConnection Connect(ApiFactory factory, string token) =>
        new HubConnectionBuilder()
            .WithUrl(new Uri(factory.Server.BaseAddress, "hubs/live"), options =>
            {
                options.HttpMessageHandlerFactory = _ => factory.Server.CreateHandler();
                options.Transports = HttpTransportType.LongPolling;
                options.AccessTokenProvider = () => Task.FromResult<string?>(token);
            })
            .Build();

    [Fact]
    public async Task The_threads_are_the_squad_group_the_monitor_and_each_teammate()
    {
        await using var factory = new ApiFactory();
        var client = factory.CreateApiClient();
        var token = await client.LoginWithTrackAsync();

        var squad = await (await client.GetAsync("/api/v1/interns/squad", token)).JsonAsync();
        var threads = (await (await client.GetAsync("/api/v1/interns/chat/threads", token)).JsonAsync()).GetProperty("threads").EnumerateArray().ToList();

        Assert.Equal("Group", threads[0].GetProperty("kind").GetString());
        Assert.Equal(squad.GetProperty("name").GetString(), threads[0].GetProperty("name").GetString());
        var monitor = threads.Single(t => t.GetProperty("kind").GetString() == "Monitor");
        Assert.Equal(squad.GetProperty("monitor").GetProperty("id").GetGuid(), monitor.GetProperty("with").GetGuid());
        // Every teammate but me.
        Assert.Equal(squad.GetProperty("members").GetArrayLength() - 1, threads.Count(t => t.GetProperty("kind").GetString() == "Teammate"));
        Assert.All(threads, t => Assert.Equal(0, t.GetProperty("unread").GetInt32()));
    }

    [Fact]
    public async Task A_group_message_reaches_every_teammate_and_counts_as_unread_until_read()
    {
        await using var factory = new ApiFactory();
        var client = factory.CreateApiClient();
        var me = await client.LoginWithTrackAsync();
        var omar = await client.LoginWithTrackAsync(Omar);
        var outsider = await client.LoginWithTrackAsync(OtherSquad);

        var sent = await PostAsync(client, me, null, "  Stand-up at 5?  ");
        Assert.Equal("Stand-up at 5?", sent.GetProperty("body").GetString());
        Assert.True(sent.GetProperty("isMine").GetBoolean());
        Assert.Equal(JsonValueKind.Null, sent.GetProperty("with").ValueKind);

        var seen = (await MessagesAsync(client, omar)).GetProperty("messages").EnumerateArray().Last();
        Assert.Equal("Stand-up at 5?", seen.GetProperty("body").GetString());
        Assert.False(seen.GetProperty("isMine").GetBoolean());
        Assert.Equal("Mohammed Yasser", seen.GetProperty("senderName").GetString());

        Assert.Equal(1, (await ThreadAsync(client, omar, null)).GetProperty("unread").GetInt32());
        Assert.Equal(0, (await ThreadAsync(client, me, null)).GetProperty("unread").GetInt32());
        Assert.Equal("Stand-up at 5?", (await ThreadAsync(client, omar, null)).GetProperty("lastMessage").GetProperty("body").GetString());

        Assert.Equal(HttpStatusCode.NoContent, (await SendAsync(client, HttpMethod.Post, "/api/v1/interns/chat/read", omar, new { with = (Guid?)null })).StatusCode);
        Assert.Equal(0, (await ThreadAsync(client, omar, null)).GetProperty("unread").GetInt32());

        // Another squad never sees it.
        Assert.DoesNotContain((await MessagesAsync(client, outsider)).GetProperty("messages").EnumerateArray(),
            m => m.GetProperty("body").GetString() == "Stand-up at 5?");
    }

    [Fact]
    public async Task A_private_message_is_seen_only_by_the_two_of_them()
    {
        await using var factory = new ApiFactory();
        var client = factory.CreateApiClient();
        var me = await client.LoginWithTrackAsync();
        var omar = await client.LoginWithTrackAsync(Omar);
        var nour = await client.LoginWithTrackAsync(Nour);
        var myId = await IdOfAsync(client, me);
        var omarId = await IdOfAsync(client, omar);

        var sent = await PostAsync(client, me, omarId, "Can you check my API call?");
        Assert.Equal(omarId, sent.GetProperty("with").GetGuid());

        var omarSees = (await MessagesAsync(client, omar, myId)).GetProperty("messages").EnumerateArray().Single();
        Assert.Equal("Can you check my API call?", omarSees.GetProperty("body").GetString());
        Assert.Equal(1, (await ThreadAsync(client, omar, myId)).GetProperty("unread").GetInt32());
        Assert.Equal(0, (await ThreadAsync(client, omar, null)).GetProperty("unread").GetInt32());

        Assert.Empty((await MessagesAsync(client, nour, myId)).GetProperty("messages").EnumerateArray());
        Assert.Empty((await MessagesAsync(client, me)).GetProperty("messages").EnumerateArray());
    }

    [Fact]
    public async Task Students_can_write_to_their_monitor_but_not_to_someone_outside_the_squad()
    {
        await using var factory = new ApiFactory();
        var client = factory.CreateApiClient();
        var me = await client.LoginWithTrackAsync();
        var outsider = await client.LoginWithTrackAsync(OtherSquad);
        var monitorId = (await (await client.GetAsync("/api/v1/interns/squad", me)).JsonAsync()).GetProperty("monitor").GetProperty("id").GetGuid();
        var outsiderId = await IdOfAsync(client, outsider);

        await PostAsync(client, me, monitorId, "Is our plan OK?");
        Assert.Single((await MessagesAsync(client, me, monitorId)).GetProperty("messages").EnumerateArray());

        var stranger = await SendAsync(client, HttpMethod.Post, "/api/v1/interns/chat/messages", me, new { with = outsiderId, body = "Hi" });
        Assert.Equal(HttpStatusCode.NotFound, stranger.StatusCode);
        Assert.Equal("CHAT_NOT_FOUND", (await stranger.JsonAsync()).GetProperty("code").GetString());
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/api/v1/interns/chat/messages?with={outsiderId}", me)).StatusCode);
    }

    [Theory]
    [InlineData("   ")]
    [InlineData(null)]
    public async Task An_empty_message_is_refused(string? body)
    {
        await using var factory = new ApiFactory();
        var client = factory.CreateApiClient();
        var me = await client.LoginWithTrackAsync();

        var response = await SendAsync(client, HttpMethod.Post, "/api/v1/interns/chat/messages", me, new { body });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task A_message_is_up_to_1000_characters()
    {
        await using var factory = new ApiFactory();
        var client = factory.CreateApiClient();
        var me = await client.LoginWithTrackAsync();

        await PostAsync(client, me, null, new string('a', 1000));
        var tooLong = await SendAsync(client, HttpMethod.Post, "/api/v1/interns/chat/messages", me, new { body = new string('a', 1001) });

        Assert.Equal(HttpStatusCode.BadRequest, tooLong.StatusCode);
    }

    [Fact]
    public async Task The_chat_shows_the_last_50_messages_and_older_ones_on_request()
    {
        await using var factory = new ApiFactory();
        var client = factory.CreateApiClient();
        var me = await client.LoginWithTrackAsync();
        for (var i = 1; i <= 55; i++) await PostAsync(client, me, null, $"Message {i}");

        var latest = await MessagesAsync(client, me);
        var page = latest.GetProperty("messages").EnumerateArray().ToList();
        Assert.Equal(50, page.Count);
        Assert.True(latest.GetProperty("hasMore").GetBoolean());
        Assert.Equal("Message 6", page[0].GetProperty("body").GetString());
        Assert.Equal("Message 55", page[^1].GetProperty("body").GetString());

        var older = await MessagesAsync(client, me, before: page[0].GetProperty("sentUtc").GetString());
        Assert.Equal(["Message 1", "Message 2", "Message 3", "Message 4", "Message 5"],
            older.GetProperty("messages").EnumerateArray().Select(m => m.GetProperty("body").GetString()));
        Assert.False(older.GetProperty("hasMore").GetBoolean());
    }

    [Fact]
    public async Task New_messages_reach_open_pages_live_and_private_ones_only_the_two_of_them()
    {
        await using var factory = new ApiFactory();
        var client = factory.CreateApiClient();
        var me = await client.LoginWithTrackAsync();
        var omar = await client.LoginWithTrackAsync(Omar);
        var nour = await client.LoginWithTrackAsync(Nour);
        var omarId = await IdOfAsync(client, omar);

        await using var omarPage = Connect(factory, omar);
        var omarHeard = new List<JsonElement>();
        var omarGotPrivate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        omarPage.On<JsonElement>("ChatMessage", m =>
        {
            lock (omarHeard) omarHeard.Add(m);
            if (m.GetProperty("recipientId").ValueKind == JsonValueKind.String) omarGotPrivate.TrySetResult();
        });
        await omarPage.StartLiveAsync();

        await using var nourPage = Connect(factory, nour);
        var nourGotGroup = new TaskCompletionSource<JsonElement>(TaskCreationOptions.RunContinuationsAsynchronously);
        var nourGotPrivate = false;
        nourPage.On<JsonElement>("ChatMessage", m =>
        {
            if (m.GetProperty("recipientId").ValueKind == JsonValueKind.Null) nourGotGroup.TrySetResult(m);
            else nourGotPrivate = true;
        });
        await nourPage.StartLiveAsync();

        await PostAsync(client, me, omarId, "Just for you");
        await PostAsync(client, me, null, "For everyone");

        await omarGotPrivate.Task.WaitAsync(Within);
        var group = await nourGotGroup.Task.WaitAsync(Within);
        Assert.Equal("For everyone", group.GetProperty("body").GetString());
        Assert.Equal("Mohammed Yasser", group.GetProperty("senderName").GetString());
        Assert.False(nourGotPrivate);
    }
}
