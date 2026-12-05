using FunkArr.RuleSet.DiskModel;
using FunkArr.RuleSet.Manager;
using FunkArr.RuleSet.Worker;

namespace FunkArr.RuleSet.Tests.Worker;

public sealed class RuleSetWorkerStateTests
{
    private static readonly RuleSetPaths Paths = new(
        "/community/show.json", "/local/show.json",
        new DateTime(2024, 1, 2, 0, 0, 0, DateTimeKind.Utc), new DateTime(2024, 3, 4, 0, 0, 0, DateTimeKind.Utc));

    [Fact]
    public void New_state_has_no_ruleset_and_empty_paths()
    {
        var state = new RuleSetWorkerState();

        Assert.Null(state.Merged);
        Assert.Equal(new RuleSetPaths(null, null, null, null), state.Paths);
    }

    [Fact]
    public void Apply_stores_merged_ruleset_and_paths()
    {
        var state = new RuleSetWorkerState();
        var merged = new DiskRuleSet { Topic = "Show" };

        state.Apply(merged, Paths);

        Assert.Same(merged, state.Merged);
        Assert.Equal(Paths, state.Paths);
    }

    [Fact]
    public void Clear_drops_the_merged_ruleset()
    {
        var state = new RuleSetWorkerState();
        state.Apply(new DiskRuleSet { Topic = "Show" }, Paths);

        state.Clear();

        Assert.Null(state.Merged);
    }
}
