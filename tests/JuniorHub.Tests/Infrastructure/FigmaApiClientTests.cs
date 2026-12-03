using System.Net;
using System.Text;
using JuniorHub.Infrastructure.Interns;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace JuniorHub.Tests.Infrastructure;

/// <summary>The Figma API client reads Figma's answers and sends the token; without a token it asks nothing.</summary>
public sealed class FigmaApiClientTests
{
    private sealed class Handler(Func<HttpRequestMessage, HttpResponseMessage> answer) : HttpMessageHandler
    {
        public List<HttpRequestMessage> Requests { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests.Add(request);
            return Task.FromResult(answer(request));
        }
    }

    private static HttpResponseMessage Json(string json) => new(HttpStatusCode.OK) { Content = new StringContent(json, Encoding.UTF8, "application/json") };

    private static (FigmaApiClient Client, Handler Handler) Create(string? token, Func<HttpRequestMessage, HttpResponseMessage> answer)
    {
        var handler = new Handler(answer);
        var options = Options.Create(new FigmaOptions { AccessToken = token });
        return (new FigmaApiClient(new HttpClient(handler), options, NullLogger<FigmaApiClient>.Instance), handler);
    }

    [Fact]
    public async Task Reads_versions_and_comments_with_the_token()
    {
        var (client, handler) = Create("figd_test", request => request.RequestUri!.AbsolutePath.EndsWith("/versions")
            ? Json("""
              {"versions":[
                {"id":"111","created_at":"2026-12-03T10:00:00Z","label":"Login screens","description":"v1","user":{"id":"9","handle":"Nour"}},
                {"id":"112","created_at":"2026-12-03T09:00:00Z","label":null,"description":null,"user":{"handle":"Nour"}}
              ],"pagination":{}}
              """)
            : Json("""{"comments":[{"id":"c1","message":"Bigger button","created_at":"2026-12-03T11:00:00Z","user":{"handle":"Sara"}}]}"""));

        var versions = await client.GetVersionsAsync("AbC", CancellationToken.None);
        var comments = await client.GetCommentsAsync("AbC", CancellationToken.None);

        Assert.Equal(2, versions!.Count);
        Assert.Equal(("111", "Login screens", "Nour"), (versions[0].Id, versions[0].Label, versions[0].Handle));
        Assert.Equal(new DateTime(2026, 12, 3, 10, 0, 0, DateTimeKind.Utc), versions[0].CreatedUtc);
        Assert.Null(versions[1].Label);
        Assert.Equal(("c1", "Bigger button", "Sara"), (comments![0].Id, comments[0].Message, comments[0].Handle));
        Assert.All(handler.Requests, r => Assert.Equal("figd_test", r.Headers.GetValues("X-Figma-Token").Single()));
        Assert.Equal("https://api.figma.com/v1/files/AbC/versions", handler.Requests[0].RequestUri!.ToString());
    }

    [Fact]
    public async Task A_refusal_gives_null_and_no_token_asks_nothing()
    {
        var (refused, _) = Create("figd_test", _ => new HttpResponseMessage(HttpStatusCode.Forbidden));
        Assert.Null(await refused.GetVersionsAsync("AbC", CancellationToken.None));

        var (unset, handler) = Create(null, _ => Json("{}"));
        Assert.False(unset.IsConfigured);
        Assert.Null(await unset.GetCommentsAsync("AbC", CancellationToken.None));
        Assert.Empty(handler.Requests);
    }
}
