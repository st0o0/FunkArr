using System.Net;
using FunkArr.Core.Configuration;
using FunkArr.Tests.Shared;
using Microsoft.Extensions.Http;

namespace FunkArr.Download.Tests;

public sealed class RouteProxyFilterTests
{
    private static RoutingOptions Options(params RouteDefinition[] definitions) =>
        new() { Definitions = [.. definitions] };

    private static (TestBuilder Builder, bool NextCalled) Run(RoutingOptions options, string? name)
    {
        var builder = new TestBuilder { Name = name };
        var nextCalled = false;
        var filter = new RouteProxyFilter(new TestOptionsMonitor<RoutingOptions>(options));

        filter.Configure(_ => nextCalled = true)(builder);

        return (builder, nextCalled);
    }

    [Fact]
    public void Route_client_with_proxy_gets_proxy_handler()
    {
        var options = Options(new RouteDefinition { Name = "Austria", Proxy = "http://proxy-at:8888" });

        var (builder, nextCalled) = Run(options, "route:Austria");

        Assert.True(nextCalled);
        var handler = Assert.IsType<HttpClientHandler>(builder.PrimaryHandler);
        Assert.True(handler.UseProxy);
        var proxy = Assert.IsType<WebProxy>(handler.Proxy);
        Assert.Equal(new Uri("http://proxy-at:8888"), proxy.Address);
    }

    [Fact]
    public void Route_name_match_is_case_insensitive()
    {
        var options = Options(new RouteDefinition { Name = "Austria", Proxy = "http://proxy-at:8888" });

        var (builder, _) = Run(options, "route:AUSTRIA");

        Assert.IsType<HttpClientHandler>(builder.PrimaryHandler);
    }

    [Fact]
    public void Route_prefix_match_is_case_sensitive()
    {
        var options = Options(new RouteDefinition { Name = "Austria", Proxy = "http://proxy-at:8888" });
        var (builder, _) = Run(options, "ROUTE:Austria");

        Assert.Same(builder.OriginalHandler, builder.PrimaryHandler);
    }

    [Fact]
    public void Non_route_client_is_left_untouched()
    {
        var options = Options(new RouteDefinition { Name = "Austria", Proxy = "http://proxy-at:8888" });

        var (builder, nextCalled) = Run(options, "Austria");

        Assert.True(nextCalled);
        Assert.Same(builder.OriginalHandler, builder.PrimaryHandler);
    }

    [Fact]
    public void Unnamed_client_is_left_untouched()
    {
        var (builder, nextCalled) = Run(Options(), null);

        Assert.True(nextCalled);
        Assert.Same(builder.OriginalHandler, builder.PrimaryHandler);
    }

    [Fact]
    public void Route_without_proxy_is_left_untouched()
    {
        var (builder, _) = Run(Options(new RouteDefinition { Name = "Direct" }), "route:Direct");

        Assert.Same(builder.OriginalHandler, builder.PrimaryHandler);
    }

    [Fact]
    public void Route_with_whitespace_proxy_is_left_untouched()
    {
        var (builder, _) = Run(Options(new RouteDefinition { Name = "Direct", Proxy = "   " }), "route:Direct");

        Assert.Same(builder.OriginalHandler, builder.PrimaryHandler);
    }

    [Fact]
    public void Unknown_route_is_left_untouched()
    {
        var options = Options(new RouteDefinition { Name = "Austria", Proxy = "http://proxy-at:8888" });

        var (builder, _) = Run(options, "route:Ghost");

        Assert.Same(builder.OriginalHandler, builder.PrimaryHandler);
    }

    [Fact]
    public void Next_filter_runs_before_proxy_is_applied()
    {
        var options = Options(new RouteDefinition { Name = "Austria", Proxy = "http://proxy-at:8888" });
        var builder = new TestBuilder { Name = "route:Austria" };
        HttpMessageHandler? seenByNext = null;
        var filter = new RouteProxyFilter(new TestOptionsMonitor<RoutingOptions>(options));

        filter.Configure(b => seenByNext = b.PrimaryHandler)(builder);

        Assert.Same(builder.OriginalHandler, seenByNext);
        Assert.NotSame(builder.OriginalHandler, builder.PrimaryHandler);
    }

    private sealed class TestBuilder : HttpMessageHandlerBuilder
    {
        public HttpMessageHandler OriginalHandler { get; } = new HttpClientHandler();

        public TestBuilder()
        {
            PrimaryHandler = OriginalHandler;
        }

        public override string? Name { get; set; }

        public override HttpMessageHandler PrimaryHandler { get; set; }

        public override IList<DelegatingHandler> AdditionalHandlers { get; } = [];

        public override HttpMessageHandler Build() => PrimaryHandler;
    }
}
