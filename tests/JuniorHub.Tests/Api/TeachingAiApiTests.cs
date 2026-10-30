using System.Net;
using System.Text.Json;
using JuniorHub.Infrastructure.Persistence;
using JuniorHub.Infrastructure.Seeding;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using static JuniorHub.Tests.Api.TracksApiTests;

namespace JuniorHub.Tests.Api;

/// <summary>
/// Review notes of 25 Oct 2026: the track-video ↔ subject link and the grammar coach, with the in-process AI stand-in
/// (Infrastructure/TeachingAi/MockTeachingAiClient: answer i of a quiz is option i % 3; the practice sentence is إنّ ...).
/// </summary>
public sealed class TeachingAiApiTests
{
    private static async Task<JsonElement> OkAsync(HttpResponseMessage response)
    {
        Assert.True(response.IsSuccessStatusCode, $"{(int)response.StatusCode}: {await response.Content.ReadAsStringAsync()}");
        return await response.JsonAsync();
    }

    private static async Task<(ApiFactory Factory, HttpClient Client, string Teacher, string Student)> StartAsync()
    {
        var factory = new ApiFactory();
        using (var scope = factory.Services.CreateScope())
            await new TeacherWorkspaceSeed(scope.ServiceProvider.GetRequiredService<JuniorHubDbContext>(), TimeProvider.System).FillAsync(CancellationToken.None);
        var client = factory.CreateApiClient();
        return (factory, client, await client.LoginForTokenAsync(TeacherWorkspaceSeed.TeacherEmail), await client.LoginForTokenAsync());
    }

    private static async Task<int> XpAsync(HttpClient client, string student) =>
        (await OkAsync(await client.GetAsync("/api/v1/me", student))).GetProperty("totalXp").GetInt32();

    [Fact]
    public async Task A_teacher_links_a_track_video_to_their_subject_and_students_answer_its_quick_check()
    {
        var (factory, client, teacher, student) = await StartAsync();
        await using var owned = factory;

        var videos = await OkAsync(await client.GetAsync("/api/v1/teacher/track-videos", teacher));
        var video = videos.EnumerateArray().First();
        var videoId = video.GetProperty("id").GetGuid();
        Assert.False(video.GetProperty("linked").GetBoolean());

        var notMine = await SendAsync(client, HttpMethod.Post, $"/api/v1/teacher/track-videos/{videoId}/link-ideas", teacher, new { subject = "Language" });
        Assert.Equal(HttpStatusCode.BadRequest, notMine.StatusCode);
        var ideas = await OkAsync(await SendAsync(client, HttpMethod.Post, $"/api/v1/teacher/track-videos/{videoId}/link-ideas", teacher, new { subject = "Physics" }));
        Assert.Equal(3, ideas.GetProperty("summary").GetArrayLength());
        Assert.Equal(3, ideas.GetProperty("ideas").GetArrayLength());

        var summary = ideas.GetProperty("summary").EnumerateArray().Select(s => s.GetString()).ToList();
        var link = await OkAsync(await SendAsync(client, HttpMethod.Post, "/api/v1/teacher/video-links", teacher, new
        {
            videoId, subject = "Physics", summary, linkTitle = "الضوء والعدسات",
            linkText = "الكاميرا بتلتقط الضوء بالعدسات والانعكاس، وده نفس اللي بتدرسه في البصريات.",
        }));
        Assert.Equal(2, link.GetProperty("questions").GetArrayLength());
        Assert.True((await OkAsync(await client.GetAsync("/api/v1/teacher/track-videos", teacher))).EnumerateArray()
            .Single(v => v.GetProperty("id").GetGuid() == videoId).GetProperty("linked").GetBoolean());

        // The student of the teacher's school and grade sees the video and the link; the right answers are not sent.
        var seen = Assert.Single((await OkAsync(await client.GetAsync("/api/v1/student/video-links", student))).EnumerateArray());
        Assert.Equal("الضوء والعدسات", seen.GetProperty("linkTitle").GetString());
        Assert.Equal("Nour Adel", seen.GetProperty("teacherName").GetString());
        Assert.False(seen.GetProperty("questions")[0].TryGetProperty("answerIndex", out _));
        Assert.Equal(JsonValueKind.Null, seen.GetProperty("myResult").ValueKind);

        var linkId = seen.GetProperty("id").GetGuid();
        var xpBefore = await XpAsync(client, student);
        var wrongCount = await SendAsync(client, HttpMethod.Post, $"/api/v1/student/video-links/{linkId}/check", student, new { answers = new[] { 0 } });
        Assert.Equal("ANSWER_EVERY_QUESTION", (await wrongCount.JsonAsync()).GetProperty("code").GetString());
        var result = await OkAsync(await SendAsync(client, HttpMethod.Post, $"/api/v1/student/video-links/{linkId}/check", student, new { answers = new[] { 0, 1 } }));
        Assert.Equal(2, result.GetProperty("correct").GetInt32());
        Assert.Equal(10, result.GetProperty("xpAwarded").GetInt32());
        Assert.Equal(xpBefore + 10, await XpAsync(client, student));
        var again = await SendAsync(client, HttpMethod.Post, $"/api/v1/student/video-links/{linkId}/check", student, new { answers = new[] { 0, 1 } });
        Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);
        Assert.Equal(2, (await OkAsync(await client.GetAsync("/api/v1/student/video-links", student)))[0].GetProperty("myResult").GetProperty("correct").GetInt32());

        Assert.Equal(HttpStatusCode.NoContent, (await SendAsync(client, HttpMethod.Delete, $"/api/v1/teacher/video-links/{linkId}", teacher)).StatusCode);
        Assert.Equal(0, (await OkAsync(await client.GetAsync("/api/v1/student/video-links", student))).GetArrayLength());
    }

    [Fact]
    public async Task A_teacher_links_an_AI_concept_video_to_their_subject_and_publishes_it_to_a_class()
    {
        var (factory, client, teacher, student) = await StartAsync();
        await using var owned = factory;

        var page = await OkAsync(await client.GetAsync("/api/v1/teacher/concept-videos", teacher));
        var videos = page.GetProperty("videos").EnumerateArray().ToList();
        Assert.Equal(["computer-vision", "machine-learning", "chatbots"], videos.Select(v => v.GetProperty("key").GetString()));
        Assert.Equal([true, false, false], videos.Select(v => v.GetProperty("available").GetBoolean()));
        Assert.Equal(["Open", "Locked", "Locked"], videos.Select(v => v.GetProperty("status").GetString()));
        Assert.Contains("Physics", page.GetProperty("subjects").EnumerateArray().Select(s => s.GetString()));
        Assert.Equal(10, page.GetProperty("xp").GetInt32());
        Assert.Equal(0, page.GetProperty("lessons").GetArrayLength());
        var cv = videos[0].GetProperty("id").GetGuid();
        var soon = videos[1].GetProperty("id").GetGuid();

        // 1. The summary in 3 points, kept for the next teacher.
        var summary = await OkAsync(await client.GetAsync($"/api/v1/teacher/concept-videos/{cv}/summary", teacher));
        Assert.Equal(["What it is", "How it works", "Where it's used"],
            summary.GetProperty("points").EnumerateArray().Select(p => p.GetProperty("title").GetString()));
        Assert.Equal("ar", summary.GetProperty("language").GetString());
        var locked = await client.GetAsync($"/api/v1/teacher/concept-videos/{soon}/summary", teacher);
        Assert.Equal(HttpStatusCode.Conflict, locked.StatusCode);
        Assert.Equal("CONCEPT_VIDEO_LOCKED", (await locked.JsonAsync()).GetProperty("code").GetString());
        var lockedLink = await SendAsync(client, HttpMethod.Post, $"/api/v1/teacher/concept-videos/{soon}/lessons", teacher,
            new { subject = "Physics", linkText = "A link long enough to be checked." });
        Assert.Equal("CONCEPT_VIDEO_LOCKED", (await lockedLink.JsonAsync()).GetProperty("code").GetString());
        using (var scope = factory.Services.CreateScope())
        {
            var kept = scope.ServiceProvider.GetRequiredService<JuniorHubDbContext>().ConceptVideos.Single(v => v.Id == cv);
            Assert.NotNull(kept.SummaryArJson);
            Assert.Null(kept.SummaryEnJson);
        }

        // 2. Three ideas for one of the teacher's subjects; "new ideas" are different.
        var notMine = await SendAsync(client, HttpMethod.Post, $"/api/v1/teacher/concept-videos/{cv}/link-ideas", teacher, new { subject = "Language" });
        Assert.Equal(HttpStatusCode.BadRequest, notMine.StatusCode);
        var ideas = await OkAsync(await SendAsync(client, HttpMethod.Post, $"/api/v1/teacher/concept-videos/{cv}/link-ideas", teacher, new { subject = "Physics" }));
        Assert.Equal(9, ideas.GetProperty("grade").GetInt32());
        var first = ideas.GetProperty("ideas").EnumerateArray().Select(i => i.GetString()!).ToList();
        Assert.Equal(3, first.Count);
        var more = await OkAsync(await SendAsync(client, HttpMethod.Post, $"/api/v1/teacher/concept-videos/{cv}/link-ideas", teacher,
            new { subject = "Physics", avoid = first }));
        Assert.Empty(more.GetProperty("ideas").EnumerateArray().Select(i => i.GetString()).Intersect(first));

        // 3. The teacher approves a link: a draft with the 2-question Quick Check (the teacher sees the right answers).
        var tooShort = await SendAsync(client, HttpMethod.Post, $"/api/v1/teacher/concept-videos/{cv}/lessons", teacher, new { subject = "Physics", linkText = "short" });
        Assert.Equal(HttpStatusCode.BadRequest, tooShort.StatusCode);
        await OkAsync(await SendAsync(client, HttpMethod.Post, $"/api/v1/teacher/concept-videos/{cv}/lessons", teacher,
            new { subject = "Physics", linkText = first[0], fromAi = true }));
        const string link = "الكاميرا بتلتقط الضوء بالعدسات والانعكاس، وده نفس اللي بتدرسه في البصريات.";
        var draft = await OkAsync(await SendAsync(client, HttpMethod.Post, $"/api/v1/teacher/concept-videos/{cv}/lessons", teacher,
            new { subject = "Physics", linkText = link }));
        Assert.False(draft.GetProperty("published").GetBoolean());
        Assert.False(draft.GetProperty("fromAi").GetBoolean());
        Assert.Equal(2, draft.GetProperty("questions").GetArrayLength());
        Assert.Equal(1, draft.GetProperty("questions")[1].GetProperty("answerIndex").GetInt32());
        Assert.Equal(10, draft.GetProperty("xp").GetInt32());
        using (var scope = factory.Services.CreateScope())
            Assert.Equal(1, scope.ServiceProvider.GetRequiredService<JuniorHubDbContext>().ConceptLessons.Count()); // the first draft was replaced
        Assert.Equal(0, (await OkAsync(await client.GetAsync("/api/v1/student/concept-lessons", student))).GetArrayLength());

        // 4. Published to the student's class.
        var lessonId = draft.GetProperty("id").GetGuid();
        var myClass = (await OkAsync(await client.GetAsync("/api/v1/student/classes", student)))[0].GetProperty("id").GetGuid();
        Assert.Contains(myClass, page.GetProperty("classes").EnumerateArray().Select(c => c.GetProperty("id").GetGuid()));
        var noClass = await SendAsync(client, HttpMethod.Post, $"/api/v1/teacher/concept-lessons/{lessonId}/publish", teacher, new { classIds = Array.Empty<Guid>() });
        Assert.Equal(HttpStatusCode.BadRequest, noClass.StatusCode);
        var notTheirs = await SendAsync(client, HttpMethod.Post, $"/api/v1/teacher/concept-lessons/{lessonId}/publish", teacher, new { classIds = new[] { Guid.NewGuid() } });
        Assert.Equal(HttpStatusCode.BadRequest, notTheirs.StatusCode);
        var published = await OkAsync(await SendAsync(client, HttpMethod.Post, $"/api/v1/teacher/concept-lessons/{lessonId}/publish", teacher,
            new { classIds = new[] { myClass } }));
        Assert.True(published.GetProperty("published").GetBoolean());
        Assert.Equal(myClass, Assert.Single(published.GetProperty("classes").EnumerateArray()).GetProperty("id").GetGuid());
        var after = await OkAsync(await client.GetAsync("/api/v1/teacher/concept-videos", teacher));
        Assert.Single(after.GetProperty("lessons").EnumerateArray());
        // Publishing Computer Vision opens the next video; the one after it waits for that one.
        Assert.Equal(["Open", "Open", "Locked"], after.GetProperty("videos").EnumerateArray().Select(v => v.GetProperty("status").GetString()));
        await OkAsync(await client.GetAsync($"/api/v1/teacher/concept-videos/{soon}/summary", teacher));

        // 5. The student sees the video, the summary, the teacher's link and the questions without the answers.
        var seen = Assert.Single((await OkAsync(await client.GetAsync("/api/v1/student/concept-lessons", student))).EnumerateArray());
        Assert.Equal(link, seen.GetProperty("linkText").GetString());
        Assert.Equal("Physics", seen.GetProperty("subject").GetString());
        Assert.Equal("Nour Adel", seen.GetProperty("teacherName").GetString());
        Assert.Equal("Computer Vision", seen.GetProperty("video").GetProperty("title").GetString());
        Assert.Equal(3, seen.GetProperty("summary").GetArrayLength());
        Assert.False(seen.GetProperty("questions")[0].TryGetProperty("answerIndex", out _));
        Assert.Equal(10, seen.GetProperty("xp").GetInt32());

        var xpBefore = await XpAsync(client, student);
        var wrongCount = await SendAsync(client, HttpMethod.Post, $"/api/v1/student/concept-lessons/{lessonId}/check", student, new { answers = new[] { 0 } });
        Assert.Equal("ANSWER_EVERY_QUESTION", (await wrongCount.JsonAsync()).GetProperty("code").GetString());
        var result = await OkAsync(await SendAsync(client, HttpMethod.Post, $"/api/v1/student/concept-lessons/{lessonId}/check", student, new { answers = new[] { 0, 3 } }));
        Assert.Equal(1, result.GetProperty("correct").GetInt32());
        Assert.Equal([0, 1], result.GetProperty("rightAnswers").EnumerateArray().Select(a => a.GetInt32()));
        Assert.Equal(5, result.GetProperty("xpAwarded").GetInt32());
        Assert.Equal(xpBefore + 5, await XpAsync(client, student));
        var again = await SendAsync(client, HttpMethod.Post, $"/api/v1/student/concept-lessons/{lessonId}/check", student, new { answers = new[] { 0, 1 } });
        Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);
        var answered = Assert.Single((await OkAsync(await client.GetAsync("/api/v1/student/concept-lessons", student))).EnumerateArray());
        Assert.Equal(1, answered.GetProperty("myResult").GetProperty("correct").GetInt32());
        Assert.Equal(1, (await OkAsync(await client.GetAsync("/api/v1/teacher/concept-videos", teacher))).GetProperty("lessons")[0].GetProperty("answered").GetInt32());

        // Another school's teacher cannot touch it; the teacher deletes it and the student no longer sees it.
        var mona = await client.LoginForTokenAsync(TeacherWorkspaceSeed.ArabicTeacherEmail);
        Assert.Equal(HttpStatusCode.NotFound, (await SendAsync(client, HttpMethod.Delete, $"/api/v1/teacher/concept-lessons/{lessonId}", mona)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await SendAsync(client, HttpMethod.Delete, $"/api/v1/teacher/concept-lessons/{lessonId}", teacher)).StatusCode);
        Assert.Equal(0, (await OkAsync(await client.GetAsync("/api/v1/student/concept-lessons", student))).GetArrayLength());
    }

    [Fact]
    public async Task A_concept_video_saved_without_a_transcript_gets_one_and_stays_in_order()
    {
        var (factory, client, teacher, _) = await StartAsync();
        await using var owned = factory;
        await OkAsync(await client.GetAsync("/api/v1/teacher/concept-videos", teacher));
        using (var scope = factory.Services.CreateScope())
        {
            // A database from before the transcripts: the video was saved as "coming soon".
            var db = scope.ServiceProvider.GetRequiredService<JuniorHubDbContext>();
            var ml = db.ConceptVideos.Single(v => v.Key == "machine-learning");
            ml.Transcript = "";
            ml.IsAvailable = false;
            await db.SaveChangesAsync();
        }

        var page = await OkAsync(await client.GetAsync("/api/v1/teacher/concept-videos", teacher));
        Assert.Equal(["Open", "Locked", "Locked"], page.GetProperty("videos").EnumerateArray().Select(v => v.GetProperty("status").GetString()));
        using (var scope = factory.Services.CreateScope())
            Assert.Contains("training data", scope.ServiceProvider.GetRequiredService<JuniorHubDbContext>().ConceptVideos.Single(v => v.Key == "machine-learning").Transcript);
    }

    [Fact]
    public async Task Concept_videos_answer_AI_unavailable_when_the_AI_cannot_answer()
    {
        await using var factory = new ApiFactory();
        await using var offline = factory.WithWebHostBuilder(b => b.UseSetting("TeachingAi:Mode", "Http"));
        using (var scope = offline.Services.CreateScope())
            await new TeacherWorkspaceSeed(scope.ServiceProvider.GetRequiredService<JuniorHubDbContext>(), TimeProvider.System).FillAsync(CancellationToken.None);
        var client = offline.CreateClient();
        var teacher = await client.LoginForTokenAsync(TeacherWorkspaceSeed.TeacherEmail);

        var cv = (await OkAsync(await client.GetAsync("/api/v1/teacher/concept-videos", teacher))).GetProperty("videos")[0].GetProperty("id").GetGuid();
        var response = await client.GetAsync($"/api/v1/teacher/concept-videos/{cv}/summary", teacher);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Equal("AI_UNAVAILABLE", (await response.JsonAsync()).GetProperty("code").GetString());
    }

    [Fact]
    public async Task The_grammar_coach_explains_corrects_and_masters_a_topic()
    {
        var (factory, client, teacherToken, student) = await StartAsync();
        await using var owned = factory;

        var topics = await OkAsync(await client.GetAsync("/api/v1/student/grammar/topics", student));
        Assert.Equal(8, topics.GetArrayLength());
        Assert.All(topics.EnumerateArray(), t => Assert.Equal("New", t.GetProperty("status").GetString()));
        Assert.Equal(HttpStatusCode.NotFound, (await SendAsync(client, HttpMethod.Post, "/api/v1/student/grammar/topics/nope/lesson", student)).StatusCode);

        var lesson = await OkAsync(await SendAsync(client, HttpMethod.Post, "/api/v1/student/grammar/topics/inna/lesson", student));
        Assert.Equal(3, lesson.GetProperty("points").GetArrayLength());
        Assert.Equal(2, lesson.GetProperty("examples").GetArrayLength());
        var practice = lesson.GetProperty("practice");
        Assert.All(practice.GetProperty("words").EnumerateArray(), w => Assert.True(w.GetProperty("options").GetArrayLength() >= 2));
        Assert.Contains("اسم إنّ", practice.GetProperty("words")[1].GetProperty("options").EnumerateArray().Select(o => o.GetString()));

        // Wrong: what, why, guiding questions, and a similar sentence to try.
        var exercise = practice.GetProperty("exerciseId").GetGuid();
        var wrong = await OkAsync(await SendAsync(client, HttpMethod.Post, $"/api/v1/student/grammar/exercises/{exercise}/answer", student,
            new { answers = new[] { "حرف ناسخ", "فاعل", "خبر إنّ" } }));
        Assert.False(wrong.GetProperty("correct").GetBoolean());
        Assert.Equal(practice.GetProperty("words")[1].GetProperty("word").GetString(),
            Assert.Single(wrong.GetProperty("feedback").EnumerateArray()).GetProperty("word").GetString());
        Assert.False(wrong.GetProperty("words")[1].GetProperty("right").GetBoolean());
        Assert.Equal("Practicing", wrong.GetProperty("status").GetString());
        var again = await SendAsync(client, HttpMethod.Post, $"/api/v1/student/grammar/exercises/{exercise}/answer", student, new { answers = new[] { "a", "b", "c" } });
        Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);

        // Right (without diacritics or the shadda): XP and a harder sentence.
        var next = wrong.GetProperty("next").GetProperty("exerciseId").GetGuid();
        var right = await OkAsync(await SendAsync(client, HttpMethod.Post, $"/api/v1/student/grammar/exercises/{next}/answer", student,
            new { answers = new[] { "حرف ناسخ", "اسم ان", "خبر إن" } }));
        Assert.True(right.GetProperty("correct").GetBoolean());
        Assert.Equal(10, right.GetProperty("xpAwarded").GetInt32());
        Assert.Equal(JsonValueKind.Null, right.GetProperty("feedback").ValueKind);
        Assert.Equal(JsonValueKind.Object, right.GetProperty("next").ValueKind);

        // The Quick Check: 5 questions; 5 right makes the topic Mastered.
        var quiz = await OkAsync(await SendAsync(client, HttpMethod.Post, "/api/v1/student/grammar/topics/inna/quick-check", student));
        Assert.Equal(5, quiz.GetProperty("questions").GetArrayLength());
        var quizResult = await OkAsync(await SendAsync(client, HttpMethod.Post,
            $"/api/v1/student/grammar/quick-checks/{quiz.GetProperty("exerciseId").GetGuid()}/answer", student, new { answers = new[] { 0, 1, 2, 0, 1 } }));
        Assert.Equal(5, quizResult.GetProperty("correct").GetInt32());
        Assert.Equal("Mastered", quizResult.GetProperty("status").GetString());
        Assert.Equal(20, quizResult.GetProperty("xpAwarded").GetInt32());

        var inna = (await OkAsync(await client.GetAsync("/api/v1/student/grammar/topics", student))).EnumerateArray()
            .Single(t => t.GetProperty("key").GetString() == "inna");
        Assert.Equal("Mastered", inna.GetProperty("status").GetString());
        Assert.Equal(1, inna.GetProperty("rightSentences").GetInt32());
        Assert.Equal(5, inna.GetProperty("quickCheckScore").GetInt32());
    }

    [Fact]
    public async Task A_teacher_reviews_a_passage_before_the_students_see_it()
    {
        var (factory, client, teacher, student) = await StartAsync();
        await using var owned = factory;

        Assert.Equal("PASSAGE_EMPTY", (await (await SendAsync(client, HttpMethod.Post, "/api/v1/teacher/grammar/passages", teacher, new { title = "x" })).JsonAsync())
            .GetProperty("code").GetString());
        var draft = await OkAsync(await SendAsync(client, HttpMethod.Post, "/api/v1/teacher/grammar/passages", teacher,
            new { title = "قطعة الأسبوع", imageBase64 = Convert.ToBase64String(new byte[64]), mimeType = "image/png" }));
        Assert.False(draft.GetProperty("isPublished").GetBoolean());
        Assert.Equal("إنّ محمدًا مجتهدٌ", draft.GetProperty("sourceText").GetString());
        var id = draft.GetProperty("id").GetGuid();
        Assert.DoesNotContain((await OkAsync(await client.GetAsync("/api/v1/student/grammar/passages", student))).EnumerateArray(),
            p => p.GetProperty("id").GetGuid() == id);

        // The teacher fixes a word's explanation, then publishes.
        var sentences = JsonSerializer.Deserialize<List<Dictionary<string, object>>>(draft.GetProperty("sentences").GetRawText())!;
        var edited = await OkAsync(await SendAsync(client, HttpMethod.Put, $"/api/v1/teacher/grammar/passages/{id}", teacher, new
        {
            sentences = new[]
            {
                new
                {
                    text = "إنّ محمدًا مجتهدٌ",
                    words = new[]
                    {
                        new { word = "إنّ", role = "حرف توكيد ونصب", @case = "مبني", sign = "الفتح", explanation = "حرف ناسخ", color = "gray" },
                        new { word = "محمدًا", role = "اسم إنّ", @case = "منصوب", sign = "الفتحة", explanation = "راجعها المدرس", color = "green" },
                        new { word = "مجتهدٌ", role = "خبر إنّ", @case = "مرفوع", sign = "الضمة", explanation = "", color = "blue" },
                    },
                },
            },
        }));
        Assert.Single(sentences);
        Assert.Equal("راجعها المدرس", edited.GetProperty("sentences")[0].GetProperty("words")[1].GetProperty("explanation").GetString());
        await OkAsync(await SendAsync(client, HttpMethod.Post, $"/api/v1/teacher/grammar/passages/{id}/publish", teacher));

        var seen = (await OkAsync(await client.GetAsync("/api/v1/student/grammar/passages", student))).EnumerateArray()
            .Single(p => p.GetProperty("id").GetGuid() == id);
        Assert.True(seen.GetProperty("byTeacher").GetBoolean());

        // A student's own passage is for them only.
        var mine = await OkAsync(await SendAsync(client, HttpMethod.Post, "/api/v1/student/grammar/passages", student, new { text = "إنّ العلم نور" }));
        Assert.False(mine.GetProperty("byTeacher").GetBoolean());
        Assert.DoesNotContain((await OkAsync(await client.GetAsync("/api/v1/teacher/grammar/passages", teacher))).EnumerateArray(),
            p => p.GetProperty("id").GetGuid() == mine.GetProperty("id").GetGuid());

        Assert.Equal(HttpStatusCode.NoContent, (await SendAsync(client, HttpMethod.Delete, $"/api/v1/teacher/grammar/passages/{id}", teacher)).StatusCode);
    }

    [Fact]
    public async Task Without_the_AI_service_the_features_answer_ai_unavailable()
    {
        await using var factory = new ApiFactory();
        await using var offline = factory.WithWebHostBuilder(b => b.UseSetting("TeachingAi:Mode", "Http"));
        var client = offline.CreateClient();
        var student = await client.LoginForTokenAsync();

        var response = await SendAsync(client, HttpMethod.Post, "/api/v1/student/grammar/topics/inna/lesson", student);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Equal("AI_UNAVAILABLE", (await response.JsonAsync()).GetProperty("code").GetString());
    }
}
