using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace JuniorHub.Tests.Api;

/// <summary>
/// Sign-up with a role (23 Oct 2026): a student, a monitor (Mentor role) or a school teacher (Teacher role). Students are
/// active once the email is confirmed; monitors and teachers then wait for the admin's approval.
/// </summary>
public sealed class RoleSignupApiTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private const string Password = "Signup-pass-1!";
    private readonly HttpClient _client = factory.CreateApiClient();

    private Task<HttpResponseMessage> RegisterAsync(object body) => _client.PostAsJsonAsync("/api/v1/auth/register", body);

    private async Task SignUpAndConfirmAsync(object body, string email)
    {
        await OkAsync(await RegisterAsync(body));
        await OkAsync(await _client.PostAsJsonAsync("/api/v1/auth/register/confirm", new { email, code = ApiFactory.DemoCode }));
    }

    private async Task<string> AdminAsync()
    {
        var login = await OkAsync(await _client.PostAsJsonAsync("/api/v1/auth/admin/login", new { email = ApiFactory.AdminEmail, password = ApiFactory.AdminPassword }));
        return login.GetProperty("accessToken").GetString()!;
    }

    private Task<HttpResponseMessage> SendAsync(HttpMethod method, string path, string token, object? body = null) =>
        TracksApiTests.SendAsync(_client, method, path, token, body);

    private static async Task<JsonElement> OkAsync(HttpResponseMessage response)
    {
        Assert.True(response.IsSuccessStatusCode, $"{(int)response.StatusCode}: {await response.Content.ReadAsStringAsync()}");
        return await response.JsonAsync();
    }

    private static void AssertNoContent(HttpResponseMessage response) => Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);

    private static async Task AssertErrorAsync(HttpResponseMessage response, HttpStatusCode status, string code)
    {
        Assert.Equal(status, response.StatusCode);
        Assert.Equal(code, (await response.JsonAsync()).GetProperty("code").GetString());
    }

    private async Task<Guid> SchoolIdAsync() =>
        (await OkAsync(await _client.GetAsync("/api/v1/auth/signup-options"))).GetProperty("schools")[0].GetProperty("id").GetGuid();

    private static object Monitor(string email) => new
    {
        role = "Mentor", fullName = "Mona Adel", phone = "01012345678", email, password = Password, gender = "Female",
        trackCode = "TESTING", title = "Senior QA Engineer", yearsOfExperience = 6,
    };

    private static object Teacher(string email, Guid schoolId) => new
    {
        role = "Teacher", fullName = "Hany Samir", phone = "01112345678", email, password = Password, gender = "Male",
        schoolId, subjects = new[] { "Math", "Physics" }, grades = new[] { 9, 10 },
    };

    [Fact]
    public async Task The_sign_up_page_gets_the_tracks_schools_subjects_and_grades_without_signing_in()
    {
        var options = await OkAsync(await _client.GetAsync("/api/v1/auth/signup-options"));

        Assert.Equal(8, options.GetProperty("tracks").GetArrayLength());
        Assert.True(options.GetProperty("schools").GetArrayLength() > 0);
        Assert.Equal(["Math", "Science", "Physics", "Language", "Biology", "Chemistry"], options.GetProperty("subjects").EnumerateArray().Select(s => s.GetString()));
        Assert.Equal(12, options.GetProperty("grades").GetArrayLength());
    }

    [Fact]
    public async Task A_monitor_waits_for_approval_then_signs_in_as_a_mentor()
    {
        const string email = "mona.signup@example.com";
        await SignUpAndConfirmAsync(Monitor(email), email);

        await AssertErrorAsync(await _client.LoginAsync(email, Password), HttpStatusCode.Forbidden, "ACCOUNT_PENDING_APPROVAL");

        // Students do not see a monitor waiting for approval, nor does the admin's mentor list.
        var student = await _client.LoginWithTrackAsync(trackCode: "TESTING");
        var mentors = await OkAsync(await _client.GetAsync("/api/v1/mentors?all=true", student));
        Assert.DoesNotContain(mentors.EnumerateArray(), m => m.GetProperty("fullName").GetString() == "Mona Adel");
        var admin = await AdminAsync();
        var adminMentors = await OkAsync(await _client.GetAsync("/api/v1/admin/mentors", admin));
        Assert.DoesNotContain(adminMentors.GetProperty("mentors").EnumerateArray(), m => m.GetProperty("fullName").GetString() == "Mona Adel");

        var approvals = await OkAsync(await _client.GetAsync("/api/v1/admin/approvals", admin));
        var request = approvals.EnumerateArray().Single(a => a.GetProperty("email").GetString() == email);
        Assert.Equal("Mentor", request.GetProperty("role").GetString());
        Assert.Equal("Testing", request.GetProperty("trackName").GetString());
        Assert.Equal("Senior QA Engineer", request.GetProperty("title").GetString());
        Assert.Equal(6, request.GetProperty("yearsOfExperience").GetInt32());
        Assert.True((await OkAsync(await _client.GetAsync("/api/v1/admin/overview", admin))).GetProperty("pendingApprovals").GetInt32() >= 1);

        AssertNoContent(await SendAsync(HttpMethod.Post, $"/api/v1/admin/approvals/{request.GetProperty("id").GetGuid()}/approve", admin));

        var login = await OkAsync(await _client.LoginAsync(email, Password));
        Assert.Equal("Mentor", login.GetProperty("role").GetString());
        Assert.Equal("TESTING", login.GetProperty("mentor").GetProperty("trackCode").GetString());
        mentors = await OkAsync(await _client.GetAsync("/api/v1/mentors?all=true", student));
        Assert.Contains(mentors.EnumerateArray(), m => m.GetProperty("fullName").GetString() == "Mona Adel");
        Assert.DoesNotContain((await OkAsync(await _client.GetAsync("/api/v1/admin/approvals", admin))).EnumerateArray(),
            a => a.GetProperty("email").GetString() == email);
    }

    [Fact]
    public async Task A_teacher_waits_for_approval_then_signs_in_as_a_teacher()
    {
        const string email = "hany.teacher@example.com";
        var schoolId = await SchoolIdAsync();
        await SignUpAndConfirmAsync(Teacher(email, schoolId), email);

        await AssertErrorAsync(await _client.LoginAsync(email, Password), HttpStatusCode.Forbidden, "ACCOUNT_PENDING_APPROVAL");

        var admin = await AdminAsync();
        var request = (await OkAsync(await _client.GetAsync("/api/v1/admin/approvals", admin))).EnumerateArray()
            .Single(a => a.GetProperty("email").GetString() == email);
        Assert.Equal("Teacher", request.GetProperty("role").GetString());
        Assert.False(string.IsNullOrEmpty(request.GetProperty("schoolName").GetString()));
        Assert.Equal(["Math", "Physics"], request.GetProperty("subjects").EnumerateArray().Select(s => s.GetString()));
        Assert.Equal([9, 10], request.GetProperty("grades").EnumerateArray().Select(g => g.GetInt32()));

        AssertNoContent(await SendAsync(HttpMethod.Post, $"/api/v1/admin/approvals/{request.GetProperty("id").GetGuid()}/approve", admin));

        var login = await OkAsync(await _client.LoginAsync(email, Password));
        Assert.Equal("Teacher", login.GetProperty("role").GetString());
        var token = login.GetProperty("accessToken").GetString()!;
        Assert.Equal("Hany", login.GetProperty("teacher").GetProperty("firstName").GetString());

        var me = await OkAsync(await _client.GetAsync("/api/v1/teacher/me", token));
        Assert.Equal("Hany Samir", me.GetProperty("fullName").GetString());
        Assert.Equal(schoolId, me.GetProperty("school").GetProperty("id").GetGuid());
        Assert.Equal(["Math", "Physics"], me.GetProperty("subjects").EnumerateArray().Select(s => s.GetString()));

        // A teacher is not a student, a mentor or an admin.
        Assert.Equal(HttpStatusCode.Forbidden, (await _client.GetAsync("/api/v1/hub", token)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await _client.GetAsync("/api/v1/monitor/squads", token)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await _client.GetAsync("/api/v1/admin/overview", token)).StatusCode);
    }

    [Fact]
    public async Task A_rejected_account_cannot_sign_in()
    {
        const string email = "rejected.teacher@example.com";
        await SignUpAndConfirmAsync(Teacher(email, await SchoolIdAsync()), email);
        var admin = await AdminAsync();
        var id = (await OkAsync(await _client.GetAsync("/api/v1/admin/approvals", admin))).EnumerateArray()
            .Single(a => a.GetProperty("email").GetString() == email).GetProperty("id").GetGuid();

        AssertNoContent(await SendAsync(HttpMethod.Post, $"/api/v1/admin/approvals/{id}/reject", admin, new { reason = "Not a teacher at this school." }));

        await AssertErrorAsync(await _client.LoginAsync(email, Password), HttpStatusCode.Forbidden, "ACCOUNT_REJECTED");
        Assert.DoesNotContain((await OkAsync(await _client.GetAsync("/api/v1/admin/approvals", admin))).EnumerateArray(),
            a => a.GetProperty("email").GetString() == email);
        await AssertErrorAsync(await SendAsync(HttpMethod.Post, $"/api/v1/admin/approvals/{id}/approve", admin),
            HttpStatusCode.Conflict, "NOT_WAITING_FOR_APPROVAL");
    }

    [Fact]
    public async Task An_account_waiting_for_its_email_code_is_not_in_the_approvals_yet()
    {
        const string email = "unconfirmed.monitor@example.com";
        await OkAsync(await RegisterAsync(Monitor(email)));

        var approvals = await OkAsync(await _client.GetAsync("/api/v1/admin/approvals", await AdminAsync()));

        Assert.DoesNotContain(approvals.EnumerateArray(), a => a.GetProperty("email").GetString() == email);
        await AssertErrorAsync(await _client.LoginAsync(email, Password), HttpStatusCode.Forbidden, "EMAIL_NOT_CONFIRMED");
    }

    [Fact]
    public async Task A_student_still_signs_up_without_choosing_a_role()
    {
        const string email = "plain.student@example.com";
        await SignUpAndConfirmAsync(new { fullName = "Plain Student", phone = "01012345678", email, password = Password, gender = "Male" }, email);

        Assert.Equal("Student", (await OkAsync(await _client.LoginAsync(email, Password))).GetProperty("role").GetString());
    }

    [Fact]
    public async Task Each_role_needs_its_own_details()
    {
        var common = new { fullName = "Some One", phone = "01012345678", password = Password, gender = "Male" };

        await AssertErrorAsync(await RegisterAsync(new { common.fullName, common.phone, email = "m1@example.com", common.password, common.gender, role = "Mentor" }),
            HttpStatusCode.BadRequest, "VALIDATION_FAILED");
        await AssertErrorAsync(await RegisterAsync(new { common.fullName, common.phone, email = "t1@example.com", common.password, common.gender, role = "Teacher" }),
            HttpStatusCode.BadRequest, "VALIDATION_FAILED");
        await AssertErrorAsync(await RegisterAsync(new { common.fullName, common.phone, email = "a1@example.com", common.password, common.gender, role = "Admin" }),
            HttpStatusCode.BadRequest, "VALIDATION_FAILED");
        await AssertErrorAsync(await RegisterAsync(new
            {
                common.fullName, common.phone, email = "m2@example.com", common.password, common.gender, role = "Mentor",
                trackCode = "NOPE", title = "Engineer", yearsOfExperience = 2,
            }),
            HttpStatusCode.NotFound, "TRACK_NOT_FOUND");
        await AssertErrorAsync(await RegisterAsync(new
            {
                common.fullName, common.phone, email = "t2@example.com", common.password, common.gender, role = "Teacher",
                schoolId = Guid.NewGuid(), subjects = new[] { "Math" }, grades = new[] { 9 },
            }),
            HttpStatusCode.NotFound, "SCHOOL_NOT_FOUND");
    }

    [Fact]
    public async Task Only_the_admin_handles_approvals()
    {
        var student = await _client.LoginForTokenAsync();

        Assert.Equal(HttpStatusCode.Forbidden, (await _client.GetAsync("/api/v1/admin/approvals", student)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await SendAsync(HttpMethod.Post, $"/api/v1/admin/approvals/{Guid.NewGuid()}/approve", student)).StatusCode);
        await AssertErrorAsync(await SendAsync(HttpMethod.Post, $"/api/v1/admin/approvals/{Guid.NewGuid()}/approve", await AdminAsync()),
            HttpStatusCode.NotFound, "ACCOUNT_NOT_FOUND");
    }
}
