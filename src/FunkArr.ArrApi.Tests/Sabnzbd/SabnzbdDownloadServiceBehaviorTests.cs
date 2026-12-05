using Akka.Actor;
using Akka.Hosting;
using Akka.TestKit;
using Akka.TestKit.Xunit;
using FunkArr.ArrApi.Sabnzbd.Models;
using FunkArr.ArrApi.Sabnzbd.Services;
using FunkArr.Core.Actors;
using FunkArr.Messages;
using FunkArr.Messages.Download;
using FunkArr.Messages.Shared;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;

namespace FunkArr.ArrApi.Tests.Sabnzbd;

public sealed class SabnzbdDownloadServiceBehaviorTests : IAsyncDisposable
{
    private const string Video = "https://example.com/v.mp4";
    private const string Subtitle = "https://example.com/s.vtt";

    private readonly ActorSystem _system = ActorSystem.Create("test");
    private readonly XunitAssertions _assertions = new();
    private readonly CapturingLogger<SabnzbdDownloadService> _logger = new();
    private readonly TestProbe _manager;
    private readonly TestProbe _history;
    private readonly SabnzbdDownloadService _service;

    public SabnzbdDownloadServiceBehaviorTests()
    {
        var registry = ActorRegistry.For(_system);
        _manager = new TestProbe(_system, _assertions);
        _history = new TestProbe(_system, _assertions);
        registry.Register<IDownloadManager>(_manager);
        registry.Register<IDownloadHistoryManager>(_history);
        _service = new SabnzbdDownloadService(registry, _logger);
    }

    [Fact]
    public async Task AddFile_sends_the_parsed_media_and_returns_the_new_id_without_force_start()
    {
        var id = Guid.NewGuid();
        var task = _service.AddFile(NzbFile(MediaType.Show), null, null, TestContext.Current.CancellationToken);

        var add = _manager.ExpectMsg<AddDownload>(cancellationToken: TestContext.Current.CancellationToken);
        _manager.Reply(new DownloadAdded(id));
        var result = await task;

        var ok = SabnzbdResultAssert.Ok(result);
        Assert.Multiple(
            () => Assert.Equal(
                new AddDownload(new DownloadMedia("Tatort", Video, Subtitle, "ARD", 5400, 123_456, MediaType.Show), DownloadPriority.Normal),
                add),
            () => Assert.True(ok.Data.Status),
            () => Assert.Equal([id.ToString()], ok.Data.NzoIds));
        _manager.ExpectNoMsg(TimeSpan.FromMilliseconds(100), TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task AddFile_with_priority_two_force_starts_the_new_download()
    {
        var id = Guid.NewGuid();
        var task = _service.AddFile(NzbFile(MediaType.Show), null, "2", TestContext.Current.CancellationToken);

        _manager.ExpectMsg<AddDownload>(cancellationToken: TestContext.Current.CancellationToken);
        _manager.Reply(new DownloadAdded(id));
        await task;

        Assert.Equal(new ForceStartDownload(id), _manager.ExpectMsg<ForceStartDownload>(cancellationToken: TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task AddFile_with_other_priority_does_not_force_start()
    {
        var task = _service.AddFile(NzbFile(MediaType.Show), null, "1", TestContext.Current.CancellationToken);

        _manager.ExpectMsg<AddDownload>(cancellationToken: TestContext.Current.CancellationToken);
        _manager.Reply(new DownloadAdded(Guid.NewGuid()));
        await task;

        _manager.ExpectNoMsg(TimeSpan.FromMilliseconds(100), TestContext.Current.CancellationToken);
    }

    [Theory]
    [InlineData(MediaType.Show, "movies", MediaType.Movie)]
    [InlineData(MediaType.Movie, null, MediaType.Movie)]
    [InlineData(MediaType.Movie, "tv", MediaType.Show)]
    [InlineData(MediaType.Show, null, MediaType.Show)]
    public async Task AddFile_category_parameter_overrides_the_nzb_category(MediaType nzbCategory, string? cat, MediaType expected)
    {
        var task = _service.AddFile(NzbFile(nzbCategory), cat, null, TestContext.Current.CancellationToken);

        var add = _manager.ExpectMsg<AddDownload>(cancellationToken: TestContext.Current.CancellationToken);
        _manager.Reply(new DownloadAdded(Guid.NewGuid()));
        await task;

        Assert.Equal(expected, add.Media.Category);
    }

    [Fact]
    public async Task AddFile_with_invalid_xml_returns_error_and_logs_warning()
    {
        var file = new FormFile(new MemoryStream("not xml"u8.ToArray()), 0, 7, "name", "x.nzb");

        var result = await _service.AddFile(file, null, null, TestContext.Current.CancellationToken);

        var error = SabnzbdResultAssert.Error(result);
        var entry = Assert.Single(_logger.Entries);
        Assert.Multiple(
            () => Assert.Equal("Invalid NZB file: not valid XML", error.Message),
            () => Assert.Equal(LogLevel.Warning, entry.Level),
            () => Assert.Equal("Failed to parse NZB file", entry.Message));
    }

    [Fact]
    public async Task AddFile_timeout_returns_504_and_logs_warning()
    {
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var task = _service.AddFile(NzbFile(MediaType.Show), null, null, cts.Token);

        _manager.ExpectMsg<AddDownload>(cancellationToken: TestContext.Current.CancellationToken);
        await cts.CancelAsync();
        var result = await task;

        var error = SabnzbdResultAssert.Error(result);
        var entry = Assert.Single(_logger.Entries);
        Assert.Multiple(
            () => Assert.Equal(new SabnzbdResult<SabnzbdAddResponse>.Error("Request timed out", 504), error),
            () => Assert.Equal(LogLevel.Warning, entry.Level),
            () => Assert.Equal("Timeout adding download for Tatort", entry.Message));
    }

    [Fact]
    public async Task AddFile_manager_failure_returns_error_and_logs_error()
    {
        var task = _service.AddFile(NzbFile(MediaType.Show), null, null, TestContext.Current.CancellationToken);

        _manager.ExpectMsg<AddDownload>(cancellationToken: TestContext.Current.CancellationToken);
        _manager.Reply(new Status.Failure(new InvalidOperationException("boom")));
        var result = await task;

        var error = SabnzbdResultAssert.Error(result);
        var entry = Assert.Single(_logger.Entries);
        Assert.Multiple(
            () => Assert.Equal(new SabnzbdResult<SabnzbdAddResponse>.Error("Download request failed", 400), error),
            () => Assert.Equal(LogLevel.Error, entry.Level),
            () => Assert.Equal("Failed to add download for Tatort", entry.Message),
            () => Assert.Equal("boom", entry.Exception?.Message));
    }

    [Fact]
    public async Task DeleteFromQueue_failure_without_message_uses_default_message()
    {
        var task = _service.DeleteFromQueue(Guid.NewGuid().ToString(), TestContext.Current.CancellationToken);

        _manager.ExpectMsg<DeleteDownload>(cancellationToken: TestContext.Current.CancellationToken);
        _manager.Reply(new DeleteDownloadResult(false, null));

        Assert.Equal("Delete failed", SabnzbdResultAssert.Error(await task).Message);
    }

    [Fact]
    public async Task DeleteFromQueue_success_returns_status_true()
    {
        var task = _service.DeleteFromQueue(Guid.NewGuid().ToString(), TestContext.Current.CancellationToken);

        _manager.ExpectMsg<DeleteDownload>(cancellationToken: TestContext.Current.CancellationToken);
        _manager.Reply(new DeleteDownloadResult(true, null));

        Assert.Equal(new SabnzbdStatusResponse(true), SabnzbdResultAssert.Ok(await task).Data);
    }

    [Fact]
    public async Task DeleteFromQueue_timeout_returns_504_and_logs_warning()
    {
        var id = Guid.NewGuid();
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var task = _service.DeleteFromQueue(id.ToString(), cts.Token);

        _manager.ExpectMsg<DeleteDownload>(cancellationToken: TestContext.Current.CancellationToken);
        await cts.CancelAsync();
        var result = await task;

        var entry = Assert.Single(_logger.Entries);
        Assert.Multiple(
            () => Assert.Equal(new SabnzbdResult<SabnzbdStatusResponse>.Error("Request timed out", 504), SabnzbdResultAssert.Error(result)),
            () => Assert.Equal(LogLevel.Warning, entry.Level),
            () => Assert.Equal($"Timeout deleting download {id}", entry.Message));
    }

    [Fact]
    public async Task DeleteFromHistory_failure_returns_the_actor_error()
    {
        var task = _service.DeleteFromHistory(Guid.NewGuid().ToString(), TestContext.Current.CancellationToken);

        _history.ExpectMsg<RemoveHistoryEntry>(cancellationToken: TestContext.Current.CancellationToken);
        _history.Reply(new DeleteDownloadResult(false, "Not found"));

        Assert.Equal("Not found", SabnzbdResultAssert.Error(await task).Message);
    }

    [Fact]
    public async Task DeleteFromHistory_failure_without_message_uses_default_message()
    {
        var task = _service.DeleteFromHistory(Guid.NewGuid().ToString(), TestContext.Current.CancellationToken);

        _history.ExpectMsg<RemoveHistoryEntry>(cancellationToken: TestContext.Current.CancellationToken);
        _history.Reply(new DeleteDownloadResult(false, null));

        Assert.Equal("Delete failed", SabnzbdResultAssert.Error(await task).Message);
    }

    [Fact]
    public async Task DeleteFromHistory_timeout_returns_504_and_logs_warning()
    {
        var id = Guid.NewGuid();
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var task = _service.DeleteFromHistory(id.ToString(), cts.Token);

        _history.ExpectMsg<RemoveHistoryEntry>(cancellationToken: TestContext.Current.CancellationToken);
        await cts.CancelAsync();
        var result = await task;

        var entry = Assert.Single(_logger.Entries);
        Assert.Multiple(
            () => Assert.Equal(new SabnzbdResult<SabnzbdStatusResponse>.Error("Request timed out", 504), SabnzbdResultAssert.Error(result)),
            () => Assert.Equal(LogLevel.Warning, entry.Level),
            () => Assert.Equal($"Timeout deleting history entry {id}", entry.Message));
    }

    [Fact]
    public async Task Retry_failure_without_message_uses_default_message()
    {
        var task = _service.Retry(Guid.NewGuid().ToString(), TestContext.Current.CancellationToken);

        _manager.ExpectMsg<RetryDownload>(cancellationToken: TestContext.Current.CancellationToken);
        _manager.Reply(new RetryDownloadResult(false, null));

        Assert.Equal("Retry failed", SabnzbdResultAssert.Error(await task).Message);
    }

    [Fact]
    public async Task Retry_timeout_returns_504_and_logs_warning()
    {
        var id = Guid.NewGuid();
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var task = _service.Retry(id.ToString(), cts.Token);

        _manager.ExpectMsg<RetryDownload>(cancellationToken: TestContext.Current.CancellationToken);
        await cts.CancelAsync();
        var result = await task;

        var entry = Assert.Single(_logger.Entries);
        Assert.Multiple(
            () => Assert.Equal(new SabnzbdResult<SabnzbdStatusResponse>.Error("Request timed out", 504), SabnzbdResultAssert.Error(result)),
            () => Assert.Equal(LogLevel.Warning, entry.Level),
            () => Assert.Equal($"Timeout retrying download {id}", entry.Message));
    }

    public async ValueTask DisposeAsync() => await _system.Terminate();

    private static FormFile NzbFile(MediaType category)
    {
        var bytes = NzbTestData.Generate("Tatort", Video, Subtitle, "ARD", 5400, 123_456, category);
        return new FormFile(new MemoryStream(bytes), 0, bytes.Length, "name", "x.nzb");
    }
}
