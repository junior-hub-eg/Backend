using System.Text.Json;
using JuniorHub.Infrastructure.Persistence;
using JuniorHub.Infrastructure.Seeding;
using Microsoft.Extensions.DependencyInjection;

namespace JuniorHub.Tests.Api;

/// <summary>The starter curriculum (26 Oct 2026): every subject and grade has units, lessons and activities.</summary>
public sealed class CurriculumLibrarySeedTests
{
    private static async Task<JsonElement> CurriculumAsync(HttpClient client, string token, string subject, int grade)
    {
        var response = await client.GetAsync($"/api/v1/teacher/curriculum?subject={subject}&grade={grade}", token);
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        return await response.JsonAsync();
    }

    [Theory]
    [InlineData("Math", 3, "Adding and Subtracting")]
    [InlineData("Math", 8, "Linear Equations")]
    [InlineData("Science", 5, "Living Things")]
    [InlineData("Physics", 11, "Mechanics")]
    [InlineData("Language", 2, "Letters and Words")]
    public async Task Each_subject_and_grade_has_a_full_plan(string subject, int grade, string firstUnit)
    {
        await using var factory = new ApiFactory();
        var client = factory.CreateApiClient();
        // Twice: the second run adds nothing.
        for (var run = 0; run < 2; run++)
        {
            using var fill = factory.Services.CreateScope();
            if (run == 0) await new TeacherWorkspaceSeed(fill.ServiceProvider.GetRequiredService<JuniorHubDbContext>(), TimeProvider.System).FillAsync(CancellationToken.None);
            await new CurriculumLibrarySeed(fill.ServiceProvider.GetRequiredService<JuniorHubDbContext>(), TimeProvider.System).FillAsync(CancellationToken.None);
        }
        var units = await CurriculumAsync(client, await client.LoginForTokenAsync(TeacherWorkspaceSeed.TeacherEmail), subject, grade);

        Assert.Equal(2, units.GetArrayLength());
        Assert.Equal(firstUnit, units[0].GetProperty("titleEn").GetString());
        foreach (var unit in units.EnumerateArray())
        {
            Assert.Equal(grade, unit.GetProperty("grade").GetInt32());
            Assert.Equal(2, unit.GetProperty("lessons").GetArrayLength());
            foreach (var lesson in unit.GetProperty("lessons").EnumerateArray())
            {
                Assert.StartsWith("https://www.youtube.com/watch?v=", lesson.GetProperty("videoUrl").GetString());
                Assert.StartsWith("https://www.youtube.com/shorts/", lesson.GetProperty("shortVideoUrl").GetString());
                Assert.Equal(2, lesson.GetProperty("problems").GetArrayLength());
                foreach (var problem in lesson.GetProperty("problems").EnumerateArray())
                {
                    Assert.False(string.IsNullOrWhiteSpace(problem.GetProperty("titleAr").GetString()));
                    Assert.True(JsonDocument.Parse(problem.GetProperty("stepsJson").GetString()!).RootElement.GetArrayLength() >= 2);
                    Assert.Contains(problem.GetProperty("answer").GetString()!, problem.GetProperty("acceptedFormatsJson").GetString()!);
                }
            }
        }
    }

    [Fact]
    public async Task The_demo_teachers_seeded_lessons_get_videos_too()
    {
        await using var factory = new ApiFactory();
        var client = factory.CreateApiClient();
        using (var fill = factory.Services.CreateScope())
        {
            var db = fill.ServiceProvider.GetRequiredService<JuniorHubDbContext>();
            await new TeacherWorkspaceSeed(db, TimeProvider.System).FillAsync(CancellationToken.None);
            await new CurriculumLibrarySeed(db, TimeProvider.System).FillAsync(CancellationToken.None);
        }

        var units = await CurriculumAsync(client, await client.LoginForTokenAsync(TeacherWorkspaceSeed.TeacherEmail), "Math", 9);
        var lessons = units.EnumerateArray().Single(u => u.GetProperty("titleEn").GetString() == "Linear equations").GetProperty("lessons");
        Assert.All(lessons.EnumerateArray(), l => Assert.StartsWith("https://www.youtube.com/watch?v=", l.GetProperty("videoUrl").GetString()));
    }

    [Fact]
    public async Task A_teacher_adds_changes_and_removes_a_lesson_video()
    {
        await using var factory = new ApiFactory();
        var client = factory.CreateApiClient();
        using (var fill = factory.Services.CreateScope())
            await new TeacherWorkspaceSeed(fill.ServiceProvider.GetRequiredService<JuniorHubDbContext>(), TimeProvider.System).FillAsync(CancellationToken.None);
        var token = await client.LoginForTokenAsync(TeacherWorkspaceSeed.TeacherEmail);

        var unit = await (await TracksApiTests.SendAsync(client, HttpMethod.Post, "/api/v1/teacher/curriculum/units", token,
            new { subject = "Math", grade = 9, titleAr = "وحدة", titleEn = "Unit", orderIndex = 1 })).JsonAsync();
        var unitId = unit.GetProperty("id").GetGuid();

        var bad = await TracksApiTests.SendAsync(client, HttpMethod.Post, "/api/v1/teacher/curriculum/lessons", token,
            new { unitId, titleAr = "درس", titleEn = "Lesson", orderIndex = 1, videoUrl = "not a link" });
        Assert.Equal(System.Net.HttpStatusCode.BadRequest, bad.StatusCode);

        var lesson = await (await TracksApiTests.SendAsync(client, HttpMethod.Post, "/api/v1/teacher/curriculum/lessons", token,
            new { unitId, titleAr = "درس", titleEn = "Lesson", orderIndex = 1, videoUrl = "https://www.youtube.com/watch?v=Z5MnP9da4EM" })).JsonAsync();
        Assert.Equal("https://www.youtube.com/watch?v=Z5MnP9da4EM", lesson.GetProperty("videoUrl").GetString());
        var id = lesson.GetProperty("id").GetGuid();

        // Saving without a video keeps it; an empty text removes it.
        var kept = await (await TracksApiTests.SendAsync(client, HttpMethod.Put, $"/api/v1/teacher/curriculum/lessons/{id}", token,
            new { titleAr = "درس", titleEn = "Lesson 1", orderIndex = 1, status = "Published" })).JsonAsync();
        Assert.Equal("https://www.youtube.com/watch?v=Z5MnP9da4EM", kept.GetProperty("videoUrl").GetString());
        var removed = await (await TracksApiTests.SendAsync(client, HttpMethod.Put, $"/api/v1/teacher/curriculum/lessons/{id}", token,
            new { titleAr = "درس", titleEn = "Lesson 1", orderIndex = 1, status = "Published", videoUrl = "" })).JsonAsync();
        Assert.Equal(JsonValueKind.Null, removed.GetProperty("videoUrl").ValueKind);
    }
}
