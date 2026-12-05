using FunkArr.Core.Configuration;
using FunkArr.Tests.Shared;

namespace FunkArr.Download.Tests;

public sealed class RouteResolverCasingTests
{
    [Fact]
    public void Route_name_is_taken_from_matching_definition_with_its_casing()
    {
        var options = new RoutingOptions
        {
            Definitions = [new() { Name = "Austria", Proxy = "http://proxy-at:8888" }],
            ChannelRoutes = [new() { Pattern = "ORF*", Route = "austria" }]
        };

        var result = new RouteResolver(new TestOptionsMonitor<RoutingOptions>(options)).Resolve("ORF1");

        Assert.Equal("Austria", result.Name);
        Assert.Equal("http://proxy-at:8888", result.ProxyUrl);
    }

    [Fact]
    public void Default_route_name_is_taken_from_matching_definition_with_its_casing()
    {
        var options = new RoutingOptions
        {
            Definitions = [new() { Name = "Direct" }],
            Default = "direct"
        };

        var result = new RouteResolver(new TestOptionsMonitor<RoutingOptions>(options)).Resolve("ARD");

        Assert.Equal("Direct", result.Name);
        Assert.Null(result.ProxyUrl);
    }

    [Fact]
    public void Route_without_definition_keeps_configured_name_and_has_no_proxy()
    {
        var options = new RoutingOptions
        {
            Definitions = [],
            ChannelRoutes = [new() { Pattern = "ORF*", Route = "Ghost" }]
        };

        var result = new RouteResolver(new TestOptionsMonitor<RoutingOptions>(options)).Resolve("ORF1");

        Assert.Equal("Ghost", result.Name);
        Assert.Null(result.ProxyUrl);
    }
}
