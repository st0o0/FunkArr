using FunkArr.Core;
using FunkArr.Download.Ffmpeg;
using FunkArr.Download.Subtitles;
using Microsoft.Extensions.Logging;
using NSubstitute;
using NSubstitute.ExceptionExtensions;

namespace FunkArr.Download.Tests.Ffmpeg;

public sealed class RemuxerRoutingTests : IDisposable
{
    private readonly IRouteResolver _routeResolver = Substitute.For<IRouteResolver>();
    private readonly ISubtitleDownloader _subtitleDownloader = Substitute.For<ISubtitleDownloader>();
    private readonly IFfmpegProcess _ffmpegProcess = Substitute.For<IFfmpegProcess>();
    private readonly CapturingLogger<Remuxer> _logger = new();
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "funkarr-remux-" + Guid.NewGuid().ToString("N"));

    public RemuxerRoutingTests()
    {
        Directory.CreateDirectory(_directory);
        _ffmpegProcess
            .ExecuteAsync(Arg.Any<FfmpegInput>(), Arg.Any<Action<ProgressUpdate>>(), Arg.Any<CancellationToken>())
            .Returns(new FfmpegResult(true, 0, null, 5));
    }

    public void Dispose()
    {
        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, recursive: true);
        }
    }

    private Remuxer CreateRemuxer() => new(_routeResolver, _subtitleDownloader, _ffmpegProcess, _logger);

    private string OutputPath => Path.Combine(_directory, "out.mkv");

    [Fact]
    public async Task Without_channel_uses_direct_route_and_skips_resolver()
    {
        var options = RemuxOptions.Create("https://example.com/video.mp4", OutputPath).WithSubtitle("https://example.com/sub.srt");
        _subtitleDownloader
            .DownloadAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(new SubtitleResult.Unavailable());

        await CreateRemuxer().RunAsync(options, _ => { }, TestContext.Current.CancellationToken);

        _routeResolver.DidNotReceiveWithAnyArgs().Resolve(default!);
        await _subtitleDownloader.Received(1).DownloadAsync(
            "https://example.com/sub.srt", _directory, "Direct", Arg.Any<CancellationToken>());
        await _ffmpegProcess.Received(1).ExecuteAsync(
            Arg.Is<FfmpegInput>(i => i.ProxyUrl == null && i.VideoUrl == "https://example.com/video.mp4" && i.OutputPath == OutputPath),
            Arg.Any<Action<ProgressUpdate>>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task With_channel_uses_resolved_route_for_subtitle_and_proxy_for_ffmpeg()
    {
        _routeResolver.Resolve("ORF").Returns(new ResolvedRoute("Austria", "http://proxy-at:8888"));
        _subtitleDownloader
            .DownloadAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(new SubtitleResult.Unavailable());
        var options = RemuxOptions.Create("https://example.com/video.mp4", OutputPath)
            .WithSubtitle("https://example.com/sub.srt")
            .WithChannel("ORF");

        await CreateRemuxer().RunAsync(options, _ => { }, TestContext.Current.CancellationToken);

        await _subtitleDownloader.Received(1).DownloadAsync(
            "https://example.com/sub.srt", _directory, "Austria", Arg.Any<CancellationToken>());
        await _ffmpegProcess.Received(1).ExecuteAsync(
            Arg.Is<FfmpegInput>(i => i.ProxyUrl == "http://proxy-at:8888"),
            Arg.Any<Action<ProgressUpdate>>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Without_subtitle_url_does_not_download_subtitle()
    {
        var options = RemuxOptions.Create("https://example.com/video.mp4", OutputPath);

        var result = await CreateRemuxer().RunAsync(options, _ => { }, TestContext.Current.CancellationToken);

        Assert.True(result.Success);
        Assert.False(result.SubtitleMuxed);
        await _subtitleDownloader.DidNotReceiveWithAnyArgs().DownloadAsync(default!, default!, default!, TestContext.Current.CancellationToken);
        Assert.Empty(_logger.Entries);
    }

    [Fact]
    public async Task Cancelled_subtitle_download_returns_cancelled_result_with_exit_code()
    {
        _subtitleDownloader
            .DownloadAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .ThrowsAsync<OperationCanceledException>();
        var options = RemuxOptions.Create("https://example.com/video.mp4", OutputPath).WithSubtitle("https://example.com/sub.srt");

        var result = await CreateRemuxer().RunAsync(options, _ => { }, TestContext.Current.CancellationToken);

        Assert.Equal(new FfmpegResult(false, -1, "Cancelled", 0), result);
    }

    [Fact]
    public async Task Failed_subtitle_is_logged_as_warning()
    {
        _subtitleDownloader
            .DownloadAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(new SubtitleResult.Failed(SubtitleFailureReason.DownloadFailed, "HTTP 404"));
        var options = RemuxOptions.Create("https://example.com/video.mp4", OutputPath).WithSubtitle("https://example.com/sub.srt");

        await CreateRemuxer().RunAsync(options, _ => { }, TestContext.Current.CancellationToken);

        var entry = Assert.Single(_logger.Entries);
        Assert.Equal(LogLevel.Warning, entry.Level);
        Assert.Equal("Subtitle failed for https://example.com/sub.srt: DownloadFailed HTTP 404", entry.Message);
    }

    [Fact]
    public async Task Temporary_subtitle_file_is_deleted_after_remux()
    {
        var subtitlePath = Path.Combine(_directory, "subtitle.srt");
        await File.WriteAllTextAsync(subtitlePath, "x", TestContext.Current.CancellationToken);
        _subtitleDownloader
            .DownloadAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(new SubtitleResult.Succeeded(new SubtitleTrack("SRT", "eng", []), subtitlePath));
        var options = RemuxOptions.Create("https://example.com/video.mp4", OutputPath).WithSubtitle("https://example.com/sub.srt");

        var result = await CreateRemuxer().RunAsync(options, _ => { }, TestContext.Current.CancellationToken);

        Assert.True(result.SubtitleMuxed);
        Assert.False(File.Exists(subtitlePath));
        await _ffmpegProcess.Received(1).ExecuteAsync(
            Arg.Is<FfmpegInput>(i => i.SubtitlePath == subtitlePath && i.SubtitleLanguage == "eng"),
            Arg.Any<Action<ProgressUpdate>>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Failed_ffmpeg_with_subtitle_does_not_report_subtitle_muxed()
    {
        var subtitlePath = Path.Combine(_directory, "subtitle.srt");
        await File.WriteAllTextAsync(subtitlePath, "x", TestContext.Current.CancellationToken);
        _subtitleDownloader
            .DownloadAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(new SubtitleResult.Succeeded(new SubtitleTrack("SRT", "deu", []), subtitlePath));
        _ffmpegProcess
            .ExecuteAsync(Arg.Any<FfmpegInput>(), Arg.Any<Action<ProgressUpdate>>(), Arg.Any<CancellationToken>())
            .Returns(new FfmpegResult(false, 1, "boom", 3));
        var options = RemuxOptions.Create("https://example.com/video.mp4", OutputPath).WithSubtitle("https://example.com/sub.srt");

        var result = await CreateRemuxer().RunAsync(options, _ => { }, TestContext.Current.CancellationToken);

        Assert.False(result.Success);
        Assert.False(result.SubtitleMuxed);
        Assert.False(File.Exists(subtitlePath));
    }

    [Fact]
    public async Task Delete_failure_of_temporary_subtitle_is_logged_and_ignored()
    {
        const string invalidPath = "invalid\0subtitle.srt";
        _subtitleDownloader
            .DownloadAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(new SubtitleResult.Succeeded(new SubtitleTrack("SRT", "deu", []), invalidPath));
        var options = RemuxOptions.Create("https://example.com/video.mp4", OutputPath).WithSubtitle("https://example.com/sub.srt");

        var result = await CreateRemuxer().RunAsync(options, _ => { }, TestContext.Current.CancellationToken);

        Assert.True(result.Success);
        var entry = Assert.Single(_logger.Entries);
        Assert.Equal(LogLevel.Debug, entry.Level);
        Assert.Equal($"Failed to delete temporary subtitle file {invalidPath}", entry.Message);
        Assert.NotNull(entry.Exception);
    }
}
