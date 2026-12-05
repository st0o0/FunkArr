using Akka.Actor;
using Akka.Hosting;
using Akka.TestKit;
using Akka.TestKit.Xunit;
using FunkArr.ArrApi.Sabnzbd.Models;
using FunkArr.ArrApi.Sabnzbd.Services;
using FunkArr.Core.Actors;
using FunkArr.Core.Configuration;
using FunkArr.Core.Data;
using FunkArr.Messages;
using FunkArr.Messages.Download;
using FunkArr.Messages.Shared;
using FunkArr.Tests.Shared;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace FunkArr.ArrApi.Tests.Sabnzbd;

public sealed class SabnzbdQueueServiceBehaviorTests : IAsyncDisposable
{
    private readonly ActorSystem _system = ActorSystem.Create("test");
    private readonly XunitAssertions _assertions = new();
    private readonly CapturingLogger<SabnzbdQueueService> _logger = new();
    private readonly string _tempDir = Path.Combine(Path.GetTempPath(), $"funkarr-test-{Guid.NewGuid():N}");
    private readonly TestProbe _manager;
    private readonly TestProbe _history;
    private readonly SabnzbdQueueService _service;

    public SabnzbdQueueServiceBehaviorTests()
    {
        Directory.CreateDirectory(_tempDir);
        var dataPaths = new DataPaths(
            Options.Create(new FunkArrOptions { DataPath = _tempDir }),
            Options.Create(new DownloadOptions()));
        dataPaths.EnsureDirectories();

        var registry = ActorRegistry.For(_system);
        _manager = new TestProbe(_system, _assertions);
        _history = new TestProbe(_system, _assertions);
        registry.Register<IDownloadManager>(_manager);
        registry.Register<IDownloadHistoryManager>(_history);
        _service = new SabnzbdQueueService(registry, new TestOptionsMonitor<DownloadOptions>(new DownloadOptions()), dataPaths, _logger);
    }

    [Fact]
    public async Task GetFullStatus_sums_the_speed_of_processing_items_with_known_size_and_speed()
    {
        var task = _service.GetFullStatus(TestContext.Current.CancellationToken);

        _manager.ExpectMsg<QueryQueue>(cancellationToken: TestContext.Current.CancellationToken);
        _manager.Reply(new QueueResult(
        [
            Item(DownloadStatus.Processing, totalBytes: 1000, bytes: 500, timeUs: 5_000_000, speed: 1.0),
            Item(DownloadStatus.Processing, totalBytes: 1000, bytes: 400, timeUs: 500_000, speed: 1.0),
            Item(DownloadStatus.Queued, totalBytes: 1000, bytes: 9999, timeUs: 1_000_000, speed: 1.0),
            Item(DownloadStatus.Processing, totalBytes: 1000, bytes: 7777, timeUs: 1_000_000, speed: 0),
            Item(DownloadStatus.Processing, totalBytes: 0, bytes: 6666, timeUs: 1_000_000, speed: 2.0)
        ], 5, 5, true, false, null));
        var result = await task;

        var response = Assert.IsType<FullStatusResponse>(SabnzbdResultAssert.Ok(result).Data);
        Assert.Multiple(
            () => Assert.Equal("500", response.Status.Speed),
            () => Assert.True(response.Status.Paused));
    }

    [Fact]
    public async Task GetQueue_timeout_returns_504_and_logs_warning()
    {
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var task = _service.GetQueue(0, 10, null, cts.Token);

        _manager.ExpectMsg<QueryQueue>(cancellationToken: TestContext.Current.CancellationToken);
        await cts.CancelAsync();
        var result = await task;

        AssertTimeout(SabnzbdResultAssert.Error(result), "Timeout querying download queue");
    }

    [Fact]
    public async Task GetHistory_timeout_returns_504_and_logs_warning()
    {
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var task = _service.GetHistory(0, 10, null, cts.Token);

        _history.ExpectMsg<QueryHistory>(cancellationToken: TestContext.Current.CancellationToken);
        await cts.CancelAsync();
        var result = await task;

        AssertTimeout(SabnzbdResultAssert.Error(result), "Timeout querying download history");
    }

    [Fact]
    public async Task GetFullStatus_timeout_returns_504_and_logs_warning()
    {
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var task = _service.GetFullStatus(cts.Token);

        _manager.ExpectMsg<QueryQueue>(cancellationToken: TestContext.Current.CancellationToken);
        await cts.CancelAsync();
        var result = await task;

        AssertTimeout(SabnzbdResultAssert.Error(result), "Timeout querying full status");
    }

    public async ValueTask DisposeAsync()
    {
        await _system.Terminate();
        try
        {
            Directory.Delete(_tempDir, true);
        }
        catch (IOException ex)
        {
            System.Diagnostics.Trace.WriteLine($"Test cleanup failed: {ex.Message}");
        }
    }

    private void AssertTimeout<T>(SabnzbdResult<T>.Error error, string expectedLog)
    {
        var entry = Assert.Single(_logger.Entries);
        Assert.Multiple(
            () => Assert.Equal(new SabnzbdResult<T>.Error("Request timed out", 504), error),
            () => Assert.Equal(LogLevel.Warning, entry.Level),
            () => Assert.Equal(expectedLog, entry.Message));
    }

    private static QueueItem Item(DownloadStatus status, long totalBytes, long bytes, long timeUs, double speed) =>
        new(Guid.NewGuid(), "T", status, "ARD", false, totalBytes, new DownloadProgress(bytes, timeUs, speed),
            60, MediaType.Show, DownloadPriority.Normal, DownloadPhase.VideoDownload, 1);
}
