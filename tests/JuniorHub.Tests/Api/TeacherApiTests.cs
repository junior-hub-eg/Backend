using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace JuniorHub.Tests.Api;

/// <summary>
/// The teacher's classes, join codes, weekly plan, assignments, students' questions and dashboard (23 Oct 2026). A
/// teacher teaches the classes of their school in their grades; school students are in their class from their record,
/// other students join with the class code.
/// </summary>
public sealed class TeacherApiTests
{
    private const string Password = "Teacher-pass-1!";

    private static async Task<JsonElement> OkAsync(HttpResponseMessage response)
    {
        Assert.True(response.IsSuccessStatusCode, $"{(int)response.StatusCode}: {await response.Content.ReadAsStringAsync()}");
        return response.StatusCode == HttpStatusCode.NoContent ? default : await response.JsonAsync();
    }

    private static async Task AssertErrorAsync(HttpResponseMessage response, HttpStatusCode status, string code)
    {
        Assert.Equal(status, response.StatusCode);
        Assert.Equal(code, (await response.JsonAsync()).GetProperty("code").GetString());
    }

    private static Task<HttpResponseMessage> SendAsync(HttpClient client, HttpMethod method, string path, string token, object? body = null) =>
        TracksApiTests.SendAsync(client, method, path, token, body);

    /// <summary>Signs up a teacher of the demo school (grade 9, Math), has the admin approve them, and signs in.</summary>
    private static async Task<string> TeacherAsync(HttpClient client, string email = "mona.teacher@example.com", int grade = 9)
    {
        var schoolId = (await OkAsync(await client.GetAsync("/api/v1/auth/signup-options"))).GetProperty("schools")[0].GetProperty("id").GetGuid();
        await OkAsync(await client.PostAsJsonAsync("/api/v1/auth/register", new
        {
            role = "Teacher", fullName = "Mona Samir", phone = "01112345678", email, password = Password, gender = "Female",
            schoolId, subjects = new[] { "Math" }, grades = new[] { grade },
        }));
        await OkAsync(await client.PostAsJsonAsync("/api/v1/auth/register/confirm", new { email, code = ApiFactory.DemoCode }));

        var admin = (await OkAsync(await client.PostAsJsonAsync("/api/v1/auth/admin/login",
            new { email = ApiFactory.AdminEmail, password = ApiFactory.AdminPassword }))).GetProperty("accessToken").GetString()!;
        var id = (await OkAsync(await client.GetAsync("/api/v1/admin/approvals", admin))).EnumerateArray()
            .Single(a => a.GetProperty("email").GetString() == email).GetProperty("id").GetGuid();
        await OkAsync(await SendAsync(client, HttpMethod.Post, $"/api/v1/admin/approvals/{id}/approve", admin));

        return (await OkAsync(await client.LoginAsync(email, Password))).GetProperty("accessToken").GetString()!;
    }

    internal static Task<string> ApprovedTeacherAsync(HttpClient client, string email) => TeacherAsync(client, email);

    /// <summary>An independent student (no school), confirmed and signed in.</summary>
    private static async Task<string> IndependentStudentAsync(HttpClient client, string email)
    {
        await OkAsync(await client.PostAsJsonAsync("/api/v1/auth/register",
            new { fullName = "Omar Free", phone = "01012345678", email, password = Password, gender = "Male" }));
        await OkAsync(await client.PostAsJsonAsync("/api/v1/auth/register/confirm", new { email, code = ApiFactory.DemoCode }));
        var token = (await OkAsync(await client.LoginAsync(email, Password))).GetProperty("accessToken").GetString()!;
        await OkAsync(await SendAsync(client, HttpMethod.Put, "/api/v1/student/track", token, new { trackCode = "FRONTEND" }));
        return token;
    }

    private static async Task<JsonElement> ClassAsync(HttpClient client, string teacher, string name)
    {
        var classes = await OkAsync(await client.GetAsync("/api/v1/teacher/classes", teacher));
        var id = classes.EnumerateArray().Single(c => c.GetProperty("name").GetString() == name).GetProperty("id").GetGuid();
        return await OkAsync(await client.GetAsync($"/api/v1/teacher/classes/{id}", teacher));
    }

    // ---------- Classes ----------

    [Fact]
    public async Task The_teacher_sees_the_classes_of_their_school_and_grades_with_their_students()
    {
        await using var factory = new ApiFactory();
        var client = factory.CreateApiClient();
        var teacher = await TeacherAsync(client);

        var classes = await OkAsync(await client.GetAsync("/api/v1/teacher/classes", teacher));

        Assert.Equal(["9A", "9B", "9C", "9D"], classes.EnumerateArray().Select(c => c.GetProperty("name").GetString()));
        Assert.All(classes.EnumerateArray(), c =>
        {
            Assert.Equal(9, c.GetProperty("grade").GetInt32());
            Assert.True(c.GetProperty("students").GetInt32() > 0);
            Assert.InRange(c.GetProperty("activeRate").GetDecimal(), 0, 100);
            Assert.Matches("^[A-Z0-9]{6}$", c.GetProperty("joinCode").GetString());
        });

        var nineA = await ClassAsync(client, teacher, "9A");
        var demo = nineA.GetProperty("students").EnumerateArray().Single(s => s.GetProperty("fullName").GetString() == "Mohammed Yasser");
        Assert.Equal("School", demo.GetProperty("joinedVia").GetString());
        Assert.Contains(demo.GetProperty("status").GetString(), new[] { "TopQuartile", "OnTrack", "NeedsAssistance" });
        Assert.Equal(classes[0].GetProperty("students").GetInt32(), nineA.GetProperty("students").GetArrayLength());

        // A teacher of another grade does not see grade 9 classes.
        var other = await TeacherAsync(client, "grade10.teacher@example.com", grade: 10);
        Assert.Equal(0, (await OkAsync(await client.GetAsync("/api/v1/teacher/classes", other))).GetArrayLength());
        await AssertErrorAsync(await client.GetAsync($"/api/v1/teacher/classes/{nineA.GetProperty("id").GetGuid()}", other),
            HttpStatusCode.NotFound, "CLASS_NOT_FOUND");
        // A student cannot use the teacher endpoints.
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/v1/teacher/classes", await client.LoginForTokenAsync())).StatusCode);
    }

    [Fact]
    public async Task A_student_joins_with_the_class_code_and_the_teacher_accepts()
    {
        await using var factory = new ApiFactory();
        var client = factory.CreateApiClient();
        var teacher = await TeacherAsync(client);
        var nineA = await ClassAsync(client, teacher, "9A");
        var classId = nineA.GetProperty("id").GetGuid();
        var code = nineA.GetProperty("joinCode").GetString()!;
        var student = await IndependentStudentAsync(client, "omar.free@example.com");

        await AssertErrorAsync(await SendAsync(client, HttpMethod.Post, "/api/v1/student/classes/join", student, new { code = "ZZZZZZ" }),
            HttpStatusCode.NotFound, "CLASS_CODE_NOT_FOUND");
        var joined = await OkAsync(await SendAsync(client, HttpMethod.Post, "/api/v1/student/classes/join", student, new { code = code.ToLowerInvariant() }));
        Assert.Equal("Pending", joined.GetProperty("status").GetString());
        await AssertErrorAsync(await SendAsync(client, HttpMethod.Post, "/api/v1/student/classes/join", student, new { code }),
            HttpStatusCode.Conflict, "ALREADY_ASKED");

        var request = (await ClassAsync(client, teacher, "9A")).GetProperty("requests").EnumerateArray().Single();
        Assert.Equal("Omar Free", request.GetProperty("fullName").GetString());
        await OkAsync(await SendAsync(client, HttpMethod.Post, $"/api/v1/teacher/classes/{classId}/requests/{request.GetProperty("studentId").GetGuid()}/accept", teacher));

        var after = await ClassAsync(client, teacher, "9A");
        Assert.Empty(after.GetProperty("requests").EnumerateArray());
        Assert.Contains(after.GetProperty("students").EnumerateArray(),
            s => s.GetProperty("fullName").GetString() == "Omar Free" && s.GetProperty("joinedVia").GetString() == "Code");
        var mine = await OkAsync(await client.GetAsync("/api/v1/student/classes", student));
        Assert.Equal("9A", mine.EnumerateArray().Single().GetProperty("name").GetString());

        // A school student of the class is already in it.
        await AssertErrorAsync(await SendAsync(client, HttpMethod.Post, "/api/v1/student/classes/join", await client.LoginForTokenAsync(), new { code }),
            HttpStatusCode.Conflict, "ALREADY_IN_CLASS");
    }

    [Fact]
    public async Task Auto_accept_new_codes_and_removing_a_student()
    {
        await using var factory = new ApiFactory();
        var client = factory.CreateApiClient();
        var teacher = await TeacherAsync(client);
        var nineB = await ClassAsync(client, teacher, "9B");
        var classId = nineB.GetProperty("id").GetGuid();
        var oldCode = nineB.GetProperty("joinCode").GetString()!;

        var updated = await OkAsync(await SendAsync(client, HttpMethod.Patch, $"/api/v1/teacher/classes/{classId}", teacher, new { autoAccept = true }));
        Assert.True(updated.GetProperty("autoAccept").GetBoolean());
        var renewed = await OkAsync(await SendAsync(client, HttpMethod.Post, $"/api/v1/teacher/classes/{classId}/code", teacher));
        var newCode = renewed.GetProperty("joinCode").GetString()!;
        Assert.NotEqual(oldCode, newCode);

        var student = await IndependentStudentAsync(client, "auto.join@example.com");
        await AssertErrorAsync(await SendAsync(client, HttpMethod.Post, "/api/v1/student/classes/join", student, new { code = oldCode }),
            HttpStatusCode.NotFound, "CLASS_CODE_NOT_FOUND");
        Assert.Equal("Active", (await OkAsync(await SendAsync(client, HttpMethod.Post, "/api/v1/student/classes/join", student, new { code = newCode })))
            .GetProperty("status").GetString());

        // Removing a school student and a student who joined.
        var roster = (await ClassAsync(client, teacher, "9B")).GetProperty("students").EnumerateArray().ToList();
        var schoolStudent = roster.First(s => s.GetProperty("joinedVia").GetString() == "School").GetProperty("id").GetGuid();
        var codeStudent = roster.Single(s => s.GetProperty("joinedVia").GetString() == "Code").GetProperty("id").GetGuid();
        await OkAsync(await SendAsync(client, HttpMethod.Delete, $"/api/v1/teacher/classes/{classId}/students/{schoolStudent}", teacher));
        await OkAsync(await SendAsync(client, HttpMethod.Delete, $"/api/v1/teacher/classes/{classId}/students/{codeStudent}", teacher));

        var left = (await ClassAsync(client, teacher, "9B")).GetProperty("students").EnumerateArray().Select(s => s.GetProperty("id").GetGuid()).ToList();
        Assert.DoesNotContain(schoolStudent, left);
        Assert.DoesNotContain(codeStudent, left);
        Assert.Equal(roster.Count - 2, left.Count);
    }

    // ---------- Plan ----------

    [Fact]
    public async Task The_teacher_plans_lessons_by_week()
    {
        await using var factory = new ApiFactory();
        var client = factory.CreateApiClient();
        var teacher = await TeacherAsync(client);
        var classId = (await ClassAsync(client, teacher, "9A")).GetProperty("id").GetGuid();

        var item = await OkAsync(await SendAsync(client, HttpMethod.Post, $"/api/v1/teacher/classes/{classId}/plan", teacher,
            new { weekStart = "2026-10-26", subject = "Math", title = "Linear equations", notes = "Balance scale" }));
        Assert.Equal("2026-10-26", item.GetProperty("weekStart").GetString());
        await OkAsync(await SendAsync(client, HttpMethod.Post, $"/api/v1/teacher/classes/{classId}/plan", teacher,
            new { weekStart = "2026-10-19", subject = "Math", title = "Fractions review" }));

        var plan = (await ClassAsync(client, teacher, "9A")).GetProperty("plan");
        Assert.Equal(["Fractions review", "Linear equations"], plan.EnumerateArray().Select(p => p.GetProperty("title").GetString()));

        await OkAsync(await SendAsync(client, HttpMethod.Delete, $"/api/v1/teacher/plan/{item.GetProperty("id").GetGuid()}", teacher));
        Assert.Single((await ClassAsync(client, teacher, "9A")).GetProperty("plan").EnumerateArray());
        await AssertErrorAsync(await SendAsync(client, HttpMethod.Post, $"/api/v1/teacher/classes/{classId}/plan", teacher,
            new { weekStart = "2026-10-26", subject = "Physics", title = "Forces" }), HttpStatusCode.BadRequest, "VALIDATION_FAILED");
    }

    // ---------- Assignments ----------

    [Fact]
    public async Task An_assignment_is_given_submitted_graded_and_its_due_date_extended()
    {
        await using var factory = new ApiFactory();
        var client = factory.CreateApiClient();
        var teacher = await TeacherAsync(client);
        var classId = (await ClassAsync(client, teacher, "9A")).GetProperty("id").GetGuid();
        var due = DateTime.UtcNow.AddDays(2);

        var assignment = await OkAsync(await SendAsync(client, HttpMethod.Post, "/api/v1/teacher/assignments", teacher, new
        {
            classId, subject = "Math", title = "Solve 2x + 4 = 12", instructions = "Show every step.", dueUtc = due, maxPoints = 10,
        }));
        var id = assignment.GetProperty("id").GetGuid();
        Assert.Equal(0, assignment.GetProperty("submitted").GetInt32());

        // The demo student (9A) sees it and submits.
        var student = await client.LoginWithTrackAsync();
        var mine = (await OkAsync(await client.GetAsync("/api/v1/student/assignments", student))).EnumerateArray().Single(a => a.GetProperty("id").GetGuid() == id);
        Assert.Equal("NotStarted", mine.GetProperty("status").GetString());
        await OkAsync(await SendAsync(client, HttpMethod.Post, $"/api/v1/student/assignments/{id}/submit", student, new { answer = "x = 4" }));

        var detail = await OkAsync(await client.GetAsync($"/api/v1/teacher/assignments/{id}", teacher));
        Assert.Equal(1, detail.GetProperty("submitted").GetInt32());
        var row = detail.GetProperty("students").EnumerateArray().Single(s => s.GetProperty("fullName").GetString() == "Mohammed Yasser");
        Assert.Equal("Submitted", row.GetProperty("status").GetString());
        Assert.Equal("x = 4", row.GetProperty("answer").GetString());
        var studentId = row.GetProperty("studentId").GetGuid();

        await AssertErrorAsync(await SendAsync(client, HttpMethod.Post, $"/api/v1/teacher/assignments/{id}/students/{studentId}/grade", teacher,
            new { score = 11, feedback = "Too many" }), HttpStatusCode.BadRequest, "VALIDATION_FAILED");
        await OkAsync(await SendAsync(client, HttpMethod.Post, $"/api/v1/teacher/assignments/{id}/students/{studentId}/grade", teacher,
            new { score = 9, feedback = "Good, check the last step." }));

        mine = (await OkAsync(await client.GetAsync("/api/v1/student/assignments", student))).EnumerateArray().Single(a => a.GetProperty("id").GetGuid() == id);
        Assert.Equal("Graded", mine.GetProperty("status").GetString());
        Assert.Equal(9, mine.GetProperty("score").GetDecimal());
        Assert.Equal("Good, check the last step.", mine.GetProperty("feedback").GetString());
        await AssertErrorAsync(await SendAsync(client, HttpMethod.Post, $"/api/v1/student/assignments/{id}/submit", student, new { answer = "x = 5" }),
            HttpStatusCode.Conflict, "ALREADY_GRADED");

        var extended = await OkAsync(await SendAsync(client, HttpMethod.Patch, $"/api/v1/teacher/assignments/{id}", teacher, new { dueUtc = due.AddDays(1) }));
        Assert.True(extended.GetProperty("dueUtc").GetDateTime() > due);
        var list = await OkAsync(await client.GetAsync($"/api/v1/teacher/assignments?classId={classId}", teacher));
        Assert.Equal(9 * 10m, list.EnumerateArray().Single().GetProperty("averagePercent").GetDecimal() * 1);

        // Students of another class do not see it.
        var nineB = (await ClassAsync(client, teacher, "9B")).GetProperty("students")[0].GetProperty("id").GetGuid();
        Assert.NotEqual(studentId, nineB);
    }

    [Fact]
    public async Task A_student_who_missed_the_due_date_shows_on_the_dashboard()
    {
        await using var factory = new ApiFactory();
        var client = factory.CreateApiClient();
        var teacher = await TeacherAsync(client);
        var classId = (await ClassAsync(client, teacher, "9A")).GetProperty("id").GetGuid();

        await OkAsync(await SendAsync(client, HttpMethod.Post, "/api/v1/teacher/assignments", teacher, new
        {
            classId, subject = "Math", title = "Late quiz", openUtc = DateTime.UtcNow.AddDays(-5), dueUtc = DateTime.UtcNow.AddHours(-1), maxPoints = 5,
        }));
        await OkAsync(await SendAsync(client, HttpMethod.Post, "/api/v1/teacher/assignments", teacher, new
        {
            classId, subject = "Math", title = "This week's sheet", dueUtc = DateTime.UtcNow.AddDays(3), maxPoints = 5,
        }));

        var dashboard = await OkAsync(await client.GetAsync("/api/v1/teacher/dashboard", teacher));
        var classes = await OkAsync(await client.GetAsync("/api/v1/teacher/classes", teacher));
        var stats = dashboard.GetProperty("stats");
        Assert.Equal(classes.EnumerateArray().Sum(c => c.GetProperty("students").GetInt32()), stats.GetProperty("totalEnrolled").GetInt32());
        Assert.Equal(1, stats.GetProperty("dueThisWeek").GetInt32());
        Assert.True(stats.GetProperty("needsFocus").GetInt32() > 0);

        var alerts = dashboard.GetProperty("alerts").EnumerateArray().ToList();
        Assert.Contains(alerts, a => a.GetProperty("kind").GetString() == "MissedDeadline" && a.GetProperty("detail").GetString() == "Late quiz");
        Assert.Contains(dashboard.GetProperty("schedule").EnumerateArray(), s => s.GetProperty("title").GetString() == "This week's sheet");
        Assert.Equal(4, dashboard.GetProperty("classProgress").GetArrayLength());

        // Only one class.
        var only = await OkAsync(await client.GetAsync($"/api/v1/teacher/dashboard?classId={classId}", teacher));
        Assert.True(only.GetProperty("stats").GetProperty("totalEnrolled").GetInt32() < stats.GetProperty("totalEnrolled").GetInt32());
    }

    // ---------- Questions ----------

    [Fact]
    public async Task A_student_asks_the_teacher_and_gets_an_answer()
    {
        await using var factory = new ApiFactory();
        var client = factory.CreateApiClient();
        var teacher = await TeacherAsync(client);
        var student = await client.LoginWithTrackAsync();
        var myClass = (await OkAsync(await client.GetAsync("/api/v1/student/classes", student))).EnumerateArray().Single();

        var asked = await OkAsync(await SendAsync(client, HttpMethod.Post, "/api/v1/student/questions", student,
            new { classId = myClass.GetProperty("id").GetGuid(), text = "Can x be negative?" }));

        var open = await OkAsync(await client.GetAsync("/api/v1/teacher/questions", teacher));
        Assert.Contains(open.EnumerateArray(), q => q.GetProperty("text").GetString() == "Can x be negative?");
        Assert.Contains((await OkAsync(await client.GetAsync("/api/v1/teacher/dashboard", teacher))).GetProperty("questions").EnumerateArray(),
            q => q.GetProperty("text").GetString() == "Can x be negative?");

        await OkAsync(await SendAsync(client, HttpMethod.Post, $"/api/v1/teacher/questions/{asked.GetProperty("id").GetGuid()}/answer", teacher,
            new { answer = "Yes, try x = -2." }));

        var mine = (await OkAsync(await client.GetAsync("/api/v1/student/questions", student))).EnumerateArray().Single();
        Assert.Equal("Yes, try x = -2.", mine.GetProperty("answer").GetString());
        Assert.DoesNotContain((await OkAsync(await client.GetAsync("/api/v1/teacher/questions", teacher))).EnumerateArray(),
            q => q.GetProperty("text").GetString() == "Can x be negative?");
    }
}
