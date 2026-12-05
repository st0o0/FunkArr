using System.Diagnostics.Metrics;
using System.Text.Json;
using FunkArr.Messages.Mediathek;
using FunkArr.Search.Client;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace FunkArr.Search.Tests;

[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class SearchTelemetryCollection
{
    public const string Name = "SearchTelemetry";
}

[Collection(SearchTelemetryCollection.Name)]
public sealed class MediathekClientTests
{
    private static (MediathekClient Client, RecordingHandler Handler) Create(
        string body, System.Net.HttpStatusCode status = System.Net.HttpStatusCode.OK,
        IMemoryCache? cache = null, ILogger<MediathekClient>? log = null)
    {
        var handler = new RecordingHandler(body, status);
        var client = new MediathekClient(
            new HttpClient(handler) { BaseAddress = new Uri("https://mediathekviewweb.de/api/query") },
            cache ?? new MemoryCache(new MemoryCacheOptions { SizeLimit = 100 }),
            log ?? NullLogger<MediathekClient>.Instance);
        return (client, handler);
    }

    private static async Task<Dictionary<string, long>> CountCacheMeasurements(Func<Task> act)
    {
        var counts = new Dictionary<string, long>();
        using var listener = new MeterListener();
        listener.InstrumentPublished = (instrument, l) =>
        {
            if (instrument.Meter.Name == "FunkArr.Search")
            {
                l.EnableMeasurementEvents(instrument);
            }
        };
        listener.SetMeasurementEventCallback<long>((instrument, value, _, _) =>
            counts[instrument.Name] = counts.GetValueOrDefault(instrument.Name) + value);
        listener.Start();
        await act();
        return counts;
    }

    private static Task<MediathekQueryResult> Query(MediathekClient client, string json = "{}") =>
        client.QueryAsync(json, TestContext.Current.CancellationToken);

    [Theory]
    [InlineData(10, "hd", "std", "low", 8_330_000L)]
    [InlineData(10, null, "std", "low", 4_200_000L)]
    [InlineData(10, null, null, "low", 1_000_000L)]
    [InlineData(10, null, null, null, 0L)]
    [InlineData(0, "hd", null, null, 0L)]
    public void Estimate_size_uses_bitrate_of_best_available_url(
        int duration, string? hd, string? url, string? low, long expected)
    {
        Assert.Equal(expected, MediathekClient.EstimateSize(duration, hd, url, low));
    }

    [Fact]
    public async Task Query_maps_all_item_fields_and_query_info()
    {
        var (client, _) = Create("""
            {"result":{"results":[{"channel":"ARD","topic":"Tatort","title":"Folge 1","description":"Beschreibung",
            "timestamp":1719244800,"duration":90,"size":12345,"url_video":"https://std","url_video_low":"https://low",
            "url_video_hd":"https://hd","url_subtitle":"https://sub","url_website":"https://web","filmlisteTimestamp":"1700000001"}],
            "queryInfo":{"totalResults":77,"filmlisteTimestamp":1700000000}}}
            """);

        var result = await Query(client);

        Assert.Equal(77, result.Total);
        Assert.Equal(1700000000L, result.ListTimestamp);
        var item = Assert.Single(result.Items);
        Assert.Equal(new MediathekItem("ARD", "Tatort", "Folge 1", "Beschreibung", 1719244800, 90, 12345,
            "https://low", "https://std", "https://hd", "https://sub", "https://web", 1700000001), item);
    }

    [Fact]
    public async Task Query_estimates_size_and_defaults_missing_values()
    {
        var (client, _) = Create("""
            {"result":{"results":[{"timestamp":5,"duration":10,"url_video_hd":"https://hd"}],"queryInfo":{"totalResults":1}}}
            """);

        var item = Assert.Single((await Query(client)).Items);

        Assert.Equal("", item.Channel);
        Assert.Equal("", item.Topic);
        Assert.Equal("", item.Title);
        Assert.Null(item.Description);
        Assert.Equal(8_330_000L, item.Size);
        Assert.Equal(0L, item.FilmlisteTimestamp);
    }

    [Fact]
    public async Task Query_prefers_reported_size_over_estimate()
    {
        var (client, _) = Create("""{"result":{"results":[{"duration":10,"size":0,"url_video":"https://std"}]}}""");

        Assert.Equal(0L, Assert.Single((await Query(client)).Items).Size);
    }

    [Fact]
    public async Task Query_converts_empty_strings_to_null_or_empty_defaults()
    {
        var (client, _) = Create("""
            {"result":{"results":[{"channel":"","topic":"","title":"","description":"","url_video":"","url_subtitle":""}]}}
            """);

        var item = Assert.Single((await Query(client)).Items);

        Assert.Equal("", item.Channel);
        Assert.Null(item.Description);
        Assert.Null(item.UrlVideo);
        Assert.Null(item.UrlSubtitle);
    }

    [Fact]
    public async Task Query_total_falls_back_to_item_count_without_query_info()
    {
        var (client, _) = Create("""{"result":{"results":[{"title":"a"},{"title":"b"}]}}""");

        var result = await Query(client);

        Assert.Equal(2, result.Total);
        Assert.Equal(0L, result.ListTimestamp);
    }

    [Fact]
    public async Task Query_without_result_is_empty()
    {
        var (client, _) = Create("""{"err":"boom"}""");

        var result = await Query(client);

        Assert.Empty(result.Items);
        Assert.Equal(0, result.Total);
        Assert.Equal(0L, result.ListTimestamp);
    }

    [Fact]
    public async Task Query_with_json_null_body_is_empty()
    {
        var (client, _) = Create("null");

        var result = await Query(client);

        Assert.Empty(result.Items);
        Assert.Equal(0, result.Total);
    }

    [Fact]
    public async Task Query_posts_json_as_plain_text_body()
    {
        var (client, handler) = Create("""{"result":{"results":[]}}""");

        await Query(client, """{"a":1}""");

        var request = Assert.Single(handler.Requests);
        Assert.Equal(HttpMethod.Post, request.Method);
        Assert.Equal("""{"a":1}""", request.Body);
        Assert.Equal("text/plain", request.ContentType);
        Assert.Equal("utf-8", request.CharSet);
    }

    [Fact]
    public async Task Query_serves_repeated_request_from_cache()
    {
        var (client, handler) = Create("""{"result":{"results":[{"title":"a"}]}}""");

        var first = await Query(client, "{\"q\":1}");
        var second = await Query(client, "{\"q\":1}");

        Assert.Single(handler.Requests);
        Assert.Same(first, second);
    }

    [Fact]
    public async Task Query_ignores_a_null_cache_entry_and_queries_the_api()
    {
        var cache = new MemoryCache(new MemoryCacheOptions { SizeLimit = 100 });
        cache.Set("mediathek:{}", (MediathekQueryResult?)null, new MemoryCacheEntryOptions { Size = 1 });
        var (client, handler) = Create("""{"result":{"results":[{"title":"fresh"}],"queryInfo":{"totalResults":1}}}""", cache: cache);

        var result = await Query(client);

        Assert.Single(handler.Requests);
        Assert.Equal("fresh", Assert.Single(result.Items).Title);
    }

    [Fact]
    public async Task Query_matches_response_property_names_case_insensitively()
    {
        var (client, _) = Create("""
            {"Result":{"Results":[{"Channel":"ARD","Topic":"Tatort","Title":"Folge 1","Timestamp":5,"Duration":10}],
            "QueryInfo":{"TotalResults":9}}}
            """);

        var result = await Query(client);

        Assert.Equal(9, result.Total);
        var item = Assert.Single(result.Items);
        Assert.Equal(("ARD", "Tatort", "Folge 1"), (item.Channel, item.Topic, item.Title));
    }

    [Fact]
    public async Task Query_records_one_cache_miss_then_one_cache_hit()
    {
        var (client, _) = Create("""{"result":{"results":[]}}""");

        var counts = await CountCacheMeasurements(async () =>
        {
            await Query(client, "{\"q\":1}");
            await Query(client, "{\"q\":1}");
        });

        Assert.Equal(1L, counts["funkarr.search.mediathek_cache_misses_total"]);
        Assert.Equal(1L, counts["funkarr.search.mediathek_cache_hits_total"]);
    }

    [Fact]
    public async Task Query_logs_a_debug_message_only_for_cache_hits()
    {
        var log = Substitute.For<ILogger<MediathekClient>>();
        var (client, _) = Create("""{"result":{"results":[]}}""", log: log);

        await Query(client);
        Assert.DoesNotContain(DebugMessages(log), m => m == "MediathekViewWeb cache hit");
        await Query(client);

        Assert.Equal(["MediathekViewWeb cache hit"], DebugMessages(log));
    }

    private static string?[] DebugMessages(ILogger<MediathekClient> log) =>
    [
        .. log.ReceivedCalls()
            .Where(c => c.GetMethodInfo().Name == nameof(ILogger.Log) && (LogLevel)c.GetArguments()[0]! == LogLevel.Debug)
            .Select(c => c.GetArguments()[2]?.ToString())
    ];

    [Fact]
    public async Task Query_does_not_share_cache_between_different_requests()
    {
        var (client, handler) = Create("""{"result":{"results":[]}}""");

        await Query(client, "{\"q\":1}");
        await Query(client, "{\"q\":2}");

        Assert.Equal(2, handler.Requests.Count);
    }

    [Fact]
    public async Task Query_throws_on_http_error_status()
    {
        var (client, _) = Create("{}", System.Net.HttpStatusCode.InternalServerError);

        await Assert.ThrowsAsync<HttpRequestException>(() => Query(client));
    }

    [Fact]
    public async Task Query_does_not_cache_failures()
    {
        var (client, handler) = Create("{}", System.Net.HttpStatusCode.BadGateway);

        await Assert.ThrowsAsync<HttpRequestException>(() => Query(client));
        await Assert.ThrowsAsync<HttpRequestException>(() => Query(client));

        Assert.Equal(2, handler.Requests.Count);
    }

    // ---- converters ----

    private static readonly JsonSerializerOptions _options = new()
    {
        PropertyNameCaseInsensitive = true,
        Converters = { new EmptyStringToNullConverter() }
    };

    [Theory]
    [InlineData("\"text\"", "text")]
    [InlineData("\"\"", null)]
    [InlineData("null", null)]
    [InlineData("5", null)]
    [InlineData("true", null)]
    public void Empty_string_converter_reads(string json, string? expected)
    {
        Assert.Equal(expected, JsonSerializer.Deserialize<string?>(json, _options));
    }

    [Fact]
    public void Empty_string_converter_writes_value_and_null()
    {
        var converter = new EmptyStringToNullConverter();

        Assert.Equal("\"abc\"", JsonSerializer.Serialize<string?>("abc", new JsonSerializerOptions { Converters = { converter } }));
        Assert.Equal("null", JsonSerializer.Serialize<string?>(null, new JsonSerializerOptions { Converters = { converter } }));
        Assert.Equal("\"\"", JsonSerializer.Serialize<string?>("", new JsonSerializerOptions { Converters = { converter } }));
    }

    [Theory]
    [InlineData("123", 123L)]
    [InlineData("\"456\"", 456L)]
    [InlineData("\"-7\"", -7L)]
    [InlineData("\"abc\"", null)]
    [InlineData("\"\"", null)]
    [InlineData("\" 12\"", 12L)]
    [InlineData("1.5", null)]
    [InlineData("true", null)]
    [InlineData("null", null)]
    public void Lenient_converter_reads(string json, long? expected)
    {
        var options = new JsonSerializerOptions { Converters = { new LenientInt64Converter() } };

        Assert.Equal(expected, JsonSerializer.Deserialize<long?>(json, options));
    }

    [Fact]
    public void Lenient_converter_writes_number_or_null()
    {
        var options = new JsonSerializerOptions { Converters = { new LenientInt64Converter() } };

        Assert.Equal("42", JsonSerializer.Serialize<long?>(42, options));
        Assert.Equal("null", JsonSerializer.Serialize<long?>(null, options));
    }

    [Fact]
    public void Api_models_map_snake_case_property_names()
    {
        var item = JsonSerializer.Deserialize<MediathekApiItem>(
            "{\"channel\":\"c\",\"topic\":\"t\",\"title\":\"ti\",\"description\":\"d\",\"timestamp\":1,\"duration\":2,\"size\":3,\"url_video\":\"v\",\"url_video_low\":\"l\",\"url_video_hd\":\"h\",\"url_subtitle\":\"s\",\"url_website\":\"w\",\"filmlisteTimestamp\":9}")!;

        Assert.Equal(new MediathekApiItem("c", "t", "ti", "d", 1, 2, 3, "v", "l", "h", "s", "w", 9), item);

        var response = JsonSerializer.Deserialize<MediathekApiResponse>(
            "{\"result\":{\"results\":[],\"queryInfo\":{\"totalResults\":4,\"filmlisteTimestamp\":\"8\"}},\"err\":\"e\"}")!;

        Assert.Equal("e", response.Err);
        Assert.Empty(response.Result!.Results!);
        Assert.Equal(4, response.Result.QueryInfo!.TotalResults);
        Assert.Equal(8L, response.Result.QueryInfo.FilmlisteTimestamp);
    }

    private sealed record RecordedRequest(HttpMethod Method, string Body, string? ContentType, string? CharSet);

    private sealed class RecordingHandler(string body, System.Net.HttpStatusCode status = System.Net.HttpStatusCode.OK)
        : HttpMessageHandler
    {
        public List<RecordedRequest> Requests { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var content = request.Content!;
            Requests.Add(new RecordedRequest(
                request.Method,
                await content.ReadAsStringAsync(cancellationToken),
                content.Headers.ContentType?.MediaType,
                content.Headers.ContentType?.CharSet));
            return new HttpResponseMessage(status)
            {
                Content = new StringContent(body, System.Text.Encoding.UTF8, "application/json")
            };
        }
    }
}
