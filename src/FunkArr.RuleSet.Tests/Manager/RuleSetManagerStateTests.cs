using FunkArr.Messages.RuleSet;
using FunkArr.RuleSet.Manager;

namespace FunkArr.RuleSet.Tests.Manager;

public sealed class RuleSetManagerStateTests
{
    private static RuleSetPaths Paths(string name) => new($"/c/{name}.json", null, null, null);

    [Fact]
    public void New_state_is_empty()
    {
        var state = new RuleSetManagerState();

        Assert.Empty(state.KnownRuleSets);
        Assert.Empty(state.PendingIds);
        Assert.False(state.FullRescanRequested);
        Assert.Empty(state.Summaries);
    }

    [Fact]
    public void Apply_KnownRuleSetsUpdate_replaces_known_rulesets_with_the_given_dictionary()
    {
        var state = new RuleSetManagerState();
        state.KnownRuleSets["old"] = Paths("old");
        var update = new Dictionary<string, RuleSetPaths> { ["new"] = Paths("new") };

        state.Apply(new KnownRuleSetsUpdate(update));

        Assert.Same(update, state.KnownRuleSets);
        Assert.Equal(["new"], state.KnownRuleSets.Keys);
    }

    [Fact]
    public void Apply_WorkerRemoved_removes_known_ruleset_and_summary_only_for_that_id()
    {
        var state = new RuleSetManagerState();
        state.Apply(new KnownRuleSetsUpdate(new Dictionary<string, RuleSetPaths>
        {
            ["a"] = Paths("a"),
            ["b"] = Paths("b")
        }));
        state.Summaries["a"] = new WorkerSummary(1, "community");
        state.Summaries["b"] = new WorkerSummary(2, "local");

        state.Apply(new WorkerRemoved("a"));

        Assert.Equal(["b"], state.KnownRuleSets.Keys);
        Assert.Equal(["b"], state.Summaries.Keys);
        Assert.Equal(new WorkerSummary(2, "local"), state.Summaries["b"]);
    }

    [Fact]
    public void Apply_WorkerRemoved_for_unknown_id_changes_nothing()
    {
        var state = new RuleSetManagerState();
        state.Summaries["a"] = new WorkerSummary(1, "community");

        state.Apply(new WorkerRemoved("zzz"));

        Assert.Equal(["a"], state.Summaries.Keys);
    }

    [Fact]
    public void RequestFullRescan_sets_flag()
    {
        var state = new RuleSetManagerState();

        state.RequestFullRescan();

        Assert.True(state.FullRescanRequested);
    }

    [Fact]
    public void AddPendingId_collects_distinct_ids_case_sensitively()
    {
        var state = new RuleSetManagerState();

        state.AddPendingId("a");
        state.AddPendingId("a");
        state.AddPendingId("A");

        Assert.Equal(2, state.PendingIds.Count);
        Assert.Contains("a", state.PendingIds);
        Assert.Contains("A", state.PendingIds);
    }

    [Fact]
    public void ClearPending_clears_ids_and_rescan_flag_but_keeps_known_rulesets()
    {
        var state = new RuleSetManagerState();
        state.Apply(new KnownRuleSetsUpdate(new Dictionary<string, RuleSetPaths> { ["a"] = Paths("a") }));
        state.AddPendingId("a");
        state.RequestFullRescan();

        state.ClearPending();

        Assert.Empty(state.PendingIds);
        Assert.False(state.FullRescanRequested);
        Assert.Equal(["a"], state.KnownRuleSets.Keys);
    }
}
