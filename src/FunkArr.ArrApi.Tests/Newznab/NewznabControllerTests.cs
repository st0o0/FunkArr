using System.Xml.Linq;
using Akka.Actor;
using Akka.Hosting;
using Akka.TestKit;
using Akka.TestKit.Xunit;
using FunkArr.ArrApi.Newznab;
using FunkArr.ArrApi.Newznab.Models;
using FunkArr.ArrApi.Newznab.Requests;
using FunkArr.ArrApi.Newznab.Services;
using FunkArr.Core.Actors;
using FunkArr.Messages;
using FunkArr.Messages.Feed;
using FunkArr.Messages.Search;
using FunkArr.Tests.Shared;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;

namespace FunkArr.ArrApi.Tests.Newznab;

public sealed class NewznabControllerTests : TestKit
{
    private readonly TestProbe _searchProbe;
    private readonly TestProbe _feedProbe;
    private readonly MemoryCache _cache = new(new MemoryCacheOptions());
    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 10, 30, 12, 0, 0, TimeSpan.Zero));
    private readonly DefaultHttpContext _http = new();
    private readonly NewznabController _controller;

    public NewznabControllerTests()
    {
        _searchProbe = CreateTestProbe();
        _feedProbe = CreateTestProbe();
        var registry = ActorRegistry.For(Sys);
        registry.Register<ISearchManager>(_searchProbe);
        registry.Register<IFeedStoreManager>(_feedProbe);

        var service = new NewznabSearchService(
            registry, _cache, new TestOptionsMonitor<ArrApiOptions>(new ArrApiOptions()),
            new RssItemBuilder(new NewznabAttributeBuilder(), _time), _time,
            NullLogger<NewznabSearchService>.Instance);
        _http.Request.Scheme = "https";
        _http.Request.Host = new HostString("arr.example", 6969);
        _http.Items["ApiKey"] = "abc";
        _controller = new NewznabController(service, _time)
        {
            ControllerContext = new ControllerContext { HttpContext = _http }
        };
    }

    [Fact]
    public async Task Caps_returns_the_serialized_capabilities()
    {
        var result = await _controller.Handle(Request("caps"), TestContext.Current.CancellationToken);

        var (contentType, body) = await ActionResultExecution.Execute(result);
        Assert.Multiple(
            () => Assert.Equal("application/xml; charset=utf-8", contentType),
            () => Assert.Equal(NewznabXmlResult.Serialize(new Caps()), body));
    }

    [Theory]
    [InlineData("tvsearch")]
    [InlineData("movie")]
    [InlineData("search")]
    public async Task Search_functions_return_the_feed_with_links_built_from_request_and_api_key(string function)
    {
        var task = _controller.Handle(Request(function, "Tatort"), TestContext.Current.CancellationToken);
        _searchProbe.ExpectMsg<SearchCommand>(cancellationToken: TestContext.Current.CancellationToken);
        var item = new SearchResultItem("Tatort", "ARD", "Tatort", "https://example.com/v.mp4", 60, 1000, 720, null, 0.5);
        _searchProbe.Reply(new SearchCommandCompleted(Guid.NewGuid(), [item], 1));
        var result = await task;

        var (_, body) = await ActionResultExecution.Execute(result);
        var link = XDocument.Parse(body).Descendants("item").Single().Element("link")!.Value;
        Assert.Multiple(
            () => Assert.StartsWith("https://arr.example:6969/index/api?t=get&id=", link),
            () => Assert.EndsWith("&apikey=abc", link),
            () => Assert.False(_http.Items.ContainsKey(NewznabFeedCache.DoNotStoreKey)));
    }

    [Fact]
    public async Task Failed_search_returns_error_xml_and_marks_response_as_not_storable()
    {
        var task = _controller.Handle(Request("tvsearch", "Tatort"), TestContext.Current.CancellationToken);
        _searchProbe.ExpectMsg<SearchCommand>(cancellationToken: TestContext.Current.CancellationToken);
        _searchProbe.Reply(new Status.Failure(new InvalidOperationException("boom")));
        var result = await task;

        var content = Assert.IsType<ContentResult>(result);
        Assert.Multiple(
            () => Assert.Equal(NewznabXmlResult.Serialize(NewznabError.UnknownError("Search failed")), content.Content),
            () => Assert.Equal("application/xml", content.ContentType),
            () => Assert.Equal(200, content.StatusCode),
            () => Assert.Equal(true, _http.Items[NewznabFeedCache.DoNotStoreKey]));
    }

    [Fact]
    public async Task Uncacheable_validation_response_is_marked_as_not_storable()
    {
        var task = _controller.Handle(Request("tvsearch"), TestContext.Current.CancellationToken);
        _feedProbe.ExpectMsg<QueryFeed>(cancellationToken: TestContext.Current.CancellationToken);
        _feedProbe.Reply(new FeedFailed(new InvalidOperationException("down")));
        await task;

        Assert.Equal(true, _http.Items[NewznabFeedCache.DoNotStoreKey]);
    }

    [Fact]
    public async Task Cacheable_validation_response_is_not_marked()
    {
        var task = _controller.Handle(Request("tvsearch"), TestContext.Current.CancellationToken);
        _feedProbe.ExpectMsg<QueryFeed>(cancellationToken: TestContext.Current.CancellationToken);
        _feedProbe.Reply(new FeedResult([], 0, 0));
        await task;

        Assert.False(_http.Items.ContainsKey(NewznabFeedCache.DoNotStoreKey));
    }

    [Fact]
    public async Task Get_returns_the_nzb_file()
    {
        var id = NzbTestData.Id("Tatort", "https://example.com/v.mp4", null, "ARD", 60, 1000, MediaType.Show);

        var result = await _controller.Handle(Request("get") with { Id = id }, TestContext.Current.CancellationToken);

        var file = Assert.IsType<FileContentResult>(result);
        Assert.Multiple(
            () => Assert.Equal("application/x-nzb", file.ContentType),
            () => Assert.Equal("funkarr-2026-10-30_12-00-00.nzb", file.FileDownloadName),
            () => Assert.Equal(NzbTestData.Generate("Tatort", "https://example.com/v.mp4", null, "ARD", 60, 1000, MediaType.Show), file.FileContents));
    }

    [Fact]
    public async Task Get_without_id_returns_missing_parameter_error()
    {
        var result = await _controller.Handle(Request("get"), TestContext.Current.CancellationToken);

        var content = Assert.IsType<ContentResult>(result);
        Assert.Equal(NewznabXmlResult.Serialize(NewznabError.MissingParameter), content.Content);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("bogus")]
    public async Task Unknown_function_returns_no_such_function_error(string? function)
    {
        var result = await _controller.Handle(Request(function), TestContext.Current.CancellationToken);

        var content = Assert.IsType<ContentResult>(result);
        Assert.Equal(NewznabXmlResult.Serialize(NewznabError.NoSuchFunction), content.Content);
    }

    [Fact]
    public async Task Empty_response_serializes_offset_and_zero_total()
    {
        var (_, body) = await ActionResultExecution.Execute(NewznabXmlResult.Empty(7));

        var response = XDocument.Parse(body).Descendants(XName.Get("response", NewznabNamespace.Uri)).Single();
        Assert.Multiple(
            () => Assert.Equal("7", response.Attribute("offset")!.Value),
            () => Assert.Equal("0", response.Attribute("total")!.Value),
            () => Assert.Empty(XDocument.Parse(body).Descendants("item")));
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _cache.Dispose();
        }

        base.Dispose(disposing);
    }

    private static IndexerRequest Request(string? t, string? q = null) =>
        new(t, q, Cat: null, Offset: null, Limit: null, Id: null, Season: null, Ep: null, TvdbId: null, ImdbId: null, TmdbId: null);
}
