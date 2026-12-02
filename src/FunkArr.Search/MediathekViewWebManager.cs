using Akka.Actor;
using Akka.Event;
using Akka.Streams;
using Akka.Streams.Dsl;
using FunkArr.Messages.Mediathek;
using FunkArr.Search.Client;
using Terp.Akka;
using Terp.Diagnostics;

namespace FunkArr.Search;

public sealed class MediathekViewWebManager : ReceiveActor
{
    private readonly ILoggingAdapter _log = Context.GetLogger();
    private readonly MediathekViewWebManagerState _state = new();

    private sealed record StreamRequest(string Json, Guid RequestId);

    private abstract record StreamResponse(Guid RequestId);

    private sealed record StreamSuccess(MediathekQueryResult Result, Guid RequestId) : StreamResponse(RequestId);

    private sealed record StreamFailure(Exception Cause, Guid RequestId) : StreamResponse(RequestId);

    private sealed record StreamComplete
    {
        public static readonly StreamComplete Instance = new();
    }

    private sealed record OfferOutcome(Guid RequestId, IQueueOfferResult? Result, Exception? Error);

    public MediathekViewWebManager(MediathekClient client, int maxConcurrent = 3)
    {
        var materializer = Context.Materializer();
        var sourceRef = Source.Queue<StreamRequest>(64, OverflowStrategy.DropNew)
            .SelectAsyncUnordered(maxConcurrent, async tuple =>
            {
                try
                {
                    var result = await client.QueryAsync(tuple.Json);
                    return (StreamResponse)new StreamSuccess(result, tuple.RequestId);
                }
                catch (Exception ex)
                {
                    return new StreamFailure(ex, tuple.RequestId);
                }
            })
            .ResumeOnError(_log)
            .To(Sink.ActorRef<StreamResponse>(Self, StreamComplete.Instance, ex => new StreamFailure(ex, Guid.Empty)))
            .Run(materializer);

        Receive<QueryMediathek>(query =>
        {
            var requestId = Guid.NewGuid();
            _state.Pending[requestId] = Sender;
            sourceRef.OfferAsync(new StreamRequest(MediathekQueryBuilder.FromMessage(query).Build(), requestId))
                .PipeTo(Self,
                    success: result => new OfferOutcome(requestId, result, null),
                    failure: ex => new OfferOutcome(requestId, null, ex));
        });

        Receive<OfferOutcome>(msg =>
        {
            if (msg.Result is QueueOfferResult.Enqueued)
            {
                return;
            }

            if (!_state.Pending.Remove(msg.RequestId, out var sender))
            {
                return;
            }

            if (msg.Error is not null)
            {
                sender.Tell(new QueryMediathekError(msg.Error));
            }
            else
            {
                sender.Tell(new QueryMediathekQueueFull());
            }
        });

        Receive<StreamSuccess>(msg =>
        {
            if (_state.Pending.Remove(msg.RequestId, out var sender))
            {
                sender.Tell(new QueryMediathekCompleted(msg.Result.Items, msg.Result.Total, msg.Result.ListTimestamp));
            }
        });

        Receive<StreamFailure>(msg =>
        {
            Telemetry.MediathekErrors.Up();
            _log.Warning(msg.Cause, "MediathekViewWeb query {RequestId} failed", msg.RequestId);
            if (_state.Pending.Remove(msg.RequestId, out var sender))
            {
                sender.Tell(new QueryMediathekError(msg.Cause));
            }
        });

        Receive<StreamComplete>(_ =>
        {
            _log.Error("MediathekViewWeb stream completed unexpectedly, {PendingCount} requests orphaned", _state.Pending.Count);
            throw new InvalidOperationException(
                $"MediathekViewWeb stream completed unexpectedly, {_state.Pending.Count} requests orphaned");
        });
    }
}
