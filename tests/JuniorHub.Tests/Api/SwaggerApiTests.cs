using System.Net;

namespace JuniorHub.Tests.Api;

public sealed class SwaggerApiTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private readonly HttpClient _client = factory.CreateApiClient();

    [Fact]
    public async Task The_openapi_document_lists_the_endpoints_with_their_descriptions()
    {
        var response = await _client.GetAsync("/swagger/v1/swagger.json");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var paths = (await response.JsonAsync()).GetProperty("paths");
        Assert.True(paths.TryGetProperty("/api/v1/auth/login", out var login));
        Assert.True(paths.TryGetProperty("/api/v1/hub", out _));
        Assert.True(paths.TryGetProperty("/api/v1/demo/reset", out _));
        Assert.Contains("Log in", login.GetProperty("post").GetProperty("summary").GetString());
    }

    [Fact]
    public async Task Swagger_ui_is_open_without_a_token()
    {
        Assert.Equal(HttpStatusCode.OK, (await _client.GetAsync("/swagger/index.html")).StatusCode);
    }
}
