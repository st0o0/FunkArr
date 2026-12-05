using FunkArr.Download.Ffmpeg;
using FunkArr.Download.Subtitles;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Http;

namespace FunkArr.Download.Tests;

public sealed class DownloadServiceExtensionsTests
{
    private static ServiceDescriptor Single(IServiceCollection services, Type serviceType) =>
        Assert.Single(services, d => d.ServiceType == serviceType);

    [Fact]
    public void AddDownloadServices_returns_same_collection()
    {
        var services = new ServiceCollection();

        Assert.Same(services, services.AddDownloadServices());
    }

    [Fact]
    public void AddDownloadServices_registers_route_proxy_filter_as_singleton()
    {
        var services = new ServiceCollection().AddDownloadServices();

        var descriptor = Single(services, typeof(IHttpMessageHandlerBuilderFilter));

        Assert.Equal(typeof(RouteProxyFilter), descriptor.ImplementationType);
        Assert.Equal(ServiceLifetime.Singleton, descriptor.Lifetime);
    }

    [Fact]
    public void AddDownloadServices_registers_system_time_provider()
    {
        var services = new ServiceCollection().AddDownloadServices();

        var descriptor = Single(services, typeof(TimeProvider));

        Assert.Same(TimeProvider.System, descriptor.ImplementationInstance);
        Assert.Equal(ServiceLifetime.Singleton, descriptor.Lifetime);
    }

    [Fact]
    public void AddDownloadServices_registers_subtitle_downloader_as_transient()
    {
        var services = new ServiceCollection().AddDownloadServices();

        var descriptor = Single(services, typeof(ISubtitleDownloader));

        Assert.Equal(typeof(SubtitleDownloader), descriptor.ImplementationType);
        Assert.Equal(ServiceLifetime.Transient, descriptor.Lifetime);
    }

    [Fact]
    public void AddDownloadServices_registers_ffmpeg_process_as_singleton()
    {
        var services = new ServiceCollection().AddDownloadServices();

        var descriptor = Single(services, typeof(IFfmpegProcess));

        Assert.Equal(typeof(FfmpegProcess), descriptor.ImplementationType);
        Assert.Equal(ServiceLifetime.Singleton, descriptor.Lifetime);
    }

    [Fact]
    public void AddDownloadServices_registers_remuxer_as_transient()
    {
        var services = new ServiceCollection().AddDownloadServices();

        var descriptor = Single(services, typeof(IRemuxer));

        Assert.Equal(typeof(Remuxer), descriptor.ImplementationType);
        Assert.Equal(ServiceLifetime.Transient, descriptor.Lifetime);
    }
}
