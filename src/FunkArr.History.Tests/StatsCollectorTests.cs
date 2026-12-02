using Akka.Actor;
using Akka.Hosting;
using Akka.TestKit;
using Akka.TestKit.Xunit;
using FunkArr.Core.Actors;
using FunkArr.Messages.History;
using FunkArr.Messages.RuleSet;
using FunkArr.Messages.Shared;

namespace FunkArr.History.Tests;

public sealed class StatsCollectorTests : TestKit
{
    private static readonly DateTimeOffset _lastRun = new(2026, 1, 15, 12, 0, 0, TimeSpan.Zero);

    private readonly TestProbe _historyRegionProbe;
    private readonly TestProbe _ruleSetResolverProbe;

    public StatsCollectorTests()
    {
        _historyRegionProbe = CreateTestProbe();
        _ruleSetResolverProbe = CreateTestProbe();
        var registry = ActorRegistry.For(Sys);
        registry.Register<IHistoryRegion>(_historyRegionProbe);
        registry.Register<IRuleSetResolver>(_ruleSetResolverProbe);
    }

    private IActorRef CreateCollector()
    {
        var actor = Sys.ActorOf(Props.Create<StatsCollector>());
        HandlePreStartBackfill();
        return actor;
    }

    private void HandlePreStartBackfill()
    {
        _ruleSetResolverProbe.ExpectMsg<QueryRegisteredRuleSets>();
        _ruleSetResolverProbe.Reply(new RegisteredRuleSetsResult([]));
    }

    [Fact]
    public void UpdateStats_ThenQueryAllStats_ReturnsUpdatedStats()
    {
        var collector = CreateCollector();
        var stats = new ScoringStatsResult(_lastRun, 0.5, 0.3, 10);

        collector.Tell(new UpdateStats("rs-1", stats));
        collector.Tell(new QueryAllStats(), TestActor);

        var result = ExpectMsg<AllStatsResult>(cancellationToken: TestContext.Current.CancellationToken);
        Assert.Single(result.Entries);
        Assert.Equal(stats, result.Entries["rs-1"]);
    }

    [Fact]
    public void RemoveStats_RemovesEntry()
    {
        var collector = CreateCollector();
        var stats = new ScoringStatsResult(_lastRun, 0.5, 0.3, 10);

        collector.Tell(new UpdateStats("rs-1", stats));
        collector.Tell(new RemoveStats("rs-1"));
        collector.Tell(new QueryAllStats(), TestActor);

        var result = ExpectMsg<AllStatsResult>(cancellationToken: TestContext.Current.CancellationToken);
        Assert.Empty(result.Entries);
    }

    [Fact]
    public void QueryAllStats_EmptyState_ReturnsEmptyEntries()
    {
        var collector = CreateCollector();

        collector.Tell(new QueryAllStats(), TestActor);

        var result = ExpectMsg<AllStatsResult>(cancellationToken: TestContext.Current.CancellationToken);
        Assert.Empty(result.Entries);
    }

    [Fact]
    public void UpdateStats_MultipleRuleSets_AllReturned()
    {
        var collector = CreateCollector();
        var stats1 = new ScoringStatsResult(_lastRun, 0.3, 0.2, 5);
        var stats2 = new ScoringStatsResult(_lastRun, 0.7, 0.5, 15);

        collector.Tell(new UpdateStats("rs-1", stats1));
        collector.Tell(new UpdateStats("rs-2", stats2));
        collector.Tell(new QueryAllStats(), TestActor);

        var result = ExpectMsg<AllStatsResult>(cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(2, result.Entries.Count);
        Assert.Equal(0.3, result.Entries["rs-1"].MatchRate);
        Assert.Equal(0.7, result.Entries["rs-2"].MatchRate);
    }

    [Fact]
    public void UpdateStats_SameRuleSet_Replaces()
    {
        var collector = CreateCollector();
        var first = new ScoringStatsResult(_lastRun, 0.3, 0.2, 5);
        var second = new ScoringStatsResult(_lastRun, 0.9, 0.8, 20);

        collector.Tell(new UpdateStats("rs-1", first));
        collector.Tell(new UpdateStats("rs-1", second));
        collector.Tell(new QueryAllStats(), TestActor);

        var result = ExpectMsg<AllStatsResult>(cancellationToken: TestContext.Current.CancellationToken);
        Assert.Single(result.Entries);
        Assert.Equal(0.9, result.Entries["rs-1"].MatchRate);
    }

    [Fact]
    public void Backfill_OnPreStart_QueriesRegisteredRuleSets()
    {
        var actor = Sys.ActorOf(Props.Create<StatsCollector>());

        _ruleSetResolverProbe.ExpectMsg<QueryRegisteredRuleSets>(cancellationToken: TestContext.Current.CancellationToken);

        _ruleSetResolverProbe.Reply(new RegisteredRuleSetsResult([
            new RegisteredRuleSetEntry("rs-1", "Test Topic", [], new ExternalIds(null, null, null), null, null)
        ]));

        var historyQuery = _historyRegionProbe.ExpectMsg<QueryScoringStats>(cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal("rs-1", historyQuery.HistoryId);

        _historyRegionProbe.Reply(new ScoringStatsQueryResult("rs-1", new ScoringStatsResult(_lastRun, 0.6, 0.4, 8)));

        AwaitCondition(() =>
        {
            actor.Tell(new QueryAllStats(), TestActor);
            var r = ExpectMsg<AllStatsResult>();
            return r.Entries.Count == 1;
        }, TimeSpan.FromSeconds(3), TestContext.Current.CancellationToken);

        actor.Tell(new QueryAllStats(), TestActor);
        var result = ExpectMsg<AllStatsResult>(cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(0.6, result.Entries["rs-1"].MatchRate);
    }
}
