using JuniorHub.Infrastructure.Persistence;
using JuniorHub.Infrastructure.Seeding;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace JuniorHub.Tests.Api;

/// <summary>Review notes of 25 Oct 2026: a demo teacher signs in to classes with assignments, answers, questions and a plan.</summary>
public sealed class TeacherWorkspaceSeedTests
{
    [Fact]
    public async Task The_demo_teacher_has_a_full_workspace_and_filling_again_adds_nothing()
    {
        await using var factory = new ApiFactory();
        var client = factory.CreateApiClient();
        using (var fill = factory.Services.CreateScope())
            await new TeacherWorkspaceSeed(fill.ServiceProvider.GetRequiredService<JuniorHubDbContext>(), TimeProvider.System).FillAsync(CancellationToken.None);

        var teacher = await client.LoginForTokenAsync(TeacherWorkspaceSeed.TeacherEmail);
        var classes = await (await client.GetAsync("/api/v1/teacher/classes", teacher)).JsonAsync();
        Assert.True(classes.GetArrayLength() > 0);
        var assignments = await (await client.GetAsync("/api/v1/teacher/assignments", teacher)).JsonAsync();
        Assert.Equal(classes.GetArrayLength() * 3, assignments.GetArrayLength());
        var questions = await (await client.GetAsync("/api/v1/teacher/questions", teacher)).JsonAsync();
        Assert.True(questions.GetArrayLength() > 0);
        var dashboard = await client.GetAsync("/api/v1/teacher/dashboard", teacher);
        Assert.True(dashboard.IsSuccessStatusCode, await dashboard.Content.ReadAsStringAsync());

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<JuniorHubDbContext>();
        var before = (await db.Assignments.CountAsync(), await db.AssignmentSubmissions.CountAsync(), await db.Users.CountAsync());
        await new TeacherWorkspaceSeed(db, TimeProvider.System).FillAsync(CancellationToken.None);
        Assert.Equal(before, (await db.Assignments.CountAsync(), await db.AssignmentSubmissions.CountAsync(), await db.Users.CountAsync()));
    }
}
