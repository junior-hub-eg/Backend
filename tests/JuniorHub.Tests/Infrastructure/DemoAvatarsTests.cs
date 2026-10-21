using JuniorHub.Application.Abstractions;
using JuniorHub.Domain.Enums;
using JuniorHub.Infrastructure.Persistence;
using JuniorHub.Infrastructure.Seeding;
using JuniorHub.Tests.Api;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace JuniorHub.Tests.Infrastructure;

/// <summary>Demo students have a gender and a smiling avatar of that gender (21 Oct 2026), so squads look right.</summary>
public sealed class DemoAvatarsTests
{
    private static string Prefix(Gender gender) => "/images/avatars/" + (gender == Gender.Male ? "boy-" : "girl-");

    [Fact]
    public async Task Every_active_demo_student_has_an_avatar_of_their_gender()
    {
        await using var factory = new ApiFactory();
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<JuniorHubDbContext>();

        var students = await db.Students.Where(s => s.User.Email.EndsWith("@juniorhub.demo") && s.User.Status == UserStatus.Active).ToListAsync();
        Assert.NotEmpty(students);
        Assert.All(students, s =>
        {
            Assert.NotNull(s.Gender);
            Assert.StartsWith(Prefix(s.Gender!.Value), s.PhotoUrl);
        });
        // The characters are given in turn, so a squad does not show the same face five times.
        Assert.True(students.Select(s => s.PhotoUrl).Distinct().Count() >= 8);
    }

    [Fact]
    public async Task A_database_from_before_gets_the_missing_avatars_and_keeps_chosen_ones()
    {
        await using var factory = new ApiFactory();
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<JuniorHubDbContext>();

        // Loaded before 21 Oct 2026: no gender and no avatar, except one student who picked an avatar.
        var students = await db.Students.Include(s => s.User).Where(s => s.User.Email.EndsWith("@juniorhub.demo") && s.Gender != null).ToListAsync();
        foreach (var s in students)
        {
            db.Entry(s).Property(x => x.Gender).CurrentValue = null;
            s.PhotoUrl = null;
        }
        var omar = students.Single(s => s.User.Email == "omar.khaled@juniorhub.demo");
        omar.PhotoUrl = "/images/avatars/boy-3-reading.webp";
        await db.SaveChangesAsync();

        var service = (DemoDataService)scope.ServiceProvider.GetRequiredService<IDemoDataService>();
        await service.FillDemoAvatarsAsync(CancellationToken.None);
        db.ChangeTracker.Clear();

        var after = await db.Students.Where(s => students.Select(x => x.Id).Contains(s.Id)).ToListAsync();
        Assert.All(after, s => Assert.StartsWith(Prefix(s.Gender!.Value), s.PhotoUrl));
        Assert.Equal("/images/avatars/boy-3-reading.webp", after.Single(s => s.Id == omar.Id).PhotoUrl);
    }
}
