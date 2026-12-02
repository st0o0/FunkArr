using System.Collections.Immutable;
using System.IO.Abstractions;
using Akka.Actor;
using Akka.Event;
using Akka.Streams;
using Akka.Streams.Dsl;
using FunkArr.Core.Actors;
using FunkArr.Core.Data;
using FunkArr.Messages.History;
using FunkArr.Messages.RuleSet;
using FunkArr.RuleSet.Worker;
using Terp.Akka;
using Terp.Diagnostics;

namespace FunkArr.RuleSet.Manager;

public sealed class RuleSetManager : ReceiveActor, IWithTimers
{
    public sealed record ScanRuleSets;

    private sealed record FileChanged(string RuleSetId);

    private sealed record FullRescanRequested;

    private sealed record FlushChanges;

    private sealed record StatsLoaded(
        Dictionary<string, WorkerSummary> Summaries,
        IImmutableList<ScoringStatsQueryResult> Stats);

    private sealed record StatsLoadFailed(Dictionary<string, WorkerSummary> Summaries, Exception Cause);

    private static readonly TimeSpan _defaultDebounceWindow = TimeSpan.FromSeconds(2);
    private static readonly TimeSpan _statsTimeout = TimeSpan.FromSeconds(3);

    private readonly ILoggingAdapter _log = Context.GetLogger();
    private readonly IActorRef _ruleSetRegion = Context.GetActor<IRuleSetRegion>();
    private readonly IMaterializer _materializer = Context.Materializer();
    private readonly RuleSetStore _store;
    private readonly IDataFiles _dataFiles;
    private readonly DataPaths _dataPaths;
    private readonly TimeSpan _debounceWindow;
    private readonly RuleSetManagerState _state = new();
    private IFileSystemWatcher? _communityWatcher;
    private IFileSystemWatcher? _localWatcher;

    public ITimerScheduler Timers { get; set; } = null!;

    public RuleSetManager(RuleSetStore store, IDataFiles dataFiles, DataPaths dataPaths, TimeSpan? debounceWindow = null)
    {
        _store = store;
        _dataFiles = dataFiles;
        _dataPaths = dataPaths;
        _debounceWindow = debounceWindow ?? _defaultDebounceWindow;

        Receive<ScanRuleSets>(_ => HandleScan());
        Receive<FileChanged>(HandleFileChanged);
        Receive<FullRescanRequested>(_ => HandleFullRescanRequested());
        Receive<FlushChanges>(_ => HandleFlush());
        Receive<QueryRuleSetDetail>(HandleQueryDetail);
        Receive<QueryRuleSetSummaries>(_ => HandleQuerySummaries());
        Receive<WorkerReady>(HandleWorkerReady);
        Receive<WorkerRemoved>(HandleWorkerRemoved);
        Receive<QueryRuleSetListWithStats>(_ => HandleQueryListWithStats());
        Receive<StatsLoaded>(msg => Sender.Tell(BuildListWithStatsResult(msg.Summaries, msg.Stats)));
        Receive<StatsLoadFailed>(HandleStatsLoadFailed);
    }

    protected override void PreStart()
    {
        var current = _store.Scan();

        foreach (var (id, paths) in current)
        {
            _ruleSetRegion.Tell(new RuleSetWorker.LoadRuleSet(id, paths.CommunityPath, paths.LocalPath));
        }

        _state.Apply(new KnownRuleSetsUpdate(new Dictionary<string, RuleSetPaths>(current, StringComparer.Ordinal)));
        _log.Info("Initial scan: discovered {Count} rulesets", current.Count);
        Telemetry.Scans.Up();

        SetupWatchers();
    }

    private void HandleScan()
    {
        var current = _store.Scan();

        foreach (var (id, paths) in current)
        {
            _ruleSetRegion.Tell(new RuleSetWorker.LoadRuleSet(id, paths.CommunityPath, paths.LocalPath));
        }

        _state.Apply(new KnownRuleSetsUpdate(new Dictionary<string, RuleSetPaths>(current, StringComparer.Ordinal)));
        Telemetry.Scans.Up();
        _log.Info("Re-scan: discovered {Count} rulesets", current.Count);
    }

    private void HandleFileChanged(FileChanged msg)
    {
        _state.AddPendingId(msg.RuleSetId);
        ScheduleFlushIfNeeded();
    }

    private void HandleFullRescanRequested()
    {
        _state.RequestFullRescan();
        ScheduleFlushIfNeeded();
    }

    private void ScheduleFlushIfNeeded()
    {
        if (Timers.IsTimerActive("flush"))
        {
            return;
        }

        Timers.StartSingleTimer("flush", new FlushChanges(), _debounceWindow);
    }

    private void HandleFlush()
    {
        if (_state.FullRescanRequested)
        {
            HandleFullRescan();
            return;
        }

        HandleTargetedFlush();
    }

    private void HandleFullRescan()
    {
        var current = _store.Scan();
        var shardRegion = Context.GetActor<IRuleSetRegion>();
        var added = 0;
        var updated = 0;
        var removed = 0;

        foreach (var (id, paths) in current)
        {
            if (!_state.KnownRuleSets.TryGetValue(id, out var known))
            {
                shardRegion.Tell(new RuleSetWorker.LoadRuleSet(id, paths.CommunityPath, paths.LocalPath));
                added++;
            }
            else if (known != paths)
            {
                shardRegion.Tell(new RuleSetWorker.LoadRuleSet(id, paths.CommunityPath, paths.LocalPath));
                updated++;
            }
        }

        foreach (var id in _state.KnownRuleSets.Keys)
        {
            if (!current.ContainsKey(id))
            {
                shardRegion.Tell(new RuleSetWorker.RemoveRuleSet(id));
                removed++;
            }
        }

        _state.Apply(new KnownRuleSetsUpdate(new Dictionary<string, RuleSetPaths>(current, StringComparer.Ordinal)));
        _state.ClearPending();

        Telemetry.Scans.Up();

        if (added > 0 || updated > 0 || removed > 0)
        {
            _log.Info("Full rescan: added={Added}, updated={Updated}, removed={Removed}", added, updated, removed);
        }
    }

    private void HandleTargetedFlush()
    {
        var added = 0;
        var updated = 0;
        var removed = 0;
        var knownRuleSets = _state.KnownRuleSets;

        foreach (var id in _state.PendingIds)
        {
            var current = _store.CheckPaths(id);
            var hasFiles = current.CommunityPath is not null || current.LocalPath is not null;

            if (!knownRuleSets.TryGetValue(id, out var known))
            {
                if (hasFiles)
                {
                    _ruleSetRegion.Tell(new RuleSetWorker.LoadRuleSet(id, current.CommunityPath, current.LocalPath));
                    knownRuleSets[id] = current;
                    added++;
                }
            }
            else if (!hasFiles)
            {
                _ruleSetRegion.Tell(new RuleSetWorker.RemoveRuleSet(id));
                knownRuleSets.Remove(id);
                removed++;
            }
            else if (known != current)
            {
                _ruleSetRegion.Tell(new RuleSetWorker.LoadRuleSet(id, current.CommunityPath, current.LocalPath));
                knownRuleSets[id] = current;
                updated++;
            }
        }

        _state.ClearPending();

        if (added > 0 || updated > 0 || removed > 0)
        {
            _log.Info("Targeted flush: added={Added}, updated={Updated}, removed={Removed}", added, updated, removed);
        }
    }

    private void HandleQueryDetail(QueryRuleSetDetail msg)
    {
        _ruleSetRegion.Forward(msg);
    }

    private void HandleQuerySummaries()
    {
        var entries = _state.Summaries.Select(kv =>
            new RuleSetSummaryEntry(kv.Key, kv.Value.RuleCount, kv.Value.SourceType)).ToArray();
        Sender.Tell(new RuleSetSummaryResult(entries));
    }

    private void HandleWorkerReady(WorkerReady msg)
    {
        _state.Summaries[msg.RuleSetId] = new WorkerSummary(msg.RuleCount, msg.SourceType);
        Telemetry.Active.Record(_state.Summaries.Count);
    }

    private void HandleWorkerRemoved(WorkerRemoved msg)
    {
        _state.Apply(msg);
        Telemetry.Active.Record(_state.Summaries.Count);
    }

    private void HandleQueryListWithStats()
    {
        if (_state.Summaries.Count == 0)
        {
            Sender.Tell(new RuleSetListWithStatsResult([]));
            return;
        }

        var historyRegion = Context.GetActor<IHistoryRegion>();
        var summaries = new Dictionary<string, WorkerSummary>(_state.Summaries, StringComparer.Ordinal);

        Source.From(summaries.Keys)
            .Select(id => new QueryScoringStats(id))
            .Ask<ScoringStatsQueryResult>(historyRegion, _statsTimeout, 4)
            .ResumeOnError(_log)
            .RunWith(Sink.Seq<ScoringStatsQueryResult>(), _materializer)
            .PipeTo(Self, Sender,
                success: items => new StatsLoaded(summaries, items),
                failure: ex => new StatsLoadFailed(summaries, ex));
    }

    private void HandleStatsLoadFailed(StatsLoadFailed msg)
    {
        _log.Warning(msg.Cause, "Loading scoring stats for the ruleset list failed, replying without stats");
        Sender.Tell(BuildListWithStatsResult(msg.Summaries, []));
    }

    private static RuleSetListWithStatsResult BuildListWithStatsResult(
        Dictionary<string, WorkerSummary> summaries,
        IImmutableList<ScoringStatsQueryResult> stats)
    {
        var statsMap = stats.ToDictionary(s => s.RuleSetId, s => s.Stats);

        var entries = summaries.Select(kv =>
        {
            statsMap.TryGetValue(kv.Key, out var s);
            return new RuleSetListWithStatsEntry(
                kv.Key, kv.Value.RuleCount, kv.Value.SourceType,
                s?.LastRun, s?.MatchRate);
        }).ToArray();

        return new RuleSetListWithStatsResult(entries);
    }

    private void SetupWatchers()
    {
        _communityWatcher = SetupWatcher(_dataPaths.CommunityRuleSets);
        _localWatcher = SetupWatcher(_dataPaths.LocalRuleSets);
    }

    private IFileSystemWatcher SetupWatcher(string directory)
    {
        var self = Self;
        var watcher = _dataFiles.Watch(directory, "*.json");

        watcher.Created += (_, e) =>
        {
            Telemetry.FileEvents.Up(new KeyValuePair<string, object?>("type", "created"));
            self.Tell(new FileChanged(Path.GetFileNameWithoutExtension(e.FullPath)));
        };
        watcher.Changed += (_, e) =>
        {
            Telemetry.FileEvents.Up(new KeyValuePair<string, object?>("type", "changed"));
            self.Tell(new FileChanged(Path.GetFileNameWithoutExtension(e.FullPath)));
        };
        watcher.Deleted += (_, e) =>
        {
            Telemetry.FileEvents.Up(new KeyValuePair<string, object?>("type", "deleted"));
            self.Tell(new FileChanged(Path.GetFileNameWithoutExtension(e.FullPath)));
        };
        watcher.Renamed += (_, e) =>
        {
            Telemetry.FileEvents.Up(new KeyValuePair<string, object?>("type", "renamed"));
            self.Tell(new FileChanged(Path.GetFileNameWithoutExtension(e.OldFullPath)));
            self.Tell(new FileChanged(Path.GetFileNameWithoutExtension(e.FullPath)));
        };
        watcher.Error += (_, _) =>
        {
            Telemetry.FileEvents.Up(new KeyValuePair<string, object?>("type", "error"));
            self.Tell(new FullRescanRequested());
        };

        return watcher;
    }

    protected override void PostStop()
    {
        _communityWatcher?.Dispose();
        _localWatcher?.Dispose();
    }
}

internal sealed record WorkerSummary(int RuleCount, string SourceType);
