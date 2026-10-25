using JuniorHub.Infrastructure.Persistence;
using JuniorHub.Infrastructure.Seeding;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace JuniorHub.Tests.Api;

/// <summary>Review notes of 25 Oct 2026: a demo mentor finds a full workspace, and filling it again adds nothing.</summary>
public sealed class MentorWorkspaceSeedTests
{
    [Fact]
    public async Task A_demo_mentor_has_availability_feedback_messages_and_a_meeting_link()
    {
        await using var factory = new ApiFactory();
        var client = factory.CreateApiClient();
        using (var fill = factory.Services.CreateScope())
            await new MentorWorkspaceSeed(fill.ServiceProvider.GetRequiredService<JuniorHubDbContext>(), TimeProvider.System).FillAsync(CancellationToken.None);
        var mentor = await client.LoginForTokenAsync("sara.elmasry@mentors.juniorhub.demo");

        var me = await (await client.GetAsync("/api/v1/monitor/me", mentor)).JsonAsync();
        Assert.StartsWith("https://", me.GetProperty("meetingLink").GetString());
        var availability = await (await client.GetAsync("/api/v1/monitor/availability", mentor)).JsonAsync();
        Assert.Contains(availability.GetProperty("days").EnumerateArray(), d => d.GetProperty("slots").GetArrayLength() > 0);
        var feedback = await (await client.GetAsync("/api/v1/monitor/feedback", mentor)).JsonAsync();
        Assert.True(feedback.GetProperty("totalReviews").GetInt32() > 0);
        var conversations = await (await client.GetAsync("/api/v1/monitor/conversations", mentor)).JsonAsync();
        Assert.Contains(conversations.EnumerateArray(), c => c.GetProperty("unread").GetInt32() > 0);

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<JuniorHubDbContext>();
        var counts = (await db.DirectMessages.CountAsync(), await db.SessionFeedbacks.CountAsync(), await db.MentorSlots.CountAsync());
        await new MentorWorkspaceSeed(db, TimeProvider.System).FillAsync(CancellationToken.None);
        Assert.Equal(counts, (await db.DirectMessages.CountAsync(), await db.SessionFeedbacks.CountAsync(), await db.MentorSlots.CountAsync()));
    }
}
