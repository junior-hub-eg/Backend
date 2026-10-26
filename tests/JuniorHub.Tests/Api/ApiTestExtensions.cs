using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace JuniorHub.Tests.Api;

internal static class ApiTestExtensions
{
    public static Task<HttpResponseMessage> LoginAsync(this HttpClient client, string email, string password, bool rememberMe = false) =>
        client.PostAsJsonAsync("/api/v1/auth/login", new { email, password, rememberMe });

    public static Task<HttpResponseMessage> PostJsonAsync(this HttpClient client, string path, object body) =>
        client.PostAsJsonAsync(path, body);

    /// <summary>
    /// Signs in and, when the student has no track yet (the demo student), chooses one: every endpoint except Find your
    /// track needs a track (RequireTrackFilter).
    /// </summary>
    public static async Task<string> LoginWithTrackAsync(this HttpClient client, string email = ApiFactory.DemoEmail, string trackCode = "TESTING")
    {
        var token = await client.LoginForTokenAsync(email);
        var hub = await (await client.GetAsync("/api/v1/hub", token)).JsonAsync();
        if (hub.GetProperty("courses").GetProperty("track").ValueKind == System.Text.Json.JsonValueKind.Null)
            (await TracksApiTests.SendAsync(client, HttpMethod.Put, "/api/v1/student/track", token, new { trackCode })).EnsureSuccessStatusCode();
        return token;
    }

    public static async Task<string> LoginForTokenAsync(this HttpClient client, string email = ApiFactory.DemoEmail, string password = ApiFactory.Password)
    {
        var response = await client.LoginAsync(email, password);
        response.EnsureSuccessStatusCode();
        return (await response.JsonAsync()).GetProperty("accessToken").GetString()!;
    }

    /// <summary>Signs in on the admin login with the owner admin from the server settings.</summary>
    public static async Task<string> AdminTokenAsync(this HttpClient client)
    {
        var response = await client.PostAsJsonAsync("/api/v1/auth/admin/login", new { email = ApiFactory.AdminEmail, password = ApiFactory.AdminPassword });
        response.EnsureSuccessStatusCode();
        return (await response.JsonAsync()).GetProperty("accessToken").GetString()!;
    }

    /// <summary>
    /// Starts a track for the student as they would get it: chosen at once, or, when it became a request because they
    /// learn another track (26 Oct 2026), approved by the admin. Returns the student's choice after it applies.
    /// </summary>
    public static async Task<JsonElement> StartTrackAsync(this HttpClient client, string token, string trackCode)
    {
        var put = new HttpRequestMessage(HttpMethod.Put, "/api/v1/student/track") { Content = JsonContent.Create(new { trackCode }) };
        put.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        var chosen = await (await client.SendAsync(put)).JsonAsync();
        if (chosen.GetProperty("requestedTrack").ValueKind == JsonValueKind.Null) return chosen;

        var admin = await client.AdminTokenAsync();
        var code = chosen.GetProperty("requestedTrack").GetString();
        var requests = await (await client.GetAsync("/api/v1/admin/track-change-requests", admin)).JsonAsync();
        var id = requests.EnumerateArray().Last(r => r.GetProperty("requestedTrack").GetProperty("code").GetString() == code).GetProperty("id").GetGuid();
        var approve = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/admin/track-change-requests/{id}/approve") { Content = JsonContent.Create(new { }) };
        approve.Headers.Authorization = new AuthenticationHeaderValue("Bearer", admin);
        (await client.SendAsync(approve)).EnsureSuccessStatusCode();

        // Choosing it again now only puts it in focus, and returns the usual answer.
        var again = new HttpRequestMessage(HttpMethod.Put, "/api/v1/student/track") { Content = JsonContent.Create(new { trackCode }) };
        again.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return await (await client.SendAsync(again)).JsonAsync();
    }

    public static async Task<JsonElement> JsonAsync(this HttpResponseMessage response) =>
        JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;

    public static Task<HttpResponseMessage> GetAsync(this HttpClient client, string path, string accessToken)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, path);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        return client.SendAsync(request);
    }

    public static Task<HttpResponseMessage> PostWithCookieAsync(this HttpClient client, string path, string? cookie)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, path);
        if (cookie is not null) request.Headers.Add("Cookie", cookie);
        return client.SendAsync(request);
    }

    /// <summary>The full Set-Cookie header for the refresh cookie, or null.</summary>
    public static string? RefreshSetCookie(this HttpResponseMessage response) =>
        response.Headers.TryGetValues("Set-Cookie", out var values) ? values.FirstOrDefault(v => v.StartsWith("jh_refresh=")) : null;

    /// <summary>"jh_refresh=value", ready to send back in a Cookie header.</summary>
    public static string? RefreshCookie(this HttpResponseMessage response) => response.RefreshSetCookie()?.Split(';')[0];
}
