using System.Net;
using FunkArr.Core.Configuration;
using FunkArr.Enrichment.Tvdb;
using FunkArr.Tests.Shared;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace FunkArr.Enrichment.Tests.Tvdb;

public sealed class TvdbClientBehaviorTests
{
    private const string CacheKey = "tvdb:episodes:83214";
    private const string RequestsInstrument = "funkarr.enrichment.requests_total";
    private const string DurationInstrument = "funkarr.enrichment.duration_seconds";

    private static TvdbClient CreateClient(
        Func<HttpRequestMessage, HttpResponseMessage> respond,
        ILogger<TvdbClient>? logger = null,
        IMemoryCache? cache = null)
    {
        var monitor = new TestOptionsMonitor<TvdbOptions>(new TvdbOptions { ApiKey = "test-api-key" });
        var httpClient = new HttpClient(new StubHttpMessageHandler(respond)) { BaseAddress = new Uri("https://api4.thetvdb.com/v4/") };
        return new TvdbClient(
            httpClient, monitor, cache ?? new MemoryCache(new MemoryCacheOptions()), logger ?? NullLogger<TvdbClient>.Instance);
    }

    private static HttpResponseMessage Json(string json) =>
        new(HttpStatusCode.OK) { Content = new StringContent(json, System.Text.Encoding.UTF8, "application/json") };

    private static HttpResponseMessage Login() => Json("""{"data":{"token":"tok"}}""");

    private static HttpResponseMessage Page(string name, bool next) =>
        Json(
            "{\"data\":{\"episodes\":[{\"seasonNumber\":1,\"number\":1,\"name\":\"" + name
            + "\",\"aired\":\"2026-01-01\",\"runtime\":60}]},\"links\":{\"next\":"
            + (next ? "\"next\"" : "null") + "}}");

    private static bool IsLogin(HttpRequestMessage request) =>
        request.RequestUri!.AbsolutePath.EndsWith("login", StringComparison.Ordinal);

    [Fact]
    public async Task Cache_miss_logs_counts_miss_and_records_duration()
    {
        using var telemetry = new TelemetryRecorder();
        var logger = new RecordingLogger<TvdbClient>();
        var client = CreateClient(r => IsLogin(r) ? Login() : Page("Pilot", false), logger);

        await client.GetEpisodesAsync(83214, TestContext.Current.CancellationToken);

        Assert.Contains(logger.Entries, e =>
            e.Level == LogLevel.Debug && e.Message == "TVDB cache miss for series 83214, fetching");
        var request = Assert.Single(telemetry.Of(RequestsInstrument));
        Assert.Equal(1, request.Value);
        Assert.Equal("tvdb", request.Tags["api"]);
        Assert.Equal("miss", request.Tags["status"]);
        var duration = Assert.Single(telemetry.Of(DurationInstrument));
        Assert.Equal("tvdb", duration.Tags["api"]);
    }

    [Fact]
    public async Task Cache_hit_logs_and_counts_hit_without_duration()
    {
        var cache = new MemoryCache(new MemoryCacheOptions());
        var warmup = CreateClient(r => IsLogin(r) ? Login() : Page("Pilot", false), cache: cache);
        await warmup.GetEpisodesAsync(83214, TestContext.Current.CancellationToken);

        using var telemetry = new TelemetryRecorder();
        var logger = new RecordingLogger<TvdbClient>();
        var client = CreateClient(_ => throw new InvalidOperationException("no HTTP expected"), logger, cache);

        var episodes = await client.GetEpisodesAsync(83214, TestContext.Current.CancellationToken);

        Assert.Equal("Pilot", Assert.Single(episodes).Name);
        Assert.Equal("TVDB cache hit for series 83214", Assert.Single(logger.Entries).Message);
        var request = Assert.Single(telemetry.Of(RequestsInstrument));
        Assert.Equal("hit", request.Tags["status"]);
        Assert.Equal("tvdb", request.Tags["api"]);
        Assert.Empty(telemetry.Of(DurationInstrument));
    }

    [Fact]
    public async Task Cached_null_entry_triggers_a_fetch()
    {
        var cache = new MemoryCache(new MemoryCacheOptions());
        cache.Set<TvdbEpisode[]?>(CacheKey, null);
        var client = CreateClient(r => IsLogin(r) ? Login() : Page("Pilot", false), cache: cache);

        var episodes = await client.GetEpisodesAsync(83214, TestContext.Current.CancellationToken);

        Assert.Equal("Pilot", Assert.Single(episodes).Name);
    }

    [Fact]
    public async Task Complete_fetch_is_cached_with_size_for_size_limited_caches()
    {
        using var cache = new MemoryCache(new MemoryCacheOptions { SizeLimit = 10, TrackStatistics = true });
        var client = CreateClient(r => IsLogin(r) ? Login() : Page("Pilot", false), cache: cache);

        var episodes = await client.GetEpisodesAsync(83214, TestContext.Current.CancellationToken);

        Assert.Equal("Pilot", Assert.Single(episodes).Name);
        Assert.True(cache.TryGetValue(CacheKey, out TvdbEpisode[]? cached));
        Assert.Equal("Pilot", Assert.Single(cached!).Name);
        Assert.Equal(1, cache.GetCurrentStatistics()!.CurrentEstimatedSize);
    }

    [Fact]
    public async Task Incomplete_fetch_logs_warning_and_is_not_cached()
    {
        var cache = new MemoryCache(new MemoryCacheOptions());
        var logger = new RecordingLogger<TvdbClient>();
        var client = CreateClient(
            r => IsLogin(r) ? Login() : new HttpResponseMessage(HttpStatusCode.InternalServerError), logger, cache);

        var episodes = await client.GetEpisodesAsync(83214, TestContext.Current.CancellationToken);

        Assert.Empty(episodes);
        Assert.False(cache.TryGetValue(CacheKey, out _));
        Assert.Contains(logger.Entries, e =>
            e.Level == LogLevel.Warning && e.Message == "TVDB fetch for series 83214 was incomplete, not caching");
        Assert.Contains(logger.Entries, e =>
            e.Level == LogLevel.Warning
            && e.Message == "TVDB request failed: 500 for series/83214/episodes/default?page=0");
    }

    [Fact]
    public async Task Failed_reauthentication_logs_both_warnings_and_is_not_cached()
    {
        var cache = new MemoryCache(new MemoryCacheOptions());
        var logger = new RecordingLogger<TvdbClient>();
        var client = CreateClient(
            r => IsLogin(r) ? Login() : new HttpResponseMessage(HttpStatusCode.Unauthorized), logger, cache);

        var episodes = await client.GetEpisodesAsync(83214, TestContext.Current.CancellationToken);

        Assert.Empty(episodes);
        Assert.False(cache.TryGetValue(CacheKey, out _));
        Assert.Contains(logger.Entries, e =>
            e.Level == LogLevel.Warning
            && e.Message == "TVDB token expired for series 83214, re-authenticating");
        Assert.Contains(logger.Entries, e =>
            e.Level == LogLevel.Warning
            && e.Message == "TVDB request failed after re-auth: 401 for series/83214/episodes/default?page=0");
    }

    [Fact]
    public async Task Reauthentication_discards_the_expired_token()
    {
        var logins = 0;
        var tokens = new List<string?>();
        var client = CreateClient(r =>
        {
            if (IsLogin(r))
            {
                logins++;
                return Login();
            }

            tokens.Add(r.Headers.Authorization?.Parameter);
            return tokens.Count == 1 ? new HttpResponseMessage(HttpStatusCode.Unauthorized) : Page("Pilot", false);
        });

        var episodes = await client.GetEpisodesAsync(83214, TestContext.Current.CancellationToken);

        Assert.Single(episodes);
        Assert.Equal(2, logins);
        Assert.Equal(["tok", "tok"], tokens);
    }

    [Fact]
    public async Task Response_without_episode_data_is_incomplete_and_not_cached()
    {
        var cache = new MemoryCache(new MemoryCacheOptions());
        var client = CreateClient(r => IsLogin(r) ? Login() : Json("{}"), cache: cache);

        var episodes = await client.GetEpisodesAsync(83214, TestContext.Current.CancellationToken);

        Assert.Empty(episodes);
        Assert.False(cache.TryGetValue(CacheKey, out _));
    }

    [Fact]
    public async Task Pagination_requests_consecutive_page_numbers_and_authenticates_once()
    {
        var logins = 0;
        var pages = new List<string>();
        var client = CreateClient(r =>
        {
            if (IsLogin(r))
            {
                logins++;
                return Login();
            }

            pages.Add(r.RequestUri!.PathAndQuery);
            return Page($"Ep{pages.Count}", pages.Count < 3);
        });

        var episodes = await client.GetEpisodesAsync(83214, TestContext.Current.CancellationToken);

        Assert.Equal(["Ep1", "Ep2", "Ep3"], episodes.Select(e => e.Name));
        Assert.Equal(
            [
                "/v4/series/83214/episodes/default?page=0",
                "/v4/series/83214/episodes/default?page=1",
                "/v4/series/83214/episodes/default?page=2"
            ],
            pages);
        Assert.Equal(1, logins);
    }

    [Fact]
    public async Task Failed_login_surfaces_http_error()
    {
        var client = CreateClient(_ => new HttpResponseMessage(HttpStatusCode.InternalServerError));

        await Assert.ThrowsAsync<HttpRequestException>(
            () => client.GetEpisodesAsync(83214, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Login_without_token_throws_invalid_operation()
    {
        var client = CreateClient(_ => Json("""{"data":{}}"""));

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(
            () => client.GetEpisodesAsync(83214, TestContext.Current.CancellationToken));

        Assert.Equal("TVDB login did not return a token", ex.Message);
    }

    [Fact]
    public async Task Successful_login_is_logged_at_debug_level()
    {
        var logger = new RecordingLogger<TvdbClient>();
        var client = CreateClient(r => IsLogin(r) ? Login() : Page("Pilot", false), logger);

        await client.GetEpisodesAsync(83214, TestContext.Current.CancellationToken);

        Assert.Contains(logger.Entries, e =>
            e.Level == LogLevel.Debug && e.Message == "TVDB authentication successful");
    }

    [Fact]
    public async Task Token_is_reused_for_further_series_on_the_same_client()
    {
        var logins = 0;
        var authorizedRequests = new List<string>();
        var client = CreateClient(r =>
        {
            if (IsLogin(r))
            {
                logins++;
                return Login();
            }

            authorizedRequests.Add(r.RequestUri!.AbsolutePath + "|" + r.Headers.Authorization?.Parameter);
            return Page("Pilot", false);
        });

        await client.GetEpisodesAsync(83214, TestContext.Current.CancellationToken);
        await client.GetEpisodesAsync(70327, TestContext.Current.CancellationToken);

        Assert.Equal(1, logins);
        Assert.Equal(
            ["/v4/series/83214/episodes/default|tok", "/v4/series/70327/episodes/default|tok"],
            authorizedRequests);
    }
}
