using System.Net;
using FunkArr.Download.Subtitles;
using Microsoft.Extensions.Logging;
using NSubstitute;

namespace FunkArr.Download.Tests.Subtitles;

public sealed class SubtitleDownloaderTests : IDisposable
{
    private const string ValidSrt = "1\n00:00:01,000 --> 00:00:02,000\nHallo\n\n2\n00:00:03,000 --> 00:00:04,000\nWelt\n";
    private const string ExpectedSrt = "1\n00:00:01,000 --> 00:00:02,000\nHallo\n\n2\n00:00:03,000 --> 00:00:04,000\nWelt\n\n";
    private const string CountInstrument = "funkarr.download.subtitle_total";
    private const string DurationInstrument = "funkarr.download.subtitle_duration_seconds";

    private readonly string _directory = Path.Combine(Path.GetTempPath(), "funkarr-subtitle-" + Guid.NewGuid().ToString("N"));
    private readonly IHttpClientFactory _clientFactory = Substitute.For<IHttpClientFactory>();
    private readonly CapturingLogger<SubtitleDownloader> _logger = new();
    private readonly TelemetryRecorder _telemetry = new();

    public SubtitleDownloaderTests() => Directory.CreateDirectory(_directory);

    public void Dispose()
    {
        _telemetry.Dispose();
        Directory.Delete(_directory, recursive: true);
    }

    private (string Status, string Format)[] Counts() =>
        [.. _telemetry.Of(CountInstrument).Select(m => ((string)m.Tags["status"]!, (string)m.Tags["format"]!))];

    private SubtitleDownloader CreateDownloader(Func<HttpRequestMessage, HttpResponseMessage> respond)
    {
        _clientFactory.CreateClient(Arg.Any<string>())
            .Returns(_ => new HttpClient(new StubHandler(respond)));
        return new SubtitleDownloader(_clientFactory, _logger);
    }

    private SubtitleDownloader CreateDownloader(string content) =>
        CreateDownloader(_ => new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(content) });

    [Fact]
    public async Task Srt_content_is_converted_and_written_to_subtitle_file()
    {
        var downloader = CreateDownloader(ValidSrt);

        var result = await downloader.DownloadAsync("https://example.com/sub.srt", _directory, "Direct", TestContext.Current.CancellationToken);

        var succeeded = Assert.IsType<SubtitleResult.Succeeded>(result);
        Assert.Equal(Path.Combine(_directory, "subtitle.srt"), succeeded.FilePath);
        Assert.Equal(ExpectedSrt, await File.ReadAllTextAsync(succeeded.FilePath, TestContext.Current.CancellationToken));
        Assert.Equal("SRT", succeeded.Track.Format);
        Assert.Equal("deu", succeeded.Track.Language);
        Assert.Equal(["Hallo", "Welt"], succeeded.Track.Cues.Select(c => c.Text).ToArray());
    }

    [Fact]
    public async Task Download_uses_route_specific_client_name()
    {
        var downloader = CreateDownloader(ValidSrt);

        await downloader.DownloadAsync("https://example.com/sub.srt", _directory, "Austria", TestContext.Current.CancellationToken);

        _clientFactory.Received(1).CreateClient("route:Austria");
    }

    [Fact]
    public async Task Success_records_metrics_and_debug_log()
    {
        var downloader = CreateDownloader(ValidSrt);

        await downloader.DownloadAsync("https://example.com/sub.srt", _directory, "Direct", TestContext.Current.CancellationToken);

        Assert.Equal([("succeeded", "srt")], Counts());
        Assert.True(Assert.Single(_telemetry.Of(DurationInstrument)).Value >= 0);
        var entry = Assert.Single(_logger.Entries);
        Assert.Equal(LogLevel.Debug, entry.Level);
        Assert.Equal("Subtitle prepared from https://example.com/sub.srt, format SRT", entry.Message);
    }

    [Fact]
    public async Task WebVtt_content_is_detected_and_converted()
    {
        var downloader = CreateDownloader("WEBVTT\n\n00:00:01.000 --> 00:00:02.000\nHallo\n");

        var result = await downloader.DownloadAsync("https://example.com/sub.vtt", _directory, "Direct", TestContext.Current.CancellationToken);

        var succeeded = Assert.IsType<SubtitleResult.Succeeded>(result);
        Assert.Equal("WebVTT", succeeded.Track.Format);
        Assert.Equal("1\n00:00:01,000 --> 00:00:02,000\nHallo\n\n", await File.ReadAllTextAsync(succeeded.FilePath, TestContext.Current.CancellationToken));
        Assert.Equal([("succeeded", "webvtt")], Counts());
    }

    [Fact]
    public async Task Ttml_content_is_detected_and_converted()
    {
        var downloader = CreateDownloader("""<tt xmlns="http://www.w3.org/ns/ttml"><body><div><p begin="1s" end="2s">Hallo</p></div></body></tt>""");

        var result = await downloader.DownloadAsync("https://example.com/sub.xml", _directory, "Direct", TestContext.Current.CancellationToken);

        var succeeded = Assert.IsType<SubtitleResult.Succeeded>(result);
        Assert.Equal("TTML", succeeded.Track.Format);
        Assert.Equal("1\n00:00:01,000 --> 00:00:02,000\nHallo\n\n", await File.ReadAllTextAsync(succeeded.FilePath, TestContext.Current.CancellationToken));
    }

    // HttpContent.ReadAsStringAsync already consumes one UTF-8 byte order mark, so only a second one reaches the
    // downloader's own BOM handling.
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public async Task Leading_byte_order_marks_are_stripped_before_format_detection(int markCount)
    {
        var downloader = CreateDownloader(new string('﻿', markCount) + "WEBVTT\n\n00:00:01.000 --> 00:00:02.000\nHallo\n");

        var result = await downloader.DownloadAsync("https://example.com/sub.vtt", _directory, "Direct", TestContext.Current.CancellationToken);

        var succeeded = Assert.IsType<SubtitleResult.Succeeded>(result);
        Assert.Equal("WebVTT", succeeded.Track.Format);
        Assert.Equal("Hallo", Assert.Single(succeeded.Track.Cues).Text);
    }

    [Fact]
    public async Task Http_error_status_fails_with_status_code()
    {
        var downloader = CreateDownloader(_ => new HttpResponseMessage(HttpStatusCode.NotFound));

        var result = await downloader.DownloadAsync("https://example.com/sub.srt", _directory, "Direct", TestContext.Current.CancellationToken);

        var failed = Assert.IsType<SubtitleResult.Failed>(result);
        Assert.Equal(SubtitleFailureReason.DownloadFailed, failed.Reason);
        Assert.Equal("HTTP 404", failed.Detail);
        Assert.Equal([("failed", "unknown")], Counts());
        Assert.Single(_telemetry.Of(DurationInstrument));
        var entry = Assert.Single(_logger.Entries);
        Assert.Equal(LogLevel.Warning, entry.Level);
        Assert.Equal("Subtitle preparation failed for https://example.com/sub.srt: DownloadFailed HTTP 404", entry.Message);
        Assert.Empty(Directory.GetFiles(_directory));
    }

    [Fact]
    public async Task Http_exception_fails_with_exception_message()
    {
        var downloader = CreateDownloader(_ => throw new HttpRequestException("connection refused"));

        var result = await downloader.DownloadAsync("https://example.com/sub.srt", _directory, "Direct", TestContext.Current.CancellationToken);

        var failed = Assert.IsType<SubtitleResult.Failed>(result);
        Assert.Equal(SubtitleFailureReason.DownloadFailed, failed.Reason);
        Assert.Equal("connection refused", failed.Detail);
        Assert.Equal([("failed", "unknown")], Counts());
    }

    [Fact]
    public async Task Cancellation_propagates_and_is_not_reported_as_failure()
    {
        var downloader = CreateDownloader(_ => throw new OperationCanceledException());

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            downloader.DownloadAsync("https://example.com/sub.srt", _directory, "Direct", CancellationToken.None));

        Assert.Empty(Counts());
        Assert.Empty(_logger.Entries);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   \n\t ")]
    public async Task Blank_content_fails_with_empty_content(string content)
    {
        var downloader = CreateDownloader(content);

        var result = await downloader.DownloadAsync("https://example.com/sub.srt", _directory, "Direct", TestContext.Current.CancellationToken);

        var failed = Assert.IsType<SubtitleResult.Failed>(result);
        Assert.Equal(SubtitleFailureReason.EmptyContent, failed.Reason);
        Assert.Null(failed.Detail);
        Assert.Equal([("failed", "unknown")], Counts());
    }

    [Fact]
    public async Task Unrecognized_content_fails_with_unrecognized_format()
    {
        var downloader = CreateDownloader("this is not a subtitle");

        var result = await downloader.DownloadAsync("https://example.com/sub.txt", _directory, "Direct", TestContext.Current.CancellationToken);

        var failed = Assert.IsType<SubtitleResult.Failed>(result);
        Assert.Equal(SubtitleFailureReason.UnrecognizedFormat, failed.Reason);
        Assert.Empty(Directory.GetFiles(_directory));
    }

    [Fact]
    public async Task Recognized_format_without_cues_fails_with_conversion_failed()
    {
        var downloader = CreateDownloader("WEBVTT\n\n");

        var result = await downloader.DownloadAsync("https://example.com/sub.vtt", _directory, "Direct", TestContext.Current.CancellationToken);

        var failed = Assert.IsType<SubtitleResult.Failed>(result);
        Assert.Equal(SubtitleFailureReason.ConversionFailed, failed.Reason);
        Assert.Equal("WebVTT parsed but produced no cues", failed.Detail);
        Assert.Empty(Directory.GetFiles(_directory));
    }

    [Fact]
    public async Task Write_failure_is_reported_as_download_failed_with_exception_log()
    {
        var missingDirectory = Path.Combine(_directory, "does", "not", "exist");
        var downloader = CreateDownloader(ValidSrt);

        var result = await downloader.DownloadAsync("https://example.com/sub.srt", missingDirectory, "Direct", TestContext.Current.CancellationToken);

        var failed = Assert.IsType<SubtitleResult.Failed>(result);
        Assert.Equal(SubtitleFailureReason.DownloadFailed, failed.Reason);
        Assert.False(string.IsNullOrEmpty(failed.Detail));
        Assert.Equal([("failed", "unknown")], Counts());
        Assert.Single(_telemetry.Of(DurationInstrument));
        var entry = Assert.Single(_logger.Entries);
        Assert.Equal(LogLevel.Warning, entry.Level);
        Assert.Equal("Subtitle preparation failed for https://example.com/sub.srt", entry.Message);
        Assert.NotNull(entry.Exception);
    }

    private sealed class StubHandler(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(respond(request));
    }
}
