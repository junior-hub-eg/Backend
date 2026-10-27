using System.Net;
using System.Text.Json;
using JuniorHub.Domain.Chat;
using JuniorHub.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace JuniorHub.Tests.Api;

/// <summary>
/// The admins watch the whole chat (27 Oct 2026): the students are 12 to 18, so messages with a phone number, an e-mail
/// address or a link outside the platform are flagged for the admins, who read any conversation and delete messages.
/// </summary>
public sealed class ChatSafetyApiTests
{
    private const string Omar = "omar.khaled@juniorhub.demo";
    private const string Hana = "hana.magdy@juniorhub.demo";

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

    private static async Task<(Guid Conversation, string Omar, string Hana)> OmarAndHanaAsync(HttpClient client)
    {
        var omar = await client.LoginForTokenAsync(Omar);
        var hana = await client.LoginForTokenAsync(Hana);
        var hanaId = (await OkAsync(await client.GetAsync("/api/v1/chat/people?q=Hana&role=student", omar)))
            .EnumerateArray().First(p => p.GetProperty("name").GetString()!.Contains("Hana")).GetProperty("id").GetGuid();
        var conversation = (await OkAsync(await SendAsync(client, HttpMethod.Post, "/api/v1/chat/conversations/direct", omar, new { userId = hanaId })))
            .GetProperty("id").GetGuid();
        return (conversation, omar, hana);
    }

    private static async Task<Guid> PostAsync(HttpClient client, string token, Guid conversationId, string text) =>
        (await OkAsync(await SendAsync(client, HttpMethod.Post, $"/api/v1/chat/conversations/{conversationId}/messages", token, new { text })))
        .GetProperty("id").GetGuid();

    private static async Task<List<JsonElement>> OpenReportsAsync(HttpClient client, string admin) =>
        (await OkAsync(await client.GetAsync("/api/v1/admin/chat/reports?openOnly=true", admin))).EnumerateArray().ToList();

    [Fact]
    public async Task A_phone_number_is_flagged_and_the_admin_deletes_it()
    {
        await using var factory = new ChatApiFactory();
        var client = factory.CreateApiClient();
        var (conversation, omar, hana) = await OmarAndHanaAsync(client);
        await PostAsync(client, omar, conversation, "Did you finish the task?");
        var phone = await PostAsync(client, omar, conversation, "call me on 010 1234 5678");

        var admin = await client.AdminTokenAsync();
        var report = Assert.Single(await OpenReportsAsync(client, admin));
        Assert.True(report.GetProperty("automatic").GetBoolean());
        Assert.Equal("Phone number", report.GetProperty("reason").GetString());
        Assert.Equal(phone, report.GetProperty("message").GetProperty("id").GetGuid());
        Assert.Equal("direct", report.GetProperty("conversationKind").GetString());
        Assert.Equal(conversation, report.GetProperty("conversationId").GetGuid());

        // Deleting the message closes its reports, and Hana sees it as deleted.
        Assert.Equal(HttpStatusCode.Forbidden, (await SendAsync(client, HttpMethod.Delete, $"/api/v1/admin/chat/messages/{phone}", hana)).StatusCode);
        await OkAsync(await SendAsync(client, HttpMethod.Delete, $"/api/v1/admin/chat/messages/{phone}", admin));
        Assert.Empty(await OpenReportsAsync(client, admin));
        var messages = (await OkAsync(await client.GetAsync($"/api/v1/chat/conversations/{conversation}/messages", hana))).GetProperty("messages");
        var deleted = messages.EnumerateArray().Single(m => m.GetProperty("id").GetGuid() == phone);
        Assert.True(deleted.GetProperty("deleted").GetBoolean());
        Assert.Equal(JsonValueKind.Null, deleted.GetProperty("text").ValueKind);
    }

    [Fact]
    public async Task Outside_links_and_emails_are_flagged_but_platform_links_are_not()
    {
        await using var factory = new ChatApiFactory();
        var client = factory.CreateApiClient();
        var (conversation, omar, _) = await OmarAndHanaAsync(client);
        await PostAsync(client, omar, conversation, "The lesson: http://localhost:3000/learner/courses");
        await PostAsync(client, omar, conversation, "add me instagram.com/omar or omar2011@gmail.com");

        var admin = await client.AdminTokenAsync();
        var report = Assert.Single(await OpenReportsAsync(client, admin));
        Assert.Equal("Outside link, e-mail address", report.GetProperty("reason").GetString());
        Assert.Equal("Auto-check", report.GetProperty("reporter").GetProperty("name").GetString());
    }

    [Fact]
    public async Task The_admin_sees_every_conversation_with_its_members_and_flags()
    {
        await using var factory = new ChatApiFactory();
        var client = factory.CreateApiClient();
        var (conversation, omar, hana) = await OmarAndHanaAsync(client);
        await PostAsync(client, omar, conversation, "wa.me/201012345678");

        var admin = await client.AdminTokenAsync();
        var page = await OkAsync(await client.GetAsync("/api/v1/admin/chat/conversations?kind=direct&q=Omar", admin));
        var row = page.GetProperty("items").EnumerateArray().Single(c => c.GetProperty("id").GetGuid() == conversation);
        Assert.Contains("Omar", row.GetProperty("title").GetString());
        Assert.Contains("Hana", row.GetProperty("title").GetString());
        Assert.Equal(2, row.GetProperty("members").GetArrayLength());
        Assert.Equal(1, row.GetProperty("openFlags").GetInt32());
        Assert.True(page.GetProperty("total").GetInt32() >= 1);

        var flagged = await OkAsync(await client.GetAsync("/api/v1/admin/chat/conversations?flaggedOnly=true", admin));
        Assert.Equal(conversation, Assert.Single(flagged.GetProperty("items").EnumerateArray()).GetProperty("id").GetGuid());

        // Squads and classes are listed too, without a search.
        var squads = await OkAsync(await client.GetAsync("/api/v1/admin/chat/conversations?kind=squad", admin));
        Assert.All(squads.GetProperty("items").EnumerateArray(), c => Assert.Equal("squad", c.GetProperty("kind").GetString()));

        var detail = await OkAsync(await client.GetAsync($"/api/v1/admin/chat/conversations/{conversation}", admin));
        Assert.Equal(2, detail.GetProperty("members").GetArrayLength());

        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/v1/admin/chat/conversations", hana)).StatusCode);
    }

    [Fact]
    public async Task Old_messages_are_checked_once_on_request()
    {
        await using var factory = new ChatApiFactory();
        var client = factory.CreateApiClient();
        var (conversation, omar, _) = await OmarAndHanaAsync(client);
        await PostAsync(client, omar, conversation, "hello");

        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<JuniorHubDbContext>();
            var sender = await db.ChatMessages.Where(m => m.ConversationId == conversation).Select(m => m.SenderId).FirstAsync();
            db.ChatMessages.Add(new ChatMessage
            {
                ConversationId = conversation, SenderId = sender, Kind = ChatMessageKind.Text, Text = "old: 01198765432", CreatedUtc = DateTime.UtcNow.AddDays(-3),
            });
            await db.SaveChangesAsync();
        }

        var admin = await client.AdminTokenAsync();
        Assert.Equal(1, (await OkAsync(await SendAsync(client, HttpMethod.Post, "/api/v1/admin/chat/scan", admin))).GetProperty("flagged").GetInt32());
        Assert.Equal(0, (await OkAsync(await SendAsync(client, HttpMethod.Post, "/api/v1/admin/chat/scan", admin))).GetProperty("flagged").GetInt32());
        Assert.Equal("Phone number", Assert.Single(await OpenReportsAsync(client, admin)).GetProperty("reason").GetString());
    }
}
