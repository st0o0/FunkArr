using FunkArr.Download.Worker;
using FunkArr.Messages.Download;
using FunkArr.Messages.Shared;
using FunkArr.Persistence;
using FunkArr.Persistence.Events.Download;
using FunkArr.Persistence.Events.Shared;

namespace FunkArr.Download.Tests.Worker;

public sealed class DownloadWorkerStateProgressTests
{
    private static DownloadWorkerState InitializedState(long size)
    {
        var state = new DownloadWorkerState();
        state.Apply(new DownloadInitialized(
            Guid.NewGuid(),
            new PersistedDownloadMedia("T", "https://example.com/v.mp4", null, "ARD", 60, size, PersistedMediaType.Show)));
        return state;
    }

    [Fact]
    public void Apply_WorkerProgress_grows_media_size_to_larger_total()
    {
        var state = InitializedState(100);

        state.Apply(new WorkerProgress(new DownloadProgress(10, 20, 1.5), DownloadPhase.VideoDownload, 500));

        Assert.Equal(500L, state.Media!.Size);
        Assert.Equal(new DownloadProgress(10, 20, 1.5), state.Progress);
        Assert.Equal(DownloadPhase.VideoDownload, state.Phase);
    }

    [Fact]
    public void Apply_WorkerProgress_never_shrinks_media_size()
    {
        var state = InitializedState(1000);

        state.Apply(new WorkerProgress(new DownloadProgress(1, 1, 1.0), DownloadPhase.VideoDownload, 400));

        Assert.Equal(1000L, state.Media!.Size);
    }

    [Fact]
    public void Apply_WorkerProgress_without_media_only_updates_progress()
    {
        var state = new DownloadWorkerState();

        state.Apply(new WorkerProgress(new DownloadProgress(5, 6, 2.0), DownloadPhase.VideoDownload, 999));

        Assert.Null(state.Media);
        Assert.Equal(new DownloadProgress(5, 6, 2.0), state.Progress);
    }

    [Fact]
    public void Apply_PhaseChange_sets_phase_only()
    {
        var state = InitializedState(100);

        state.Apply(new PhaseChange(DownloadPhase.Completed));

        Assert.Equal(DownloadPhase.Completed, state.Phase);
        Assert.Equal(WorkerStatus.Initialized, state.Status);
    }
}
