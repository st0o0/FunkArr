using Akka.Actor;
using Akka.Event;
using Akka.Persistence;
using FunkArr.Core.Actors;
using FunkArr.Core.Configuration;
using FunkArr.Core.Data;
using FunkArr.Download.Ffmpeg;
using FunkArr.Messages.Download;
using FunkArr.Messages.Shared;
using FunkArr.Persistence.Events.Download;
using Microsoft.Extensions.Options;
using Terp.Akka;
using Terp.Diagnostics;
using Terp.Resilience;

namespace FunkArr.Download.Worker;

public sealed class DownloadWorker : ReceivePersistentActor, IWithTimers
{
    private const string RetryTimerKey = "retry";

    private readonly ILoggingAdapter _log = Context.GetLogger();
    private readonly IActorRef _downloadManager = Context.GetActor<IDownloadManager>();
    private readonly IActorRef _downloadHistory = Context.GetActor<IDownloadHistoryManager>();
    private readonly IRemuxer _remuxer;
    private readonly IDataFiles _dataFiles;
    private readonly DataPaths _dataPaths;
    private readonly IOptionsMonitor<DownloadOptions> _optionsMonitor;
    private readonly TimeProvider _timeProvider;
    private readonly BackoffPolicy _backoff;
    private readonly Guid _downloadId;
    private readonly DownloadWorkerState _state = DownloadWorkerState.Empty;
    private CancellationTokenSource? _cts;

    public ITimerScheduler Timers { get; set; } = null!;
    public override string PersistenceId => $"download-{field}";

    private sealed record RetryAttempt;

    public DownloadWorker(
        IRemuxer remuxer, IDataFiles dataFiles, DataPaths dataPaths,
        IOptionsMonitor<DownloadOptions> options, TimeProvider timeProvider, string entityId)
    {
        _downloadId = Guid.Parse(entityId);
        PersistenceId = entityId;
        _remuxer = remuxer;
        _dataFiles = dataFiles;
        _dataPaths = dataPaths;
        _optionsMonitor = options;
        _timeProvider = timeProvider;
        _backoff = Backoff.Create(options.CurrentValue.RetryBackoffBase, maxDelay: TimeSpan.FromMinutes(5));

        Command<InitDownload>(HandleInit);
        Command<StartDownload>(HandleStart);
        Command<CancelDownload>(HandleCancel);
        Command<ResetDownload>(HandleReset);
        Command<QueryWorkerStatus>(HandleQueryStatus);
        Command<ProgressUpdate>(HandleProgress);
        Command<FfmpegResult>(HandleFfmpegResult);
        Command<RetryAttempt>(_ => HandleRetry());

        Recover<DownloadInitialized>(evt => _state.Apply(evt));
        Recover<DownloadStarted>(evt => _state.Apply(evt));
        Recover<DownloadSucceeded>(evt => _state.Apply(evt));
        Recover<DownloadFaulted>(evt => _state.Apply(evt));
        Recover<DownloadAttemptStarted>(evt => _state.Apply(evt));
        Recover<RecoveryCompleted>(_ => OnRecoveryCompleted());
    }

    private void HandleInit(InitDownload cmd)
    {
        if (_state.IsInitialized)
        {
            return;
        }

        Persist(new DownloadInitialized(cmd.DownloadId, cmd.Media.ToPersistence()), e => _state.Apply(e));
    }

    private void HandleStart(StartDownload cmd)
    {
        if (!_state.IsInitialized)
        {
            return;
        }

        if (_state.Status == WorkerStatus.Completed)
        {
            _log.Info("Download {DownloadId} already completed, releasing slot", cmd.DownloadId);
            _downloadManager.Tell(new SlotFree(cmd.DownloadId));
            return;
        }

        if (_state.Status == WorkerStatus.Failed)
        {
            _log.Info("Download {DownloadId} resetting from Failed state after recovery", cmd.DownloadId);
            Timers.Cancel(RetryTimerKey);
            Persist(new DownloadInitialized(_downloadId, _state.Media!.ToPersistence()), e =>
            {
                _state.Apply(e);
                StartDownloadFlow(cmd.DownloadId);
            });
            return;
        }

        if (_state.Status != WorkerStatus.Initialized)
        {
            return;
        }

        StartDownloadFlow(cmd.DownloadId);
    }

    private void StartDownloadFlow(Guid downloadId)
    {
        if (string.IsNullOrEmpty(_state.Media!.VideoUrl))
        {
            _log.Warning("Download {DownloadId} failed - video URL is empty: {Title}", downloadId,
                _state.Media.Title);
            Persist(new DownloadFaulted(downloadId, "Video URL is empty"),
                e => _state.Apply(e));
            DeferAsync("notify", _ =>
            {
                _downloadManager.Tell(new SlotFree(downloadId));
                _downloadHistory.Tell(_state.ToRecordDownload(_downloadId, _timeProvider, 0, null));
            });
            return;
        }

        var paths = ResolvePaths();
        _dataFiles.CreateDirectory(Path.GetDirectoryName(paths.IncompletePath)!);

        _log.Info("Download {DownloadId} started: {Title}", downloadId, _state.Media.Title);
        Persist(new DownloadAttemptStarted(downloadId, 1), e => _state.Apply(e));
        DeferAsync("start", _ => StartFfmpeg(paths.IncompletePath));
    }

    private void HandleCancel(CancelDownload _) => CancelRunning();

    private void HandleReset(ResetDownload _)
    {
        if (_state.Status is not (WorkerStatus.Failed or WorkerStatus.Completed))
        {
            return;
        }

        Timers.Cancel(RetryTimerKey);
        Persist(new DownloadInitialized(_downloadId, _state.Media!.ToPersistence()), e => _state.Apply(e));
    }

    private void HandleQueryStatus(QueryWorkerStatus _)
    {
        if (!_state.IsInitialized)
        {
            return;
        }

        Sender.Tell(new WorkerStatusResult(
            _downloadId,
            _state.Media!.Title,
            _state.Media.Category,
            _state.Media.Channel,
            _state.SubtitleMuxed,
            _state.Media.Size,
            _state.Status,
            _state.Progress,
            _state.Media.Duration,
            _state.FailMessage,
            _state.Phase,
            _state.Attempt));
    }

    private void HandleProgress(ProgressUpdate msg)
    {
        if (!_state.IsInitialized)
        {
            return;
        }

        var phase = DownloadPhaseExtensions.DerivePhase(msg.TotalSize, _state.Media!.Size, msg.OutTimeUs);

        _state.Apply(new WorkerProgress(new DownloadProgress(msg.TotalSize, msg.OutTimeUs, msg.Speed), phase, msg.TotalSize));
    }

    private void HandleFfmpegResult(FfmpegResult msg)
    {
        if (!_state.IsInitialized)
        {
            return;
        }

        var paths = ResolvePaths();
        _state.SetSubtitleMuxed(msg.SubtitleMuxed);

        if (msg.Success)
        {
            _state.Apply(new PhaseChange(DownloadPhase.Moving));

            try
            {
                _dataFiles.CreateDirectory(Path.GetDirectoryName(paths.CompletePath)!);
                _dataFiles.Move(paths.IncompletePath, paths.CompletePath);
            }
            catch (Exception ex)
            {
                Telemetry.MoveFailed.Up();
                _log.Warning(ex, "Download {DownloadId} move failed: {Title}", _downloadId, _state.Media!.Title);
                msg = msg with { Success = false, Error = $"Move failed: {ex.Message}" };
            }
        }

        if (msg.Success)
        {
            var completedAt = _timeProvider.GetUtcNow().ToUnixTimeSeconds();
            _log.Info("Download {DownloadId} completed in {Elapsed}s: {Title}", _downloadId, msg.ElapsedSeconds,
                _state.Media!.Title);
            Persist(new DownloadSucceeded(_downloadId, msg.ElapsedSeconds, completedAt), e => _state.Apply(e));
            DeferAsync("notify", _ =>
            {
                _dataFiles.Remove(Path.GetDirectoryName(paths.IncompletePath)!);
                _downloadManager.Tell(new SlotFree(_downloadId));
                _downloadHistory.Tell(_state.ToRecordDownload(_downloadId, _timeProvider, msg.ElapsedSeconds, paths));
            });
        }
        else
        {
            var reason = msg.Error ?? "FFmpeg failed";

            _log.Warning("Download {DownloadId} failed: {Reason} - {Title}", _downloadId, reason, _state.Media!.Title);
            Persist(new DownloadFaulted(_downloadId, reason, msg.FailureKind.ToPersistence()), e => _state.Apply(e));

            if (ShouldRetry(msg.FailureKind))
            {
                var delay = _backoff.DelayWithJitter(Math.Max(0, _state.Attempt - 1));
                _log.Info("Download {DownloadId} scheduling retry {Attempt} in {Delay}s", _downloadId,
                    _state.Attempt + 1, delay.TotalSeconds);
                Timers.StartSingleTimer(RetryTimerKey, new RetryAttempt(), delay);
            }
            else
            {
                DeferAsync("notify", _ =>
                {
                    _downloadManager.Tell(new SlotFree(_downloadId));
                    _downloadHistory.Tell(_state.ToRecordDownload(_downloadId, _timeProvider, 0, null));
                });
            }
        }
    }

    private void HandleRetry()
    {
        if (!_state.IsInitialized || _state.Status != WorkerStatus.Failed)
        {
            return;
        }

        var paths = ResolvePaths();
        _dataFiles.CreateDirectory(Path.GetDirectoryName(paths.IncompletePath)!);

        var attempt = _state.Attempt + 1;
        Telemetry.Retries.Up(new KeyValuePair<string, object?>("reason",
            _state.LastFailureKind?.ToString().ToLowerInvariant() ?? "unknown"));
        _log.Info("Download {DownloadId} retry attempt {Attempt}: {Title}", _downloadId, attempt, _state.Media!.Title);
        Persist(new DownloadAttemptStarted(_downloadId, attempt), e => _state.Apply(e));
        DeferAsync("start", _ => StartFfmpeg(paths.IncompletePath));
    }

    private bool ShouldRetry(FailureKind failureKind)
    {
        var opts = _optionsMonitor.CurrentValue;
        return opts.RetryEnabled
               && failureKind == FailureKind.Transient
               && _state.Attempt <= opts.MaxRetries;
    }

    private void StartFfmpeg(string outputPath)
    {
        _cts = new CancellationTokenSource();
        var self = Self;
        var options = RemuxOptions.Create(_state.Media!.VideoUrl, outputPath)
            .WithSubtitle(_state.Media.SubtitleUrl)
            .WithChannel(_state.Media.Channel);
        _remuxer.RunAsync(options, self.Tell, _cts.Token)
            .PipeTo(self, failure: ex => new FfmpegResult(false, -1, ex.Message, 0));
    }

    private DataPaths.ResolvedDownload ResolvePaths() =>
        _dataPaths.ResolveDownload(_downloadId.ToString(), _state.Media!.Title,
            _state.Media.Category.ToString().ToLowerInvariant(), _optionsMonitor.CurrentValue.Categories);

    private void CancelRunning()
    {
        Timers.Cancel(RetryTimerKey);
        _cts?.Cancel();
        _cts?.Dispose();
        _cts = null;
    }

    private void OnRecoveryCompleted()
    {
        if (_state.Phase.IsTransient())
        {
            _state.ResetAfterRecovery();
        }
    }

    protected override void PostStop() => CancelRunning();
}
