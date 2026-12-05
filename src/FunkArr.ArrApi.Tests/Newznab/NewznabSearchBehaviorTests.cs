using Akka.Actor;
using Akka.Hosting;
using Akka.TestKit;
using Akka.TestKit.Xunit;
using FunkArr.ArrApi.Newznab.Requests;
using FunkArr.ArrApi.Newznab.Services;
using FunkArr.Core.Actors;
using FunkArr.Messages;
using FunkArr.Messages.Feed;
using FunkArr.Messages.Search;
using FunkArr.Messages.Shared;
using FunkArr.Tests.Shared;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;

namespace FunkArr.ArrApi.Tests.Newznab;

public sealed class NewznabSearchBehaviorTests : TestKit
{
    private const string BaseUrl = "http://localhost:6969";
    private const string ApiKey = "key";

    private readonly TestProbe _searchProbe;
    private readonly TestProbe _feedProbe;
    private readonly CapturingLogger<NewznabSearchService> _logger = new();

    public NewznabSearchBehaviorTests()
    {
        _searchProbe = CreateTestProbe();
        _feedProbe = CreateTestProbe();
        var registry = ActorRegistry.For(Sys);
        registry.Register<ISearchManager>(_searchProbe);
        registry.Register<IFeedStoreManager>(_feedProbe);
    }

    [Fact]
    public async Task Tvsearch_asks_for_a_sonarr_search_with_parsed_tv_params()
    {
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var service = CreateService(cache);
        var req = Request("tvsearch", q: "Tatort") with { Season = "2", Ep = "5", TvdbId = "83214", ImdbId = "tt1", Offset = 3, Limit = 2 };

        var (command, _) = await Search(service, req, []);

        Assert.Equal(
            new SearchCommand(SearchSource.Sonarr, "Tatort", null, null, null, new SearchCommand.TvParams(2, 5, 83214, "tt1")),
            command);
    }

    [Fact]
    public async Task Movie_asks_for_a_radarr_search_with_parsed_movie_params()
    {
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var service = CreateService(cache);
        var req = Request("movie", q: "Alien") with { ImdbId = "tt0078748", TmdbId = "348" };

        var (command, _) = await Search(service, req, []);

        Assert.Equal(
            new SearchCommand(SearchSource.Radarr, "Alien", null, null, null, new SearchCommand.MovieParams("tt0078748", 348)),
            command);
    }

    [Theory]
    [InlineData("5030", 5030, "TV > HD")]
    [InlineData("2040", 2040, "Movies > HD")]
    [InlineData(null, null, "TV > HD")]
    public async Task General_search_asks_prowlarr_and_uses_the_requested_category(string? cat, int? expectedCat, string expectedCategory)
    {
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var service = CreateService(cache);
        var req = Request("search", q: "Doku") with { Cat = cat };

        var (command, result) = await Search(service, req, [Item("a")]);

        var success = Assert.IsType<SearchServiceResult.Success>(result);
        Assert.Multiple(
            () => Assert.Equal(new SearchCommand(SearchSource.Prowlarr, "Doku", expectedCat, null, null, null), command),
            () => Assert.Equal(expectedCategory, Assert.Single(success.Rss.Channel.Items).Category));
    }

    [Theory]
    [InlineData(7, 7)]
    [InlineData(null, 0)]
    public async Task Unknown_function_with_criteria_answers_empty_at_the_requested_offset(int? offset, int expectedOffset)
    {
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var service = CreateService(cache);
        var req = Request("bogus", q: "x") with { Offset = offset };

        var result = await service.Search(req, BaseUrl, ApiKey, TestContext.Current.CancellationToken);

        Assert.Equal(new SearchServiceResult.Empty(expectedOffset), result);
    }

    [Fact]
    public async Task Offset_and_limit_select_the_requested_page_of_the_filtered_items()
    {
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var service = CreateService(cache);
        var req = Request("search", q: "Doku") with { Offset = 1, Limit = 2 };

        var (_, result) = await Search(service, req, [Item("T0"), Item("T1"), Item("T2"), Item("T3"), Item("T4")]);

        var success = Assert.IsType<SearchServiceResult.Success>(result);
        Assert.Multiple(
            () => Assert.Equal(new[] { "T1", "T2" }, success.Rss.Channel.Items.Select(i => i.Title).ToArray()),
            () => Assert.Equal(1, success.Rss.Channel.Response.Offset),
            () => Assert.Equal(5, success.Rss.Channel.Response.Total));
    }

    [Fact]
    public async Task Missing_limit_returns_at_most_the_default_page_size_from_the_start()
    {
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var service = CreateService(cache);
        var items = Enumerable.Range(0, 105).Select(i => Item($"T{i:D3}")).ToArray();

        var (_, result) = await Search(service, Request("search", q: "Doku"), items);

        var success = Assert.IsType<SearchServiceResult.Success>(result);
        Assert.Multiple(
            () => Assert.Equal(100, success.Rss.Channel.Items.Count),
            () => Assert.Equal("T000", success.Rss.Channel.Items[0].Title),
            () => Assert.Equal("T099", success.Rss.Channel.Items[^1].Title),
            () => Assert.Equal(0, success.Rss.Channel.Response.Offset),
            () => Assert.Equal(105, success.Rss.Channel.Response.Total));
    }

    [Fact]
    public async Task Repeated_query_is_served_from_the_cache_but_a_different_query_is_asked_again()
    {
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var service = CreateService(cache);

        await Search(service, Request("search", q: "Tatort"), [Item("first")]);
        var cached = await service
            .Search(Request("search", q: "  TATORT ") with { Offset = 0 }, BaseUrl, ApiKey, TestContext.Current.CancellationToken)
            .WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
        var (_, other) = await Search(service, Request("search", q: "Polizeiruf"), [Item("second")]);

        Assert.Multiple(
            () => Assert.Equal("first", Assert.Single(Assert.IsType<SearchServiceResult.Success>(cached).Rss.Channel.Items).Title),
            () => Assert.Equal("second", Assert.Single(Assert.IsType<SearchServiceResult.Success>(other).Rss.Channel.Items).Title));
    }

    [Fact]
    public async Task Failed_search_response_yields_an_empty_page()
    {
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var service = CreateService(cache);
        var task = service.Search(Request("search", q: "Doku"), BaseUrl, ApiKey, TestContext.Current.CancellationToken);

        _searchProbe.ExpectMsg<SearchCommand>(cancellationToken: TestContext.Current.CancellationToken);
        _searchProbe.Reply(new SearchCommandFailed(Guid.NewGuid(), new InvalidOperationException("nope")));
        var result = await task;

        var success = Assert.IsType<SearchServiceResult.Success>(result);
        Assert.Multiple(
            () => Assert.Empty(success.Rss.Channel.Items),
            () => Assert.Equal(0, success.Rss.Channel.Response.Total));
    }

    [Fact]
    public async Task Search_manager_error_is_reported_as_failed_and_logged()
    {
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var service = CreateService(cache);
        var task = service.Search(Request("tvsearch", q: "Tatort"), BaseUrl, ApiKey, TestContext.Current.CancellationToken);

        _searchProbe.ExpectMsg<SearchCommand>(cancellationToken: TestContext.Current.CancellationToken);
        _searchProbe.Reply(new Status.Failure(new InvalidOperationException("boom")));
        var result = await task;

        var entry = Assert.Single(_logger.Entries);
        Assert.Multiple(
            () => Assert.Equal(new SearchServiceResult.Failed("Search failed"), result),
            () => Assert.Equal(LogLevel.Error, entry.Level),
            () => Assert.Equal("Search failed for Sonarr query Tatort", entry.Message),
            () => Assert.Equal("boom", entry.Exception?.Message));
    }

    [Fact]
    public async Task Cancelled_search_is_reported_as_timed_out_and_logged()
    {
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var service = CreateService(cache);
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var task = service.Search(Request("movie", q: "Alien") with { ImdbId = "tt1" }, BaseUrl, ApiKey, cts.Token);

        _searchProbe.ExpectMsg<SearchCommand>(cancellationToken: TestContext.Current.CancellationToken);
        await cts.CancelAsync();
        var result = await task;

        var entry = Assert.Single(_logger.Entries);
        Assert.Multiple(
            () => Assert.Equal(new SearchServiceResult.Failed("Search timed out"), result),
            () => Assert.Equal(LogLevel.Warning, entry.Level),
            () => Assert.Equal("Search timed out for Radarr query Alien", entry.Message),
            () => Assert.IsAssignableFrom<OperationCanceledException>(entry.Exception));
    }

    [Theory]
    [InlineData(5, 2, 5, 2)]
    [InlineData(null, null, 100, 0)]
    [InlineData(900, -3, 500, 0)]
    public async Task Feed_request_uses_clamped_offset_and_capped_default_limit(int? limit, int? offset, int expectedLimit, int expectedOffset)
    {
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var service = CreateService(cache);
        var req = Request("tvsearch") with { Limit = limit, Offset = offset };

        var task = service.Search(req, BaseUrl, ApiKey, TestContext.Current.CancellationToken);
        var query = _feedProbe.ExpectMsg<QueryFeed>(cancellationToken: TestContext.Current.CancellationToken);
        _feedProbe.Reply(new FeedResult([], 0, 0));
        await task;

        Assert.Equal(new QueryFeed(MediaType.Show, expectedOffset, expectedLimit), query);
    }

    [Fact]
    public async Task Feed_failure_response_answers_uncacheable_validation_item_and_logs_debug()
    {
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var service = CreateService(cache);

        var task = service.Search(Request("tvsearch"), BaseUrl, ApiKey, TestContext.Current.CancellationToken);
        _feedProbe.ExpectMsg<QueryFeed>(cancellationToken: TestContext.Current.CancellationToken);
        _feedProbe.Reply(new FeedFailed(new InvalidOperationException("down")));
        var result = await task;

        var success = Assert.IsType<SearchServiceResult.Success>(result);
        var entry = Assert.Single(_logger.Entries);
        Assert.Multiple(
            () => Assert.False(success.Cacheable),
            () => Assert.Equal(ValidationRss.TvTitle, Assert.Single(success.Rss.Channel.Items).Title),
            () => Assert.Equal(LogLevel.Debug, entry.Level),
            () => Assert.Equal(
                "Answering tvsearch request without feed entries with a validation item (TV)", entry.Message));
    }

    [Fact]
    public async Task Feed_exception_answers_uncacheable_validation_item_and_logs_warning()
    {
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var service = CreateService(cache);

        var task = service.Search(Request("movie"), BaseUrl, ApiKey, TestContext.Current.CancellationToken);
        _feedProbe.ExpectMsg<QueryFeed>(cancellationToken: TestContext.Current.CancellationToken);
        _feedProbe.Reply(new Status.Failure(new InvalidOperationException("down")));
        var result = await task;

        var success = Assert.IsType<SearchServiceResult.Success>(result);
        var warning = Assert.Single(_logger.Entries, e => e.Level == LogLevel.Warning);
        Assert.Multiple(
            () => Assert.False(success.Cacheable),
            () => Assert.Equal(ValidationRss.MovieTitle, Assert.Single(success.Rss.Channel.Items).Title),
            () => Assert.Equal("Feed unavailable for movie request, answering with a validation item", warning.Message),
            () => Assert.Equal("down", warning.Exception?.Message));
    }

    [Fact]
    public void Daily_show_season_of_exactly_1900_is_matched_by_air_date()
    {
        var aired = new DateTimeOffset(1900, 1, 1, 0, 0, 0, TimeSpan.Zero);
        var items = new[] { Item("daily", aired: aired), Item("other", aired: aired.AddDays(1)) };

        var filtered = NewznabSearchService.FilterBySeasonEpisode(items, new SearchCommand.TvParams(1900, 101, null, null));

        Assert.Equal(["daily"], filtered.Select(i => i.Title).ToArray());
    }

    [Fact]
    public void Season_zero_filter_excludes_items_without_a_parsable_season()
    {
        var items = new[]
        {
            Item("no-season", meta: new MatchMetadata(null, null, "1", null, null)),
            Item("special", meta: new MatchMetadata(null, "0", "1", null, null)),
            Item("regular", meta: new MatchMetadata(null, "1", "1", null, null))
        };

        var filtered = NewznabSearchService.FilterBySeasonEpisode(items, new SearchCommand.TvParams(0, 1, null, null));

        Assert.Equal(["special"], filtered.Select(i => i.Title).ToArray());
    }

    private NewznabSearchService CreateService(IMemoryCache cache) =>
        new(
            ActorRegistry.For(Sys),
            cache,
            new TestOptionsMonitor<ArrApiOptions>(new ArrApiOptions()),
            new RssItemBuilder(new NewznabAttributeBuilder(), TimeProvider.System),
            TimeProvider.System,
            _logger);

    private async Task<(SearchCommand Command, SearchServiceResult Result)> Search(
        NewznabSearchService service, IndexerRequest req, SearchResultItem[] items)
    {
        var task = service.Search(req, BaseUrl, ApiKey, TestContext.Current.CancellationToken);
        var command = _searchProbe.ExpectMsg<SearchCommand>(cancellationToken: TestContext.Current.CancellationToken);
        _searchProbe.Reply(new SearchCommandCompleted(Guid.NewGuid(), items, items.Length));
        return (command, await task);
    }

    private static IndexerRequest Request(string t, string? q = null) =>
        new(t, q, Cat: null, Offset: null, Limit: null, Id: null, Season: null, Ep: null, TvdbId: null, ImdbId: null, TmdbId: null);

    private static SearchResultItem Item(string title, MatchMetadata? meta = null, DateTimeOffset? aired = null) =>
        new(title, "ARD", "Topic", $"https://example.com/{title}.mp4", 60, 1000, 720, aired, 0.5, null, meta);
}
