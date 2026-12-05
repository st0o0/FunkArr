using FunkArr.ArrApi.Newznab.Services;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace FunkArr.ArrApi.Tests.Newznab;

public sealed class NewznabFeedCacheHostTests : IAsyncLifetime
{
    private WebApplication _app = null!;
    private HttpClient _client = null!;
    private int _calls;

    public async ValueTask InitializeAsync()
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Services.AddOutputCache(NewznabFeedCache.AddPolicy);
        _app = builder.Build();
        _app.UseOutputCache();
        _app.MapGet("/index/api", () => $"call {Interlocked.Increment(ref _calls)}")
            .CacheOutput(NewznabFeedCache.PolicyName);
        await _app.StartAsync();
        _client = _app.GetTestClient();
    }

    public async ValueTask DisposeAsync()
    {
        _client.Dispose();
        await _app.DisposeAsync();
    }

    [Fact]
    public async Task Different_host_is_a_cache_miss()
    {
        var first = await Get("a.example");
        var second = await Get("b.example");
        var repeat = await Get("a.example");

        Assert.Multiple(
            () => Assert.Equal("call 1", first),
            () => Assert.Equal("call 2", second),
            () => Assert.Equal("call 1", repeat));
    }

    private async Task<string> Get(string host)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "/index/api?t=tvsearch&offset=0&limit=100&apikey=key");
        request.Headers.Host = host;
        using var response = await _client.SendAsync(request, TestContext.Current.CancellationToken);
        return await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
    }
}
