using Akka.Actor;
using Akka.Event;
using Akka.Persistence;
using FunkArr.Core.Actors;
using FunkArr.Core.Configuration;
using FunkArr.Messages.History;
using FunkArr.Persistence.Events.ScoringHistory;
using Microsoft.Extensions.Options;
using Terp.Akka;
using Terp.Diagnostics;

namespace FunkArr.History;

public sealed class HistoryWorker : ReceivePersistentActor
{
    private readonly ILoggingAdapter _log = Context.GetLogger();
    private readonly IActorRef _statsCollector = Context.GetActor<IStatsCollector>();
    private readonly IOptionsMonitor<ScoringHistoryOptions> _optionsMonitor;
    private readonly TimeProvider _timeProvider;
    private HistoryState _state = HistoryState.Empty;

    public override string PersistenceId => $"history-{field}";

    public HistoryWorker(string nttId, IOptionsMonitor<ScoringHistoryOptions> optionsMonitor, TimeProvider timeProvider)
    {
        PersistenceId = nttId;
        _optionsMonitor = optionsMonitor;
        _timeProvider = timeProvider;

        Recover<SnapshotOffer>(offer =>
        {
            if (offer.Snapshot is PersistedHistoryState persisted)
            {
                _state = HistoryState.FromPersistence(persisted);
            }
        });

        Recover<ScoringHistoryRecorded>(evt =>
        {
            _state.Apply(evt);
        });

        Command<RecordHistory>(cmd =>
        {
            var evt = cmd.ToPersistence();
            Persist(evt, _ =>
            {
                var opts = _optionsMonitor.CurrentValue;
                _state.Apply(evt);
                var beforeCount = _state.Snapshots.Count;
                _state.Trim(opts.MaxSnapshots, opts.MaxAgeDays, _timeProvider.GetUtcNow());
                var trimCount = beforeCount - _state.Snapshots.Count;

                if (trimCount > 0)
                {
                    Telemetry.Trimmed.Add(trimCount);
                }

                if (LastSequenceNr % opts.SnapshotInterval == 0)
                {
                    SaveSnapshot(_state.GetPersistenceState());
                }

                Telemetry.Recordings.Up();
                _statsCollector.Tell(new UpdateStats(nttId, _state.Stats));
            });
        });

        Command<QueryScoringHistory>(query =>
        {
            Telemetry.Queries.Up(new KeyValuePair<string, object?>("type", "history"));
            Sender.Tell(_state.QueryHistory(query));
        });
        Command<QueryScoringDetail>(query =>
        {
            Telemetry.Queries.Up(new KeyValuePair<string, object?>("type", "detail"));
            Sender.Tell(_state.QueryDetail(query));
        });
        Command<QueryScoringStats>(query =>
        {
            Telemetry.Queries.Up(new KeyValuePair<string, object?>("type", "stats"));
            Sender.Tell(new ScoringStatsQueryResult(nttId, _state.Stats));
        });
        Command<SaveSnapshotSuccess>(e =>
        {
            _log.Debug("Snapshot saved at sequence {SequenceNr}, cleaning journal", e.Metadata.SequenceNr);
            DeleteMessages(e.Metadata.SequenceNr);
            DeleteSnapshots(new SnapshotSelectionCriteria(e.Metadata.SequenceNr - 1));
        });
        Command<SaveSnapshotFailure>(f => _log.Warning(f.Cause, "Snapshot save failed at sequence {SequenceNr}", f.Metadata.SequenceNr));
        Command<DeleteMessagesSuccess>(e => _log.Debug("Journal cleaned up to sequence {SequenceNr}", e.ToSequenceNr));
        Command<DeleteMessagesFailure>(e => _log.Warning(e.Cause, "Journal cleanup failed up to sequence {SequenceNr}", e.ToSequenceNr));
        Command<DeleteSnapshotsSuccess>(e => _log.Debug("Old snapshots cleaned up to sequence {SequenceNr}", e.Criteria.MaxSequenceNr));
        Command<DeleteSnapshotsFailure>(e => _log.Warning(e.Cause, "Snapshot cleanup failed"));
    }

    protected override void OnReplaySuccess()
    {
        var opts = _optionsMonitor.CurrentValue;
        _state.Trim(opts.MaxSnapshots, opts.MaxAgeDays, _timeProvider.GetUtcNow());
    }
}
