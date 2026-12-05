using Akka.Actor;
using Akka.Hosting;
using Akka.TestKit;
using Akka.TestKit.Xunit;
using FunkArr.ArrApi.Sabnzbd;
using FunkArr.ArrApi.Sabnzbd.Models;
using FunkArr.ArrApi.Sabnzbd.Requests;
using FunkArr.ArrApi.Sabnzbd.Services;
using FunkArr.Core.Actors;
using FunkArr.Core.Configuration;
using FunkArr.Core.Data;
using FunkArr.Messages;
using FunkArr.Messages.Download;
using FunkArr.Tests.Shared;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace FunkArr.ArrApi.Tests.Sabnzbd;

public sealed class SabnzbdControllerTests : IAsyncDisposable
{
    private readonly ActorSystem _system = ActorSystem.Create("test");
    private readonly XunitAssertions _assertions = new();
    private readonly string _tempDir = Path.Combine(Path.GetTempPath(), $"funkarr-test-{Guid.NewGuid():N}");
    private readonly TestProbe _manager;
    private readonly TestProbe _history;
    private readonly SabnzbdController _controller;

    public SabnzbdControllerTests()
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
        _controller = new SabnzbdController(
            new SabnzbdQueueService(registry, new TestOptionsMonitor<DownloadOptions>(new DownloadOptions()), dataPaths, NullLogger<SabnzbdQueueService>.Instance),
            new SabnzbdDownloadService(registry, NullLogger<SabnzbdDownloadService>.Instance));
    }

    [Fact]
    public async Task Version_mode_returns_the_version()
    {
        var result = await _controller.HandleGet(Get("version"), TestContext.Current.CancellationToken);

        Assert.Equal(new SabnzbdVersionResponse(SabnzbdConstants.Version), Value(result));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("bogus")]
    public async Task Unknown_mode_returns_invalid_mode_error(string? mode)
    {
        var result = await _controller.HandleGet(Get(mode), TestContext.Current.CancellationToken);

        Assert.Equal(new SabnzbdErrorResponse(false, "Invalid mode"), Value(result));
    }

    [Fact]
    public async Task Get_config_returns_the_config()
    {
        var result = await _controller.HandleGet(Get("get_config"), TestContext.Current.CancellationToken);

        Assert.IsType<SabnzbdConfigResponse>(Value(result));
    }

    [Fact]
    public async Task Fullstatus_asks_the_download_manager()
    {
        var task = _controller.HandleGet(Get("fullstatus"), TestContext.Current.CancellationToken);

        Assert.Equal(new QueryQueue(), _manager.ExpectMsg<QueryQueue>(cancellationToken: TestContext.Current.CancellationToken));
        _manager.Reply(new QueueResult([], 0, 0, false, false, null));

        Assert.IsType<FullStatusResponse>(Value(await task));
    }

    [Fact]
    public async Task Queue_passes_start_limit_and_category_to_the_manager()
    {
        var task = _controller.HandleGet(Get("queue") with { Start = 5, Limit = 10, Category = "movies" }, TestContext.Current.CancellationToken);

        Assert.Equal(new QueryQueue(5, 10, MediaType.Movie), _manager.ExpectMsg<QueryQueue>(cancellationToken: TestContext.Current.CancellationToken));
        _manager.Reply(new QueueResult([], 0, 0, false, false, null));

        Assert.IsType<FunkArr.ArrApi.Sabnzbd.Models.QueueResponse>(Value(await task));
    }

    [Fact]
    public async Task Queue_without_paging_defaults_to_zero()
    {
        var task = _controller.HandleGet(Get("queue"), TestContext.Current.CancellationToken);

        Assert.Equal(new QueryQueue(0, 0, null), _manager.ExpectMsg<QueryQueue>(cancellationToken: TestContext.Current.CancellationToken));
        _manager.Reply(new QueueResult([], 0, 0, false, false, null));
        await task;
    }

    [Fact]
    public async Task Queue_delete_deletes_the_download()
    {
        var id = Guid.NewGuid();
        var task = _controller.HandleGet(Get("queue") with { Name = "delete", Value = id.ToString() }, TestContext.Current.CancellationToken);

        Assert.Equal(new DeleteDownload(id), _manager.ExpectMsg<DeleteDownload>(cancellationToken: TestContext.Current.CancellationToken));
        _manager.Reply(new DeleteDownloadResult(true, null));

        Assert.Equal(new SabnzbdStatusResponse(true), Value(await task));
    }

    [Theory]
    [InlineData("delete", "")]
    [InlineData("delete", null)]
    [InlineData("pause", "x")]
    public async Task Other_queue_commands_return_invalid_queue_command(string name, string? value)
    {
        var result = await _controller.HandleGet(Get("queue") with { Name = name, Value = value }, TestContext.Current.CancellationToken);

        Assert.Equal(new SabnzbdErrorResponse(false, "Invalid queue command"), Value(result));
    }

    [Fact]
    public async Task History_passes_start_limit_and_category_to_the_history_manager()
    {
        var task = _controller.HandleGet(Get("history") with { Start = 2, Limit = 3, Category = "tv" }, TestContext.Current.CancellationToken);

        Assert.Equal(new QueryHistory(2, 3, MediaType.Show), _history.ExpectMsg<QueryHistory>(cancellationToken: TestContext.Current.CancellationToken));
        _history.Reply(new HistoryResult([], 0));

        Assert.IsType<HistoryResponse>(Value(await task));
    }

    [Theory]
    [InlineData("delete", "")]
    [InlineData("delete", null)]
    [InlineData("other", "x")]
    public async Task History_without_a_real_delete_command_lists_the_history(string name, string? value)
    {
        var task = _controller.HandleGet(Get("history") with { Name = name, Value = value }, TestContext.Current.CancellationToken);

        Assert.Equal(new QueryHistory(0, 0, null), _history.ExpectMsg<QueryHistory>(cancellationToken: TestContext.Current.CancellationToken));
        _history.Reply(new HistoryResult([], 0));
        await task;
    }

    [Fact]
    public async Task History_delete_removes_the_entry()
    {
        var id = Guid.NewGuid();
        var task = _controller.HandleGet(Get("history") with { Name = "delete", Value = id.ToString() }, TestContext.Current.CancellationToken);

        Assert.Equal(new RemoveHistoryEntry(id), _history.ExpectMsg<RemoveHistoryEntry>(cancellationToken: TestContext.Current.CancellationToken));
        _history.Reply(new DeleteDownloadResult(true, null));

        Assert.Equal(new SabnzbdStatusResponse(true), Value(await task));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public async Task Retry_without_value_returns_missing_value_error(string? value)
    {
        var result = await _controller.HandleGet(Get("retry") with { Value = value }, TestContext.Current.CancellationToken);

        Assert.Equal(new SabnzbdErrorResponse(false, "Missing value parameter"), Value(result));
    }

    [Fact]
    public async Task Retry_with_unknown_id_maps_the_error_to_an_error_response()
    {
        var result = await _controller.HandleGet(Get("retry") with { Value = "nope" }, TestContext.Current.CancellationToken);

        Assert.Equal(new SabnzbdErrorResponse(false, "Item not found"), Value(result));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("queue")]
    public async Task Post_with_other_mode_returns_invalid_mode_error(string? mode)
    {
        var result = await _controller.HandlePost(new DownloadPostRequest(mode, null, null), null, TestContext.Current.CancellationToken);

        Assert.Equal(new SabnzbdErrorResponse(false, "Invalid mode"), Value(result));
    }

    [Fact]
    public async Task Post_addfile_without_file_returns_error_response()
    {
        var result = await _controller.HandlePost(new DownloadPostRequest("addfile", null, null), null, TestContext.Current.CancellationToken);

        Assert.Equal(new SabnzbdErrorResponse(false, "No NZB file uploaded"), Value(result));
    }

    [Fact]
    public async Task Post_addfile_adds_the_download()
    {
        var id = Guid.NewGuid();
        var bytes = NzbTestData.Generate("Tatort", "https://example.com/v.mp4", null, "ARD", 60, 1000, MediaType.Show);
        var file = new FormFile(new MemoryStream(bytes), 0, bytes.Length, "name", "x.nzb");
        var task = _controller.HandlePost(new DownloadPostRequest("addfile", "tv", null), file, TestContext.Current.CancellationToken);

        _manager.ExpectMsg<AddDownload>(cancellationToken: TestContext.Current.CancellationToken);
        _manager.Reply(new DownloadAdded(id));

        var response = Assert.IsType<SabnzbdAddResponse>(Value(await task));
        Assert.Equal([id.ToString()], response.NzoIds);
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

    private static object? Value(IActionResult result) => Assert.IsType<OkObjectResult>(result).Value;

    private static DownloadGetRequest Get(string? mode) =>
        new(mode, null, null, null, null, null, null, null, null, null);
}
