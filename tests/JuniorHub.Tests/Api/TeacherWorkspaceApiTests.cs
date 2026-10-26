using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using JuniorHub.Infrastructure.Persistence;
using JuniorHub.Infrastructure.Seeding;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace JuniorHub.Tests.Api;

/// <summary>
/// The teacher pages of the teacher design (26 Oct 2026) on the seeded workspace: Messages, Calendar, Progress, reminders,
/// Settings and the Quick Assignment; and the grammar coach's topics (admin), questions (student) and corrections.
/// </summary>
public sealed class TeacherWorkspaceApiTests
{
    private static async Task<JsonElement> OkAsync(HttpResponseMessage response)
    {
        Assert.True(response.IsSuccessStatusCode, $"{(int)response.StatusCode}: {await response.Content.ReadAsStringAsync()}");
        return response.StatusCode == HttpStatusCode.NoContent ? default : await response.JsonAsync();
    }

    private static Task<HttpResponseMessage> SendAsync(HttpClient client, HttpMethod method, string path, string token, object? body = null) =>
        TracksApiTests.SendAsync(client, method, path, token, body);

    private static async Task<(ApiFactory Factory, HttpClient Client)> SeededAsync()
    {
        var factory = new ApiFactory();
        var client = factory.CreateApiClient();
        using var fill = factory.Services.CreateScope();
        await new TeacherWorkspaceSeed(fill.ServiceProvider.GetRequiredService<JuniorHubDbContext>(), TimeProvider.System).FillAsync(CancellationToken.None);
        return (factory, client);
    }

    [Fact]
    public async Task Each_teacher_sees_only_the_work_of_their_own_subjects_in_the_shared_classes()
    {
        var (factory, client) = await SeededAsync();
        await using var _ = factory;
        var nour = await client.LoginForTokenAsync(TeacherWorkspaceSeed.TeacherEmail);
        var mona = await client.LoginForTokenAsync(TeacherWorkspaceSeed.ArabicTeacherEmail);

        var nourWork = await OkAsync(await client.GetAsync("/api/v1/teacher/assignments", nour));
        var monaWork = await OkAsync(await client.GetAsync("/api/v1/teacher/assignments", mona));
        Assert.All(nourWork.EnumerateArray(), a => Assert.NotEqual("Language", a.GetProperty("subject").GetString()));
        Assert.All(monaWork.EnumerateArray(), a => Assert.Equal("Language", a.GetProperty("subject").GetString()));
        Assert.True(monaWork.GetArrayLength() > 0);

        // Mona cannot open Nour's assignment.
        var nourAssignment = nourWork[0].GetProperty("id").GetGuid();
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/api/v1/teacher/assignments/{nourAssignment}", mona)).StatusCode);
    }

    [Fact]
    public async Task Messages_show_channels_and_students_and_a_reply_reaches_the_student()
    {
        var (factory, client) = await SeededAsync();
        await using var _ = factory;
        var mona = await client.LoginForTokenAsync(TeacherWorkspaceSeed.ArabicTeacherEmail);

        var page = await OkAsync(await client.GetAsync("/api/v1/teacher/messages", mona));
        Assert.True(page.GetProperty("channels").GetArrayLength() > 0);
        Assert.True(page.GetProperty("stats").GetProperty("unreadDirect").GetInt32() > 0);
        var waiting = page.GetProperty("direct").EnumerateArray().First(d => d.GetProperty("unread").GetInt32() > 0);
        var studentId = waiting.GetProperty("studentId").GetGuid();

        var thread = await OkAsync(await client.GetAsync($"/api/v1/teacher/messages/students/{studentId}", mona));
        Assert.True(thread.GetProperty("messages").GetArrayLength() > 0);
        Assert.True(thread.GetProperty("deliverables").GetArrayLength() > 0);
        var after = await OkAsync(await client.GetAsync("/api/v1/teacher/messages", mona));
        Assert.Equal(0, after.GetProperty("direct").EnumerateArray().Single(d => d.GetProperty("studentId").GetGuid() == studentId).GetProperty("unread").GetInt32());

        var sent = await OkAsync(await SendAsync(client, HttpMethod.Post, $"/api/v1/teacher/messages/students/{studentId}", mona, new { text = "تمام، راجع الدرس." }));
        Assert.True(sent.GetProperty("mine").GetBoolean());
        Assert.Equal(HttpStatusCode.BadRequest, (await SendAsync(client, HttpMethod.Post, $"/api/v1/teacher/messages/students/{studentId}", mona, new { text = " " })).StatusCode);

        // A broadcast lands in the channel.
        var classId = page.GetProperty("channels")[0].GetProperty("classId").GetGuid();
        var result = await OkAsync(await SendAsync(client, HttpMethod.Post, "/api/v1/teacher/broadcast", mona, new { classId, text = "اختبار قصير يوم الخميس" }));
        Assert.Equal(1, result.GetProperty("classes").GetInt32());
        var channel = await OkAsync(await client.GetAsync($"/api/v1/teacher/messages/classes/{classId}", mona));
        Assert.Contains(channel.GetProperty("messages").EnumerateArray(), m => m.GetProperty("broadcast").GetBoolean() && m.GetProperty("text").GetString() == "اختبار قصير يوم الخميس");
    }

    [Fact]
    public async Task The_calendar_lists_events_and_due_dates_and_events_can_be_added_moved_and_removed()
    {
        var (factory, client) = await SeededAsync();
        await using var _ = factory;
        var nour = await client.LoginForTokenAsync(TeacherWorkspaceSeed.TeacherEmail);

        var week = await OkAsync(await client.GetAsync("/api/v1/teacher/calendar", nour));
        Assert.Contains(week.GetProperty("items").EnumerateArray(), i => i.GetProperty("source").GetString() == "Event");
        Assert.False(string.IsNullOrEmpty(week.GetProperty("bookingSlug").GetString()));

        var classes = await OkAsync(await client.GetAsync("/api/v1/teacher/classes", nour));
        var classId = classes[0].GetProperty("id").GetGuid();
        var start = DateTime.UtcNow.Date.AddDays(1).AddHours(9);
        var created = await OkAsync(await SendAsync(client, HttpMethod.Post, "/api/v1/teacher/calendar/events", nour,
            new { kind = "OfficeHour", title = "Extra help", classId, startUtc = start, endUtc = start.AddHours(1), location = "Room 204" }));
        var id = created.GetProperty("id").GetGuid();

        var bad = await SendAsync(client, HttpMethod.Post, "/api/v1/teacher/calendar/events", nour,
            new { kind = "OneOnOne", title = "No student", startUtc = start, endUtc = start.AddHours(1) });
        Assert.Equal(HttpStatusCode.BadRequest, bad.StatusCode);

        var moved = await OkAsync(await SendAsync(client, HttpMethod.Put, $"/api/v1/teacher/calendar/events/{id}", nour,
            new { kind = "OfficeHour", title = "Extra help", classId, startUtc = start.AddHours(2), endUtc = start.AddHours(3) }));
        Assert.Equal(start.AddHours(2), moved.GetProperty("startUtc").GetDateTime().ToUniversalTime());

        var ics = await client.GetAsync("/api/v1/teacher/calendar.ics", nour);
        Assert.Equal(HttpStatusCode.OK, ics.StatusCode);
        Assert.Contains("BEGIN:VCALENDAR", await ics.Content.ReadAsStringAsync());

        await OkAsync(await SendAsync(client, HttpMethod.Delete, $"/api/v1/teacher/calendar/events/{id}", nour));
        Assert.Equal(HttpStatusCode.NotFound, (await SendAsync(client, HttpMethod.Delete, $"/api/v1/teacher/calendar/events/{id}", nour)).StatusCode);
    }

    [Fact]
    public async Task Progress_uses_grammar_topics_for_the_Arabic_teacher_and_assignments_otherwise()
    {
        var (factory, client) = await SeededAsync();
        await using var _ = factory;
        var mona = await client.LoginForTokenAsync(TeacherWorkspaceSeed.ArabicTeacherEmail);
        var nour = await client.LoginForTokenAsync(TeacherWorkspaceSeed.TeacherEmail);

        var grammar = await OkAsync(await client.GetAsync("/api/v1/teacher/progress", mona));
        Assert.Equal("Grammar", grammar.GetProperty("basis").GetString());
        Assert.True(grammar.GetProperty("columns").GetArrayLength() >= 5);
        Assert.Contains(grammar.GetProperty("rows").EnumerateArray(), r => r.GetProperty("mastery").ValueKind == JsonValueKind.Number);
        Assert.Equal(JsonValueKind.Object, grammar.GetProperty("top").ValueKind);

        var subjects = await OkAsync(await client.GetAsync("/api/v1/teacher/progress", nour));
        Assert.Equal("Subjects", subjects.GetProperty("basis").GetString());
        Assert.True(subjects.GetProperty("columns").GetArrayLength() > 0);
    }

    [Fact]
    public async Task A_quick_assignment_and_a_reminder_notify_the_students()
    {
        var (factory, client) = await SeededAsync();
        await using var _ = factory;
        var mona = await client.LoginForTokenAsync(TeacherWorkspaceSeed.ArabicTeacherEmail);
        var classes = await OkAsync(await client.GetAsync("/api/v1/teacher/classes", mona));
        var classId = classes[0].GetProperty("id").GetGuid();

        var created = await OkAsync(await SendAsync(client, HttpMethod.Post, "/api/v1/teacher/assignments", mona, new
        {
            classId, subject = "Language", title = "واجب سريع: المفعول به", instructions = "أعرب ٣ جمل.", dueUtc = DateTime.UtcNow.AddDays(2), maxPoints = 10,
        }));
        Assert.Equal("واجب سريع: المفعول به", created.GetProperty("title").GetString());

        var students = await OkAsync(await client.GetAsync($"/api/v1/teacher/students?classId={classId}", mona));
        var student = students.GetProperty("students")[0].GetProperty("studentId").GetGuid();
        var nudge = await OkAsync(await SendAsync(client, HttpMethod.Post, $"/api/v1/teacher/students/{student}/nudge", mona,
            new { kind = "Reminder", assignmentId = created.GetProperty("id").GetGuid() }));
        Assert.Equal("Reminder", nudge.GetProperty("kind").GetString());
        Assert.Equal(HttpStatusCode.BadRequest, (await SendAsync(client, HttpMethod.Post, $"/api/v1/teacher/students/{student}/nudge", mona, new { kind = "Shout" })).StatusCode);

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<JuniorHubDbContext>();
        Assert.True(await db.Notifications.CountAsync(n => n.Type == JuniorHub.Domain.Enums.NotificationType.AssignmentPublished) > 0);
        Assert.True(await db.Notifications.AnyAsync(n => n.RecipientId == student && n.Type == JuniorHub.Domain.Enums.NotificationType.TeacherReminder));
    }

    [Fact]
    public async Task Settings_keep_the_booking_link_unique()
    {
        var (factory, client) = await SeededAsync();
        await using var _ = factory;
        var mona = await client.LoginForTokenAsync(TeacherWorkspaceSeed.ArabicTeacherEmail);
        var nour = await client.LoginForTokenAsync(TeacherWorkspaceSeed.TeacherEmail);

        var settings = await OkAsync(await client.GetAsync("/api/v1/teacher/settings", mona));
        Assert.Equal("mona-hassan", settings.GetProperty("bookingSlug").GetString());
        var page = await OkAsync(await client.GetAsync("/api/v1/public/teachers/mona-hassan"));
        Assert.Equal("Mona Hassan", page.GetProperty("fullName").GetString());
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/api/v1/public/teachers/nobody-here")).StatusCode);
        var taken = await SendAsync(client, HttpMethod.Put, "/api/v1/teacher/settings", nour, new { bookingSlug = "mona-hassan" });
        Assert.Equal(HttpStatusCode.Conflict, taken.StatusCode);
        var saved = await OkAsync(await SendAsync(client, HttpMethod.Put, "/api/v1/teacher/settings", mona, new { bookingSlug = "ms-mona", notifyMessages = false }));
        Assert.Equal("ms-mona", saved.GetProperty("bookingSlug").GetString());
        Assert.False(saved.GetProperty("notifyMessages").GetBoolean());
        Assert.Equal(HttpStatusCode.BadRequest, (await SendAsync(client, HttpMethod.Put, "/api/v1/teacher/settings", mona, new { bookingSlug = "No Spaces!" })).StatusCode);

        // The password, from Settings.
        var wrong = await SendAsync(client, HttpMethod.Put, "/api/v1/teacher/password", mona,
            new { currentPassword = "not-it-1!", newPassword = "New-teacher-pass-2!", confirmPassword = "New-teacher-pass-2!" });
        Assert.Equal(HttpStatusCode.BadRequest, wrong.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await SendAsync(client, HttpMethod.Put, "/api/v1/teacher/password", mona,
            new { currentPassword = ApiFactory.Password, newPassword = "New-teacher-pass-2!", confirmPassword = "New-teacher-pass-2!" })).StatusCode);
        await client.LoginForTokenAsync(TeacherWorkspaceSeed.ArabicTeacherEmail, "New-teacher-pass-2!");
    }

    [Fact]
    public async Task The_admin_manages_grammar_topics_and_sees_the_teachers_corrections()
    {
        var (factory, client) = await SeededAsync();
        await using var _ = factory;
        var admin = (await OkAsync(await client.PostAsJsonAsync("/api/v1/auth/admin/login",
            new { email = ApiFactory.AdminEmail, password = ApiFactory.AdminPassword }))).GetProperty("accessToken").GetString()!;

        var topics = await OkAsync(await client.GetAsync("/api/v1/admin/grammar/topics", admin));
        Assert.Equal(8, topics.GetArrayLength());
        var withTamyeez = await OkAsync(await SendAsync(client, HttpMethod.Post, "/api/v1/admin/grammar/topics", admin, new
        {
            key = "tamyeez", titleAr = "التمييز", titleEn = "Specification", roles = new[] { "تمييز", "مميَّز" }, notes = new[] { "التمييز اسم منصوب." },
            videoUrl = "https://example.com/tamyeez.mp4",
        }));
        Assert.Equal(9, withTamyeez.GetArrayLength());
        Assert.Equal(HttpStatusCode.Conflict, (await SendAsync(client, HttpMethod.Post, "/api/v1/admin/grammar/topics", admin,
            new { key = "tamyeez", titleAr = "x", roles = new[] { "a", "b" } })).StatusCode);

        // Move the new topic first and hide "jar": students see the new order without it.
        var ids = withTamyeez.EnumerateArray().Select(t => t.GetProperty("id").GetGuid()).ToList();
        var tamyeez = withTamyeez.EnumerateArray().Single(t => t.GetProperty("key").GetString() == "tamyeez").GetProperty("id").GetGuid();
        var reordered = await OkAsync(await SendAsync(client, HttpMethod.Put, "/api/v1/admin/grammar/topics/order", admin,
            new { ids = ids.Where(i => i != tamyeez).Prepend(tamyeez).ToList() }));
        Assert.Equal("tamyeez", reordered[0].GetProperty("key").GetString());
        var jar = reordered.EnumerateArray().Single(t => t.GetProperty("key").GetString() == "jar").GetProperty("id").GetGuid();
        await OkAsync(await SendAsync(client, HttpMethod.Put, $"/api/v1/admin/grammar/topics/{jar}", admin, new { isActive = false }));

        var student = await client.LoginForTokenAsync(SeedContent.Load().School.DemoStudentEmail);
        var studentTopics = await OkAsync(await client.GetAsync("/api/v1/student/grammar/topics", student));
        Assert.Equal("tamyeez", studentTopics[0].GetProperty("key").GetString());
        Assert.Equal("https://example.com/tamyeez.mp4", studentTopics[0].GetProperty("videoUrl").GetString());
        Assert.DoesNotContain(studentTopics.EnumerateArray(), t => t.GetProperty("key").GetString() == "jar");

        var corrections = await OkAsync(await client.GetAsync("/api/v1/admin/grammar/corrections", admin));
        Assert.True(corrections.GetProperty("total").GetInt32() >= 2);
        Assert.True(corrections.GetProperty("topMistakes").GetArrayLength() > 0);
    }

    [Fact]
    public async Task A_teacher_correction_is_logged_and_the_student_can_ask_the_coach()
    {
        var (factory, client) = await SeededAsync();
        await using var _ = factory;
        var mona = await client.LoginForTokenAsync(TeacherWorkspaceSeed.ArabicTeacherEmail);
        var passages = await OkAsync(await client.GetAsync("/api/v1/teacher/grammar/passages", mona));
        var draft = passages.EnumerateArray().First(p => !p.GetProperty("isPublished").GetBoolean());
        var sentences = JsonSerializer.Deserialize<List<Dictionary<string, JsonElement>>>(draft.GetProperty("sentences").GetRawText())!;
        var words = JsonSerializer.Deserialize<List<Dictionary<string, object>>>(sentences[0]["words"].GetRawText())!;
        words[1]["role"] = "فاعل"; // a deliberate change, logged as a correction

        await OkAsync(await SendAsync(client, HttpMethod.Put, $"/api/v1/teacher/grammar/passages/{draft.GetProperty("id").GetGuid()}", mona,
            new { sentences = new[] { new { text = sentences[0]["text"].GetString(), words } } }));
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<JuniorHubDbContext>();
            Assert.True(await db.GrammarCorrections.AnyAsync(c => c.TeacherRole == "فاعل"));
        }

        var student = await client.LoginForTokenAsync(SeedContent.Load().School.DemoStudentEmail);
        var answer = await OkAsync(await SendAsync(client, HttpMethod.Post, "/api/v1/student/grammar/topics/kana/ask", student,
            new { question = "ليه الكلمة دي اسم كان؟", context = "كان الطالبُ مجتهدًا", history = new[] { new { role = "student", text = "مرحبا" } } }));
        Assert.False(string.IsNullOrWhiteSpace(answer.GetProperty("answer").GetString()));
        Assert.Equal(HttpStatusCode.NotFound, (await SendAsync(client, HttpMethod.Post, "/api/v1/student/grammar/topics/nothing/ask", student, new { question = "x" })).StatusCode);
    }

    [Fact]
    public async Task The_teacher_is_told_about_submissions_questions_and_messages_unless_turned_off()
    {
        var (factory, client) = await SeededAsync();
        await using var _ = factory;
        var mona = await client.LoginForTokenAsync(TeacherWorkspaceSeed.ArabicTeacherEmail);
        var student = await client.LoginForTokenAsync();
        var monaId = (await OkAsync(await client.GetAsync("/api/v1/teacher/me", mona))).GetProperty("id").GetGuid();

        var open = (await OkAsync(await client.GetAsync("/api/v1/student/assignments", student))).EnumerateArray()
            .First(a => a.GetProperty("subject").GetString() == "Language" && a.GetProperty("status").GetString() is "NotStarted" or "Missing");
        await OkAsync(await SendAsync(client, HttpMethod.Post, $"/api/v1/student/assignments/{open.GetProperty("id").GetGuid()}/submit", student, new { answer = "إجابتي" }));
        await SendAsync(client, HttpMethod.Put, "/api/v1/student/track", student, new { trackCode = "FRONTEND" }); // messages need a track
        await OkAsync(await SendAsync(client, HttpMethod.Post, $"/api/v1/student/conversations/{monaId}/messages", student, new { text = "أستاذة، عندي سؤال" }));

        // Questions turned off: none for the next one.
        await OkAsync(await SendAsync(client, HttpMethod.Put, "/api/v1/teacher/settings", mona, new { notifyQuestions = false }));
        var classId = (await OkAsync(await client.GetAsync("/api/v1/student/classes", student)))[0].GetProperty("id").GetGuid();
        await OkAsync(await SendAsync(client, HttpMethod.Post, "/api/v1/student/questions", student, new { classId, text = "سؤال في الواجب" }));

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<JuniorHubDbContext>();
        Assert.True(await db.Notifications.AnyAsync(n => n.RecipientId == monaId && n.Type == JuniorHub.Domain.Enums.NotificationType.SubmissionReceived));
        Assert.True(await db.Notifications.AnyAsync(n => n.RecipientId == monaId && n.Type == JuniorHub.Domain.Enums.NotificationType.TeacherMessage));
        Assert.False(await db.Notifications.AnyAsync(n => n.RecipientId == monaId && n.Type == JuniorHub.Domain.Enums.NotificationType.StudentQuestionAsked));
        // Nour still wants questions, and the class is hers too.
        var nourId = (await db.Users.SingleAsync(u => u.Email == TeacherWorkspaceSeed.TeacherEmail)).Id;
        Assert.True(await db.Notifications.AnyAsync(n => n.RecipientId == nourId && n.Type == JuniorHub.Domain.Enums.NotificationType.StudentQuestionAsked));
    }

    [Fact]
    public async Task Each_teacher_has_their_own_curriculum_and_edits_only_their_units()
    {
        var (factory, client) = await SeededAsync();
        await using var _ = factory;
        var mona = await client.LoginForTokenAsync(TeacherWorkspaceSeed.ArabicTeacherEmail);
        var nour = await client.LoginForTokenAsync(TeacherWorkspaceSeed.TeacherEmail);

        var arabic = await OkAsync(await client.GetAsync("/api/v1/teacher/curriculum?subject=Language&grade=9", mona));
        Assert.True(arabic.GetArrayLength() > 0);
        Assert.True(arabic[0].GetProperty("lessons").GetArrayLength() > 0);
        // "Math" also finds the shared units stored as "mathematics".
        Assert.True((await OkAsync(await client.GetAsync("/api/v1/teacher/curriculum?subject=Math", nour))).GetArrayLength() > 0);

        var unit = arabic[0];
        var edit = await SendAsync(client, HttpMethod.Put, $"/api/v1/teacher/curriculum/units/{unit.GetProperty("id").GetGuid()}", nour, new
        {
            titleAr = "x", titleEn = "x", descriptionAr = (string?)null, descriptionEn = (string?)null, orderIndex = 1, status = "Published",
        });
        Assert.Equal(HttpStatusCode.Forbidden, edit.StatusCode);
    }

    [Fact]
    public async Task Students_have_practice_and_a_real_teacher_of_the_school_gets_a_workspace_too()
    {
        var (factory, client) = await SeededAsync();
        await using var _ = factory;
        var mona = await client.LoginForTokenAsync(TeacherWorkspaceSeed.ArabicTeacherEmail);
        var students = await OkAsync(await client.GetAsync("/api/v1/teacher/students", mona));
        Assert.Contains(students.GetProperty("students").EnumerateArray(), s => s.GetProperty("timeSpentMinutes").GetInt32() > 0);
        Assert.Contains(students.GetProperty("students").EnumerateArray(), s => s.GetProperty("problemsSolved").GetInt32() > 0);

        // A teacher who signed up for the demo school, approved by the admin: the next fill gives them a workspace.
        var real = await TeacherApiTests.ApprovedTeacherAsync(client, "real.teacher@example.com");
        using (var fill = factory.Services.CreateScope())
            await new TeacherWorkspaceSeed(fill.ServiceProvider.GetRequiredService<JuniorHubDbContext>(), TimeProvider.System).FillAsync(CancellationToken.None);
        Assert.True((await OkAsync(await client.GetAsync("/api/v1/teacher/assignments", real))).GetArrayLength() > 0);
        Assert.True((await OkAsync(await client.GetAsync("/api/v1/teacher/calendar", real))).GetProperty("items").GetArrayLength() > 0);
        Assert.Contains((await OkAsync(await client.GetAsync("/api/v1/teacher/messages", real))).GetProperty("direct").EnumerateArray(),
            d => d.GetProperty("lastText").ValueKind == JsonValueKind.String);
    }

    [Fact]
    public async Task Topics_saved_with_the_first_role_names_take_the_Nahw_Coach_names()
    {
        var (factory, client) = await SeededAsync();
        await using var _ = factory;
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<JuniorHubDbContext>();
            var inna = await db.GrammarTopics.SingleAsync(t => t.Key == "inna");
            inna.Roles = "حرف توكيد ونصب,اسم إنّ,خبر إنّ";
            var kana = await db.GrammarTopics.SingleAsync(t => t.Key == "kana");
            kana.Roles = "فعل ناسخ,اسم كان,خبر كان,أخت كان"; // the admin's own edit stays
            await db.SaveChangesAsync();
        }

        var student = await client.LoginForTokenAsync();
        var topics = (await OkAsync(await client.GetAsync("/api/v1/student/grammar/topics", student))).EnumerateArray().ToList();
        Assert.Equal(["حرف ناسخ", "اسم إنّ", "خبر إنّ"], topics.Single(t => t.GetProperty("key").GetString() == "inna").GetProperty("roles").EnumerateArray().Select(r => r.GetString()));
        Assert.Contains("أخت كان", topics.Single(t => t.GetProperty("key").GetString() == "kana").GetProperty("roles").EnumerateArray().Select(r => r.GetString()));
    }

    [Fact]
    public async Task A_student_deletes_their_own_passage_but_not_a_teachers()
    {
        var (factory, client) = await SeededAsync();
        await using var _ = factory;
        var student = await client.LoginForTokenAsync();
        var mine = await OkAsync(await SendAsync(client, HttpMethod.Post, "/api/v1/student/grammar/passages", student, new { text = "إنّ العلمَ نورٌ." }));
        var all = await OkAsync(await client.GetAsync("/api/v1/student/grammar/passages", student));
        var teachers = all.EnumerateArray().First(p => p.GetProperty("byTeacher").GetBoolean()).GetProperty("id").GetGuid();

        Assert.Equal(HttpStatusCode.NotFound, (await SendAsync(client, HttpMethod.Delete, $"/api/v1/student/grammar/passages/{teachers}", student)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await SendAsync(client, HttpMethod.Delete, $"/api/v1/student/grammar/passages/{mine.GetProperty("id").GetGuid()}", student)).StatusCode);
        var after = await OkAsync(await client.GetAsync("/api/v1/student/grammar/passages", student));
        Assert.DoesNotContain(after.EnumerateArray(), p => p.GetProperty("id").GetGuid() == mine.GetProperty("id").GetGuid());
    }

    [Fact]
    public async Task A_teacher_adds_a_class_students_join_it_and_an_empty_class_can_be_removed()
    {
        var (factory, client) = await SeededAsync();
        await using var _ = factory;
        var mona = await client.LoginForTokenAsync(TeacherWorkspaceSeed.ArabicTeacherEmail);

        var created = await OkAsync(await SendAsync(client, HttpMethod.Post, "/api/v1/teacher/classes", mona, new { grade = 9, name = "9e" }));
        Assert.Equal("9E", created.GetProperty("name").GetString());
        var code = created.GetProperty("joinCode").GetString();
        Assert.Equal(HttpStatusCode.Conflict, (await SendAsync(client, HttpMethod.Post, "/api/v1/teacher/classes", mona, new { grade = 9, name = "9E" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await SendAsync(client, HttpMethod.Post, "/api/v1/teacher/classes", mona, new { grade = 11, name = "11A" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await SendAsync(client, HttpMethod.Post, "/api/v1/teacher/classes", mona, new { grade = 9, name = "" })).StatusCode);
        Assert.Contains((await OkAsync(await client.GetAsync("/api/v1/teacher/classes", mona))).EnumerateArray(), c => c.GetProperty("name").GetString() == "9E");

        // An empty class goes away; a class with someone waiting to join does not.
        var empty = await OkAsync(await SendAsync(client, HttpMethod.Post, "/api/v1/teacher/classes", mona, new { grade = 9, name = "9F" }));
        Assert.Equal(HttpStatusCode.NoContent, (await SendAsync(client, HttpMethod.Delete, $"/api/v1/teacher/classes/{empty.GetProperty("id").GetGuid()}", mona)).StatusCode);
        var student = await client.LoginForTokenAsync();
        await OkAsync(await SendAsync(client, HttpMethod.Post, "/api/v1/student/classes/join", student, new { code }));
        Assert.Equal(HttpStatusCode.Conflict, (await SendAsync(client, HttpMethod.Delete, $"/api/v1/teacher/classes/{created.GetProperty("id").GetGuid()}", mona)).StatusCode);
    }

    [Fact]
    public async Task A_teacher_adds_a_student_by_email_and_emails_the_invite_link()
    {
        var (factory, client) = await SeededAsync();
        await using var _ = factory;
        var mona = await client.LoginForTokenAsync(TeacherWorkspaceSeed.ArabicTeacherEmail);
        var created = await OkAsync(await SendAsync(client, HttpMethod.Post, "/api/v1/teacher/classes", mona, new { grade = 9, name = "9X" }));
        var classId = created.GetProperty("id").GetGuid();
        var code = created.GetProperty("joinCode").GetString();

        var added = await OkAsync(await SendAsync(client, HttpMethod.Post, $"/api/v1/teacher/classes/{classId}/students", mona, new { email = ApiFactory.DemoEmail }));
        Assert.Contains(added.GetProperty("students").EnumerateArray(), s => s.GetProperty("email").GetString() == ApiFactory.DemoEmail);
        Assert.Equal(HttpStatusCode.Conflict, (await SendAsync(client, HttpMethod.Post, $"/api/v1/teacher/classes/{classId}/students", mona, new { email = ApiFactory.DemoEmail })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await SendAsync(client, HttpMethod.Post, $"/api/v1/teacher/classes/{classId}/students", mona, new { email = "nobody@example.com" })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await SendAsync(client, HttpMethod.Post, $"/api/v1/teacher/classes/{classId}/students", mona, new { email = TeacherWorkspaceSeed.TeacherEmail })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await SendAsync(client, HttpMethod.Post, $"/api/v1/teacher/classes/{classId}/students", mona, new { email = "not-an-email" })).StatusCode);

        var student = await client.LoginForTokenAsync();
        Assert.Contains((await OkAsync(await client.GetAsync("/api/v1/student/classes", student))).EnumerateArray(),
            c => c.GetProperty("id").GetGuid() == classId && c.GetProperty("status").GetString() == "Active");

        var invite = await OkAsync(await SendAsync(client, HttpMethod.Post, $"/api/v1/teacher/classes/{classId}/invite", mona, new { email = "new.kid@example.com" }));
        Assert.EndsWith($"/join/{code}", invite.GetProperty("link").GetString());
        Assert.False(invite.GetProperty("hasAccount").GetBoolean());
    }
}
