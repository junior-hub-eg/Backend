using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using JuniorHub.Domain.Chat;
using JuniorHub.Domain.Interns;
using JuniorHub.Domain.Mentorship;
using JuniorHub.Infrastructure.Persistence;
using JuniorHub.Infrastructure.Seeding;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace JuniorHub.Tests.Api;

/// <summary>
/// The one chat of every dashboard (27 Oct 2026): anyone messages anyone with text, stickers, pictures and files; squads
/// have their conversation; the admin broadcasts to a role and answers support; messages can be reported; the old chats
/// are copied in.
/// </summary>
public sealed class UnifiedChatApiTests
{
    private const string Omar = "omar.khaled@juniorhub.demo";
    private const string Nour = "nour.hassan@juniorhub.demo";
    private const string Hana = "hana.magdy@juniorhub.demo";
    private const string Sara = "sara.elmasry@mentors.juniorhub.demo";

    private static readonly byte[] Png =
        [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0, 0, 0x0D, 0x49, 0x48, 0x44, 0x52, 0, 0, 0, 1, 0, 0, 0, 1];

    private sealed class ChatApiFactory : ApiFactory
    {
        public string FilesPath { get; } = Path.Combine(Path.GetTempPath(), "jh-chat-tests", Guid.NewGuid().ToString("N"));

        protected override IEnumerable<KeyValuePair<string, string>> ExtraSettings => [new("Chat:FilesPath", FilesPath)];

        public override async ValueTask DisposeAsync()
        {
            await base.DisposeAsync();
            if (Directory.Exists(FilesPath)) Directory.Delete(FilesPath, recursive: true);
        }
    }

    private static Task<HttpResponseMessage> SendAsync(HttpClient client, HttpMethod method, string path, string token, object? body = null) =>
        TracksApiTests.SendAsync(client, method, path, token, body);

    private static async Task<JsonElement> OkAsync(HttpResponseMessage response)
    {
        Assert.True(response.IsSuccessStatusCode, $"{(int)response.StatusCode}: {await response.Content.ReadAsStringAsync()}");
        return response.StatusCode == HttpStatusCode.NoContent ? default : await response.JsonAsync();
    }

    private static async Task<string> CodeAsync(HttpResponseMessage response) => (await response.JsonAsync()).GetProperty("code").GetString()!;

    private static async Task<Guid> PersonAsync(HttpClient client, string token, string name, string? role = null) =>
        (await OkAsync(await client.GetAsync($"/api/v1/chat/people?q={Uri.EscapeDataString(name)}" + (role is null ? "" : $"&role={role}"), token)))
        .EnumerateArray().First(p => p.GetProperty("name").GetString()!.Contains(name)).GetProperty("id").GetGuid();

    private static async Task<Guid> DirectAsync(HttpClient client, string token, Guid userId) =>
        (await OkAsync(await SendAsync(client, HttpMethod.Post, "/api/v1/chat/conversations/direct", token, new { userId }))).GetProperty("id").GetGuid();

    private static async Task<JsonElement> PostAsync(HttpClient client, string token, Guid conversationId, object body) =>
        await OkAsync(await SendAsync(client, HttpMethod.Post, $"/api/v1/chat/conversations/{conversationId}/messages", token, body));

    private static async Task<List<JsonElement>> ConversationsAsync(HttpClient client, string token) =>
        (await OkAsync(await client.GetAsync("/api/v1/chat/conversations", token))).EnumerateArray().ToList();

    private static async Task<HttpResponseMessage> UploadAsync(
        HttpClient client, string token, Guid conversationId, string? text, params (string Name, byte[] Bytes)[] files)
    {
        var form = new MultipartFormDataContent();
        if (text is not null) form.Add(new StringContent(text), "text");
        foreach (var (name, bytes) in files) form.Add(new ByteArrayContent(bytes), "files", name);
        var request = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/chat/conversations/{conversationId}/files") { Content = form };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return await client.SendAsync(request);
    }

    [Fact]
    public async Task Two_students_message_each_other_and_the_unread_count_follows()
    {
        await using var factory = new ChatApiFactory();
        var client = factory.CreateApiClient();
        var omar = await client.LoginForTokenAsync(Omar);
        var hana = await client.LoginForTokenAsync(Hana);
        var hanaId = await PersonAsync(client, omar, "Hana", "student");

        var conversation = await DirectAsync(client, omar, hanaId);
        Assert.Equal(conversation, await DirectAsync(client, omar, hanaId));
        var sent = await PostAsync(client, omar, conversation, new { text = "  Hi Hana  " });
        Assert.Equal("Hi Hana", sent.GetProperty("text").GetString());
        Assert.Equal("text", sent.GetProperty("kind").GetString());

        var unread = await OkAsync(await client.GetAsync("/api/v1/chat/unread", hana));
        Assert.Equal(1, unread.GetProperty("messages").GetInt32());
        var listed = (await ConversationsAsync(client, hana)).Single(c => c.GetProperty("id").GetGuid() == conversation);
        Assert.Equal("direct", listed.GetProperty("kind").GetString());
        Assert.Equal(1, listed.GetProperty("unread").GetInt32());
        Assert.Equal("Hi Hana", listed.GetProperty("lastMessage").GetProperty("text").GetString());
        Assert.Contains("Omar", listed.GetProperty("title").GetString());

        var note = (await OkAsync(await client.GetAsync("/api/v1/notifications", hana))).EnumerateArray()
            .First(n => n.GetProperty("type").GetString() == "DirectMessage");
        Assert.Equal($"/learner/messages?c={conversation}", note.GetProperty("link").GetString());

        await OkAsync(await SendAsync(client, HttpMethod.Post, $"/api/v1/chat/conversations/{conversation}/read", hana));
        Assert.Equal(0, (await OkAsync(await client.GetAsync("/api/v1/chat/unread", hana))).GetProperty("messages").GetInt32());

        // Someone outside the conversation does not see it.
        var nour = await client.LoginForTokenAsync(Nour);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/api/v1/chat/conversations/{conversation}/messages", nour)).StatusCode);
    }

    [Fact]
    public async Task A_student_messages_a_mentor_who_is_not_theirs_and_stickers_are_checked()
    {
        await using var factory = new ChatApiFactory();
        var client = factory.CreateApiClient();
        var omar = await client.LoginForTokenAsync(Omar);
        var mentor = await PersonAsync(client, omar, "Omar Fawzy", "mentor");
        var conversation = await DirectAsync(client, omar, mentor);

        var sticker = await PostAsync(client, omar, conversation, new { stickerCode = "girl-1-happy" });
        Assert.Equal("sticker", sticker.GetProperty("kind").GetString());
        Assert.Equal("girl-1-happy", sticker.GetProperty("stickerCode").GetString());

        var unknown = await SendAsync(client, HttpMethod.Post, $"/api/v1/chat/conversations/{conversation}/messages", omar, new { stickerCode = "dragon" });
        Assert.Equal("STICKER_UNKNOWN", await CodeAsync(unknown));
        var empty = await SendAsync(client, HttpMethod.Post, $"/api/v1/chat/conversations/{conversation}/messages", omar, new { text = "  " });
        Assert.Equal("EMPTY_MESSAGE", await CodeAsync(empty));

        var reply = await PostAsync(client, omar, conversation, new { text = "Did you see it?", replyToId = sticker.GetProperty("id").GetGuid() });
        Assert.Equal("sticker", reply.GetProperty("replyTo").GetProperty("kind").GetString());

        var fawzy = await client.LoginForTokenAsync("omar.fawzy@mentors.juniorhub.demo");
        var page = await OkAsync(await client.GetAsync($"/api/v1/chat/conversations/{conversation}/messages", fawzy));
        Assert.Equal(["sticker", "text"], page.GetProperty("messages").EnumerateArray().Select(m => m.GetProperty("kind").GetString()!).ToArray());
        var note = (await OkAsync(await client.GetAsync("/api/v1/notifications", fawzy))).EnumerateArray()
            .First(n => n.GetProperty("type").GetString() == "DirectMessage");
        Assert.Equal($"/mentor/messages?c={conversation}", note.GetProperty("link").GetString());
    }

    [Fact]
    public async Task Pictures_and_files_are_sent_checked_and_opened_by_their_signed_link()
    {
        await using var factory = new ChatApiFactory();
        var client = factory.CreateApiClient();
        var omar = await client.LoginForTokenAsync(Omar);
        var conversation = await DirectAsync(client, omar, await PersonAsync(client, omar, "Hana", "student"));

        var sent = await OkAsync(await UploadAsync(client, omar, conversation, "Our design", ("screen.png", Png), ("notes.pdf", "%PDF-1.4 notes"u8.ToArray())));
        Assert.Equal("file", sent.GetProperty("kind").GetString());
        Assert.Equal("Our design", sent.GetProperty("text").GetString());
        var files = sent.GetProperty("attachments").EnumerateArray().ToList();
        Assert.Equal(2, files.Count);
        var image = files.Single(f => f.GetProperty("isImage").GetBoolean());
        Assert.Equal("image/png", image.GetProperty("contentType").GetString());

        // The signed link works without a token; a changed signature does not.
        var url = image.GetProperty("url").GetString()!;
        var opened = await client.GetAsync(url);
        Assert.Equal(HttpStatusCode.OK, opened.StatusCode);
        Assert.Equal(Png, await opened.Content.ReadAsByteArrayAsync());
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync(url[..^2] + "xx")).StatusCode);

        var pdf = files.Single(f => !f.GetProperty("isImage").GetBoolean());
        var download = await client.GetAsync(pdf.GetProperty("url").GetString());
        Assert.Equal("attachment", download.Content.Headers.ContentDisposition?.DispositionType);

        Assert.Equal("FILE_TYPE_NOT_ALLOWED", await CodeAsync(await UploadAsync(client, omar, conversation, null, ("game.exe", [1, 2, 3]))));
        Assert.Equal("FILE_TYPE_NOT_ALLOWED", await CodeAsync(await UploadAsync(client, omar, conversation, null, ("fake.png", "not a picture"u8.ToArray()))));
        var big = new byte[6 * 1024 * 1024];
        Png.CopyTo(big, 0);
        Assert.Equal("FILE_TOO_LARGE", await CodeAsync(await UploadAsync(client, omar, conversation, null, ("big.png", big))));

        var onlyImage = await OkAsync(await UploadAsync(client, omar, conversation, null, ("photo.png", Png)));
        Assert.Equal("image", onlyImage.GetProperty("kind").GetString());
    }

    [Fact]
    public async Task A_squad_has_its_conversation_with_its_members_and_monitor_only()
    {
        await using var factory = new ChatApiFactory();
        var client = factory.CreateApiClient();
        var omar = await client.LoginForTokenAsync(Omar);
        var squad = (await ConversationsAsync(client, omar)).Single(c => c.GetProperty("kind").GetString() == "squad");
        var id = squad.GetProperty("id").GetGuid();
        Assert.Equal(JsonValueKind.String, squad.GetProperty("squadId").ValueKind);
        await PostAsync(client, omar, id, new { text = "Stand-up at 5?" });

        // Nour never opened the chat and still has the message waiting.
        var nour = await client.LoginForTokenAsync(Nour);
        var hers = (await ConversationsAsync(client, nour)).Single(c => c.GetProperty("id").GetGuid() == id);
        Assert.Equal(1, hers.GetProperty("unread").GetInt32());
        var note = (await OkAsync(await client.GetAsync("/api/v1/notifications", nour))).EnumerateArray()
            .First(n => n.GetProperty("type").GetString() == "SquadChatMessage");
        Assert.Equal($"/learner/messages?c={id}", note.GetProperty("link").GetString());

        var hana = await client.LoginForTokenAsync(Hana);
        Assert.DoesNotContain(await ConversationsAsync(client, hana), c => c.GetProperty("id").GetGuid() == id);
        Assert.Equal(HttpStatusCode.NotFound,
            (await SendAsync(client, HttpMethod.Post, $"/api/v1/chat/conversations/{id}/messages", hana, new { text = "Hi" })).StatusCode);
    }

    [Fact]
    public async Task The_admin_broadcasts_to_students_who_reply_to_support()
    {
        await using var factory = new ChatApiFactory();
        var client = factory.CreateApiClient();
        var admin = await client.AdminTokenAsync();
        var broadcast = (await OkAsync(await SendAsync(client, HttpMethod.Post, "/api/v1/admin/chat/broadcasts/students", admin))).GetProperty("id").GetGuid();
        await PostAsync(client, admin, broadcast, new { text = "The site is down tonight from 10 to 11." });

        var omar = await client.LoginForTokenAsync(Omar);
        var seen = (await ConversationsAsync(client, omar)).Single(c => c.GetProperty("id").GetGuid() == broadcast);
        Assert.Equal("broadcast", seen.GetProperty("kind").GetString());
        Assert.Equal("students", seen.GetProperty("audience").GetString());
        Assert.False(seen.GetProperty("canWrite").GetBoolean());
        Assert.Equal(1, seen.GetProperty("unread").GetInt32());
        var readOnly = await SendAsync(client, HttpMethod.Post, $"/api/v1/chat/conversations/{broadcast}/messages", omar, new { text = "ok" });
        Assert.Equal("CONVERSATION_READ_ONLY", await CodeAsync(readOnly));

        // A mentor is not a student: the broadcast is not theirs.
        var sara = await client.LoginForTokenAsync(Sara);
        Assert.DoesNotContain(await ConversationsAsync(client, sara), c => c.GetProperty("id").GetGuid() == broadcast);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/api/v1/chat/conversations/{broadcast}/messages", sara)).StatusCode);

        // The student replies in support; every admin sees it and answers.
        var support = (await OkAsync(await SendAsync(client, HttpMethod.Post, "/api/v1/chat/conversations/support", omar))).GetProperty("id").GetGuid();
        await PostAsync(client, omar, support, new { text = "Will my streak be kept?" });
        var inbox = (await ConversationsAsync(client, admin)).Single(c => c.GetProperty("id").GetGuid() == support);
        Assert.Equal("support", inbox.GetProperty("kind").GetString());
        Assert.Contains("Omar", inbox.GetProperty("title").GetString());
        Assert.Equal(1, inbox.GetProperty("unread").GetInt32());
        await PostAsync(client, admin, support, new { text = "Yes, it is kept." });
        Assert.Equal(1, (await ConversationsAsync(client, omar)).Single(c => c.GetProperty("id").GetGuid() == support).GetProperty("unread").GetInt32());

        Assert.Equal(HttpStatusCode.Forbidden, (await SendAsync(client, HttpMethod.Post, "/api/v1/admin/chat/broadcasts/students", omar)).StatusCode);
    }

    [Fact]
    public async Task A_reported_message_reaches_the_admins_and_a_sender_deletes_only_their_own()
    {
        await using var factory = new ChatApiFactory();
        var client = factory.CreateApiClient();
        var omar = await client.LoginForTokenAsync(Omar);
        var hana = await client.LoginForTokenAsync(Hana);
        var conversation = await DirectAsync(client, omar, await PersonAsync(client, omar, "Hana", "student"));
        var message = (await PostAsync(client, omar, conversation, new { text = "Something rude" })).GetProperty("id").GetGuid();

        Assert.Equal("MESSAGE_NOT_YOURS", await CodeAsync(await SendAsync(client, HttpMethod.Delete, $"/api/v1/chat/messages/{message}", hana)));
        await OkAsync(await SendAsync(client, HttpMethod.Post, $"/api/v1/chat/messages/{message}/report", hana, new { reason = "Rude" }));
        await OkAsync(await SendAsync(client, HttpMethod.Post, $"/api/v1/chat/messages/{message}/report", hana, new { reason = "Again" }));

        var admin = await client.AdminTokenAsync();
        var report = Assert.Single((await OkAsync(await client.GetAsync("/api/v1/admin/chat/reports?openOnly=true", admin))).EnumerateArray());
        Assert.Equal("Rude", report.GetProperty("reason").GetString());
        Assert.Equal("Something rude", report.GetProperty("message").GetProperty("text").GetString());
        var thread = await OkAsync(await client.GetAsync($"/api/v1/admin/chat/conversations/{conversation}/messages", admin));
        Assert.Single(thread.GetProperty("messages").EnumerateArray());
        await OkAsync(await SendAsync(client, HttpMethod.Post, $"/api/v1/admin/chat/reports/{report.GetProperty("id").GetGuid()}/resolve", admin));
        Assert.Empty((await OkAsync(await client.GetAsync("/api/v1/admin/chat/reports?openOnly=true", admin))).EnumerateArray());

        await OkAsync(await SendAsync(client, HttpMethod.Delete, $"/api/v1/chat/messages/{message}", omar));
        var deleted = (await OkAsync(await client.GetAsync($"/api/v1/chat/conversations/{conversation}/messages", hana))).GetProperty("messages")[0];
        Assert.True(deleted.GetProperty("deleted").GetBoolean());
        Assert.Equal(JsonValueKind.Null, deleted.GetProperty("text").ValueKind);
    }

    [Fact]
    public async Task The_old_chats_are_copied_in_once()
    {
        await using var factory = new ChatApiFactory();
        var client = factory.CreateApiClient();
        var omar = await client.LoginForTokenAsync(Omar);
        var saraId = await PersonAsync(client, omar, "Sara", "mentor");
        var omarId = await PersonAsync(client, await client.LoginForTokenAsync(Hana), "Omar Khaled", "student");

        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<JuniorHubDbContext>();
            var squadId = await db.SquadMembers.Where(m => m.StudentId == omarId && m.LeftUtc == null).Select(m => m.SquadId).FirstAsync();
            var at = DateTime.UtcNow.AddDays(-2);
            var old = new DirectMessage(saraId, omarId, "Mentor", "Welcome to the track!", at);
            old.MarkRead(at.AddHours(1));
            db.DirectMessages.Add(old);
            db.SquadChatMessages.Add(new SquadChatMessage { SquadId = squadId, SenderId = omarId, Body = "Old squad hello", SentUtc = at });
            await db.SaveChangesAsync();

            var first = await ChatHistoryImport.EnsureAsync(db);
            Assert.True(first >= 2);
            Assert.Equal(0, await ChatHistoryImport.EnsureAsync(db));
            Assert.Equal(1, await db.ChatMessages.CountAsync(m => m.Id == old.Id));
            Assert.Equal(1, await db.Conversations.CountAsync(c => c.DirectKey == Conversation.DirectKeyOf(saraId, omarId)));
        }

        var conversations = await ConversationsAsync(client, omar);
        var withSara = conversations.Single(c => c.GetProperty("kind").GetString() == "direct" && c.GetProperty("other").GetProperty("id").GetGuid() == saraId);
        Assert.Equal("Welcome to the track!", withSara.GetProperty("lastMessage").GetProperty("text").GetString());
        Assert.Equal(0, withSara.GetProperty("unread").GetInt32());
        var squad = conversations.Single(c => c.GetProperty("kind").GetString() == "squad");
        Assert.Equal("Old squad hello", squad.GetProperty("lastMessage").GetProperty("text").GetString());
    }

    [Fact]
    public async Task A_new_message_reaches_the_open_pages_of_the_conversation_only()
    {
        await using var factory = new ChatApiFactory();
        var client = factory.CreateApiClient();
        var omar = await client.LoginForTokenAsync(Omar);
        var hana = await client.LoginForTokenAsync(Hana);
        var nour = await client.LoginForTokenAsync(Nour);
        var conversation = await DirectAsync(client, omar, await PersonAsync(client, omar, "Hana", "student"));

        HubConnection Connect(string token) =>
            new HubConnectionBuilder()
                .WithUrl(new Uri(factory.Server.BaseAddress, "hubs/live"), options =>
                {
                    options.HttpMessageHandlerFactory = _ => factory.Server.CreateHandler();
                    options.Transports = HttpTransportType.LongPolling;
                    options.AccessTokenProvider = () => Task.FromResult<string?>(token);
                })
                .Build();

        await using var hanaPage = Connect(hana);
        var heard = new TaskCompletionSource<JsonElement>(TaskCreationOptions.RunContinuationsAsynchronously);
        hanaPage.On<JsonElement>("ConversationMessage", m => heard.TrySetResult(m));
        await hanaPage.StartLiveAsync();
        await using var nourPage = Connect(nour);
        var nourHeard = false;
        nourPage.On<JsonElement>("ConversationMessage", _ => nourHeard = true);
        await nourPage.StartLiveAsync();

        await PostAsync(client, omar, conversation, new { text = "Live hello" });
        var message = await heard.Task.WaitAsync(TimeSpan.FromSeconds(10));
        Assert.Equal("direct", message.GetProperty("conversationKind").GetString());
        Assert.Equal("Live hello", message.GetProperty("message").GetProperty("text").GetString());
        Assert.Equal(conversation, message.GetProperty("message").GetProperty("conversationId").GetGuid());
        Assert.False(nourHeard);
    }
}
