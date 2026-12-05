using System.Net;
using System.Text.Json;
using FunkArr.Core.Configuration;
using FunkArr.Enrichment.Tmdb;
using FunkArr.Tests.Shared;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace FunkArr.Enrichment.Tests.Tmdb;

public sealed class TmdbClientBehaviorTests
{
    private const string MovieJson =
        """{"id":550,"title":"Fight Club","original_title":"Fight Club","release_date":"1999-10-15","runtime":139,"imdb_id":"tt0137523"}""";

    private const string RequestsInstrument = "funkarr.enrichment.requests_total";
    private const string DurationInstrument = "funkarr.enrichment.duration_seconds";

    private static TmdbClient CreateClient(
        Func<HttpRequestMessage, HttpResponseMessage> respond,
        ILogger<TmdbClient>? logger = null,
        IMemoryCache? cache = null,
        string apiKey = "key-123")
    {
        var monitor = new TestOptionsMonitor<TmdbOptions>(new TmdbOptions { ApiKey = apiKey });
        var httpClient = new HttpClient(new StubHttpMessageHandler(respond)) { BaseAddress = new Uri("https://api.themoviedb.org/3/") };
        return new TmdbClient(
            httpClient, monitor, cache ?? new MemoryCache(new MemoryCacheOptions()), logger ?? NullLogger<TmdbClient>.Instance);
    }

    private static HttpResponseMessage Json(string json) =>
        new(HttpStatusCode.OK) { Content = new StringContent(json, System.Text.Encoding.UTF8, "application/json") };

    private static HttpResponseMessage MovieOrTitles(HttpRequestMessage request, string titlesJson = """{"titles":[]}""") =>
        Json(request.RequestUri!.AbsolutePath.EndsWith("alternative_titles", StringComparison.Ordinal) ? titlesJson : MovieJson);

    [Fact]
    public async Task Cache_miss_logs_and_counts_miss_and_records_duration()
    {
        using var telemetry = new TelemetryRecorder();
        var logger = new RecordingLogger<TmdbClient>();
        var client = CreateClient(r => MovieOrTitles(r), logger);

        await client.GetMovieDataAsync(550, TestContext.Current.CancellationToken);

        Assert.Contains(logger.Entries, e => e.Level == LogLevel.Debug && e.Message == "TMDB cache miss for movie 550, fetching");
        var request = Assert.Single(telemetry.Of(RequestsInstrument));
        Assert.Equal(1, request.Value);
        Assert.Equal("tmdb", request.Tags["api"]);
        Assert.Equal("miss", request.Tags["status"]);
        var duration = Assert.Single(telemetry.Of(DurationInstrument));
        Assert.Equal("tmdb", duration.Tags["api"]);
    }

    [Fact]
    public async Task Cache_hit_logs_and_counts_hit_without_duration()
    {
        var cache = new MemoryCache(new MemoryCacheOptions());
        var client = CreateClient(r => MovieOrTitles(r), cache: cache);
        await client.GetMovieDataAsync(550, TestContext.Current.CancellationToken);

        using var telemetry = new TelemetryRecorder();
        var logger = new RecordingLogger<TmdbClient>();
        var secondClient = CreateClient(r => MovieOrTitles(r), logger, cache);

        await secondClient.GetMovieDataAsync(550, TestContext.Current.CancellationToken);

        Assert.Equal("TMDB cache hit for movie 550", Assert.Single(logger.Entries).Message);
        var request = Assert.Single(telemetry.Of(RequestsInstrument));
        Assert.Equal("hit", request.Tags["status"]);
        Assert.Equal("tmdb", request.Tags["api"]);
        Assert.Empty(telemetry.Of(DurationInstrument));
    }

    [Fact]
    public async Task Missing_movie_records_duration_and_returns_null()
    {
        using var telemetry = new TelemetryRecorder();
        var client = CreateClient(_ => new HttpResponseMessage(HttpStatusCode.NotFound));

        var result = await client.GetMovieDataAsync(1, TestContext.Current.CancellationToken);

        Assert.Null(result);
        var duration = Assert.Single(telemetry.Of(DurationInstrument));
        Assert.Equal("tmdb", duration.Tags["api"]);
    }

    [Fact]
    public async Task Successful_fetch_records_exactly_one_duration()
    {
        using var telemetry = new TelemetryRecorder();
        var client = CreateClient(r => MovieOrTitles(r));

        await client.GetMovieDataAsync(550, TestContext.Current.CancellationToken);

        Assert.Single(telemetry.Of(DurationInstrument));
    }

    [Fact]
    public async Task Fetched_movie_is_cached_with_size_for_size_limited_caches()
    {
        using var cache = new MemoryCache(new MemoryCacheOptions { SizeLimit = 10, TrackStatistics = true });
        var calls = 0;
        var client = CreateClient(r =>
        {
            calls++;
            return MovieOrTitles(r);
        }, cache: cache);

        var first = await client.GetMovieDataAsync(550, TestContext.Current.CancellationToken);
        var callsAfterFirst = calls;
        var second = await client.GetMovieDataAsync(550, TestContext.Current.CancellationToken);

        Assert.Equal(2, callsAfterFirst);
        Assert.Equal(callsAfterFirst, calls);
        Assert.Same(first, second);
        Assert.Equal(1, cache.GetCurrentStatistics()!.CurrentEstimatedSize);
    }

    [Fact]
    public async Task FindByImdbId_caches_with_size_for_size_limited_caches()
    {
        using var cache = new MemoryCache(new MemoryCacheOptions { SizeLimit = 10, TrackStatistics = true });
        var client = CreateClient(FindThenMovie, cache: cache);

        var found = await client.FindByImdbIdAsync("tt0137523", TestContext.Current.CancellationToken);

        Assert.NotNull(found);
        Assert.True(cache.TryGetValue("tmdb:movie:550", out TmdbMovieData? cached));
        Assert.Same(found, cached);
        Assert.Equal(1, cache.GetCurrentStatistics()!.CurrentEstimatedSize);
    }

    [Fact]
    public async Task FindByImdbId_returns_cached_data_without_fetching_alternative_titles()
    {
        var cache = new MemoryCache(new MemoryCacheOptions());
        var requests = new List<string>();
        var client = CreateClient(r =>
        {
            requests.Add(r.RequestUri!.AbsolutePath);
            return r.RequestUri.AbsolutePath.Contains("find/", StringComparison.Ordinal) ? FindThenMovie(r) : MovieOrTitles(r);
        }, cache: cache);
        var primed = await client.GetMovieDataAsync(550, TestContext.Current.CancellationToken);
        requests.Clear();

        var found = await client.FindByImdbIdAsync("tt0137523", TestContext.Current.CancellationToken);

        Assert.Same(primed, found);
        Assert.Equal(["/3/find/tt0137523"], requests);
    }

    [Fact]
    public async Task FindByImdbId_sends_api_key_and_external_source()
    {
        Uri? seen = null;
        var client = CreateClient(r =>
        {
            seen ??= r.RequestUri;
            return Json("""{"movie_results":[]}""");
        });

        await client.FindByImdbIdAsync("tt0137523", TestContext.Current.CancellationToken);

        Assert.Equal("/3/find/tt0137523", seen!.AbsolutePath);
        Assert.Equal("?api_key=key-123&external_source=imdb_id", seen.Query);
    }

    [Fact]
    public async Task FindByImdbId_without_api_key_throws()
    {
        var client = CreateClient(_ => Json("""{"movie_results":[]}"""), apiKey: "");

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => client.FindByImdbIdAsync("tt0137523", TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Missing_alternative_titles_result_in_empty_array()
    {
        var client = CreateClient(r =>
            r.RequestUri!.AbsolutePath.EndsWith("alternative_titles", StringComparison.Ordinal)
                ? new HttpResponseMessage(HttpStatusCode.NotFound)
                : Json(MovieJson));

        var data = await client.GetMovieDataAsync(550, TestContext.Current.CancellationToken);

        Assert.NotNull(data);
        Assert.Empty(data.AltTitles);
    }

    [Fact]
    public async Task Alternative_titles_without_titles_property_result_in_empty_array()
    {
        var client = CreateClient(r => MovieOrTitles(r, "{}"));

        var data = await client.GetMovieDataAsync(550, TestContext.Current.CancellationToken);

        Assert.NotNull(data);
        Assert.Empty(data.AltTitles);
    }

    [Fact]
    public async Task Alternative_titles_skip_entries_without_title()
    {
        var client = CreateClient(r => MovieOrTitles(r, """{"titles":[{"title":"Clube da Luta"},{"title":null},{"title":"El club de la pelea"}]}"""));

        var data = await client.GetMovieDataAsync(550, TestContext.Current.CancellationToken);

        Assert.NotNull(data);
        Assert.Equal(["Clube da Luta", "El club de la pelea"], data.AltTitles);
    }

    [Fact]
    public async Task Not_found_is_logged_at_debug_level()
    {
        var logger = new RecordingLogger<TmdbClient>();
        var client = CreateClient(_ => new HttpResponseMessage(HttpStatusCode.NotFound), logger);

        await client.GetMovieDataAsync(999, TestContext.Current.CancellationToken);

        Assert.Contains(logger.Entries, e =>
            e.Level == LogLevel.Debug && e.Message == "TMDB not found: 404 for movie/999");
    }

    [Fact]
    public async Task Internal_server_error_500_throws_and_logs_transient_warning()
    {
        var logger = new RecordingLogger<TmdbClient>();
        var client = CreateClient(_ => new HttpResponseMessage(HttpStatusCode.InternalServerError), logger);

        await Assert.ThrowsAsync<HttpRequestException>(
            () => client.GetMovieDataAsync(550, TestContext.Current.CancellationToken));

        Assert.Contains(logger.Entries, e =>
            e.Level == LogLevel.Warning && e.Message == "TMDB transient error: 500 for movie/550");
    }

    [Fact]
    public async Task Rate_limit_429_logs_transient_warning()
    {
        var logger = new RecordingLogger<TmdbClient>();
        var client = CreateClient(_ => new HttpResponseMessage(HttpStatusCode.TooManyRequests), logger);

        await Assert.ThrowsAsync<HttpRequestException>(
            () => client.GetMovieDataAsync(550, TestContext.Current.CancellationToken));

        Assert.Contains(logger.Entries, e =>
            e.Level == LogLevel.Warning && e.Message == "TMDB transient error: 429 for movie/550");
    }

    [Theory]
    [InlineData(HttpStatusCode.Unauthorized, 401)]
    [InlineData(HttpStatusCode.Forbidden, 403)]
    public async Task Other_client_errors_return_null_and_log_failure_warning(HttpStatusCode status, int code)
    {
        var logger = new RecordingLogger<TmdbClient>();
        var client = CreateClient(_ => new HttpResponseMessage(status), logger);

        var result = await client.GetMovieDataAsync(550, TestContext.Current.CancellationToken);

        Assert.Null(result);
        Assert.Contains(logger.Entries, e =>
            e.Level == LogLevel.Warning && e.Message == $"TMDB request failed: {code} for movie/550");
    }

    private static HttpResponseMessage FindThenMovie(HttpRequestMessage request)
    {
        var path = request.RequestUri!.AbsolutePath;
        if (path.Contains("find/", StringComparison.Ordinal))
        {
            return Json($$"""{"movie_results":[{{MovieJson}}]}""");
        }

        return MovieOrTitles(request);
    }
}
