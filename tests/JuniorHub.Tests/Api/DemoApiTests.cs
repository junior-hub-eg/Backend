using System.Net;
using JuniorHub.Application.Abstractions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace JuniorHub.Tests.Api;

/// <summary>Demo mode on, with a fake reset (the in-memory database cannot run the bulk deletes).</summary>
public sealed class DemoModeApiFactory : ApiFactory
{
    public const string Key = "test-demo-key-1234567890";

    public FakeDemoDataService DemoData { get; } = new();

    protected override IEnumerable<KeyValuePair<string, string>> ExtraSettings =>
        [new("Demo:Enabled", "true"), new("Demo:Key", Key)];

    protected override void ConfigureTestServices(IServiceCollection services)
    {
        services.RemoveAll<IDemoDataService>();
        services.AddSingleton<IDemoDataService>(DemoData);
    }
}

public sealed class FakeDemoDataService : IDemoDataService
{
    public int Resets { get; private set; }

    public Task<bool> SeedAsync(CancellationToken cancellationToken = default) => Task.FromResult(false);

    public Task<bool> EnsureAdminAsync(CancellationToken cancellationToken = default) => Task.FromResult(false);

    public Task ResetAsync(CancellationToken cancellationToken = default)
    {
        Resets++;
        return Task.CompletedTask;
    }
}

public sealed class DemoApiTests(DemoModeApiFactory factory) : IClassFixture<DemoModeApiFactory>
{
    private Task<HttpResponseMessage> ResetAsync(string? key)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/demo/reset");
        if (key is not null) request.Headers.Add("X-Demo-Key", key);
        return factory.CreateApiClient().SendAsync(request);
    }

    [Fact]
    public async Task Reset_needs_the_demo_key()
    {
        var missing = await ResetAsync(null);
        var wrong = await ResetAsync("wrong-key");

        foreach (var response in new[] { missing, wrong })
        {
            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
            Assert.Equal("DEMO_KEY_INVALID", (await response.JsonAsync()).GetProperty("code").GetString());
        }
        Assert.Equal(0, factory.DemoData.Resets);
    }

    [Fact]
    public async Task Reset_with_the_key_reloads_the_demo_data()
    {
        var response = await ResetAsync(DemoModeApiFactory.Key);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(1, factory.DemoData.Resets);
    }
}

public sealed class DemoOffApiTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    [Fact]
    public async Task Without_demo_mode_the_reset_endpoint_does_not_exist()
    {
        var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/demo/reset");
        request.Headers.Add("X-Demo-Key", DemoModeApiFactory.Key);

        var response = await factory.CreateApiClient().SendAsync(request);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }
}
