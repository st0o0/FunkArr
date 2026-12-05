using FunkArr.Messages.Scoring;
using FunkArr.Messages.Scoring.History;

namespace FunkArr.Scoring.Tests;

public sealed class ScoringEngineFilterTests
{
    private static readonly ScoreCandidate _candidate = new(
        "Tatort: Die Goldene Zeit", "Krimi", "ARD", 5400, 720, "Ein Fall in Köln", 1700000000);

    private static readonly IdentificationSpec _acceptAll = new(
        IdentificationStrategy.TitleIncludes,
        TitleParts: [new TitlePart(TitlePartType.Static, Value: "")]);

    private static FilterNode Cond(FilterField field, FilterOp op, string value) =>
        new FilterNode.ConditionNode(new FilterCondition(field, op, value));

    private static FilterNode Pass() => Cond(FilterField.Channel, FilterOp.Eq, "ARD");

    private static FilterNode Fail() => Cond(FilterField.Channel, FilterOp.Eq, "ZDF");

    private static RuleTrace Run(FilterSpec? filters, ScoreCandidate? candidate = null)
    {
        var config = new MatchingConfig("rs", 0.5f, [new MatchingRule("r1", 0, null, filters, _acceptAll)]);
        var (_, traces) = ScoringEngine.Score(config, [candidate ?? _candidate]);
        return Assert.Single(Assert.Single(traces).RuleTraces);
    }

    [Theory]
    [InlineData(FilterField.Title, FilterOp.Eq, "tatort: die goldene zeit", true, "Tatort: Die Goldene Zeit")]
    [InlineData(FilterField.Title, FilterOp.Eq, "Tatort", false, "Tatort: Die Goldene Zeit")]
    [InlineData(FilterField.Topic, FilterOp.Eq, "KRIMI", true, "Krimi")]
    [InlineData(FilterField.Channel, FilterOp.Eq, "ard", true, "ARD")]
    [InlineData(FilterField.Channel, FilterOp.Eq, "ZDF", false, "ARD")]
    [InlineData(FilterField.Title, FilterOp.Contains, "goldene", true, "Tatort: Die Goldene Zeit")]
    [InlineData(FilterField.Title, FilterOp.Contains, "silberne", false, "Tatort: Die Goldene Zeit")]
    [InlineData(FilterField.Title, FilterOp.NotContains, "silberne", true, "Tatort: Die Goldene Zeit")]
    [InlineData(FilterField.Title, FilterOp.NotContains, "GOLDENE", false, "Tatort: Die Goldene Zeit")]
    [InlineData(FilterField.Description, FilterOp.Contains, "köln", true, "Ein Fall in Köln")]
    [InlineData(FilterField.Description, FilterOp.Contains, "berlin", false, "Ein Fall in Köln")]
    [InlineData(FilterField.Duration, FilterOp.Eq, "90", true, "90")]
    [InlineData(FilterField.Duration, FilterOp.Eq, "91", false, "90")]
    [InlineData(FilterField.Duration, FilterOp.GreaterThan, "89", true, "90")]
    [InlineData(FilterField.Duration, FilterOp.GreaterThan, "90", false, "90")]
    [InlineData(FilterField.Duration, FilterOp.GreaterThan, "100", false, "90")]
    [InlineData(FilterField.Duration, FilterOp.GreaterThan, "9", true, "90")]
    [InlineData(FilterField.Duration, FilterOp.LessThan, "91", true, "90")]
    [InlineData(FilterField.Duration, FilterOp.LessThan, "90", false, "90")]
    [InlineData(FilterField.Duration, FilterOp.LessThan, "100", true, "90")]
    [InlineData(FilterField.Duration, FilterOp.LessThan, "9", false, "90")]
    [InlineData(FilterField.Duration, FilterOp.GreaterThan, "abc", false, "90")]
    [InlineData(FilterField.Duration, FilterOp.LessThan, "abc", true, "90")]
    [InlineData(FilterField.Timestamp, FilterOp.Eq, "1700000000", true, "1700000000")]
    [InlineData(FilterField.Timestamp, FilterOp.GreaterThan, "1699999999", true, "1700000000")]
    [InlineData(FilterField.Timestamp, FilterOp.GreaterThan, "1700000000", false, "1700000000")]
    [InlineData(FilterField.Timestamp, FilterOp.LessThan, "1700000001", true, "1700000000")]
    [InlineData(FilterField.Timestamp, FilterOp.LessThan, "1700000000", false, "1700000000")]
    [InlineData(FilterField.Title, FilterOp.GreaterThan, "abc", true, "Tatort: Die Goldene Zeit")]
    [InlineData(FilterField.Title, FilterOp.GreaterThan, "ZZZ", false, "Tatort: Die Goldene Zeit")]
    [InlineData(FilterField.Title, FilterOp.GreaterThan, "tatort: die goldene zeit", false, "Tatort: Die Goldene Zeit")]
    [InlineData(FilterField.Title, FilterOp.LessThan, "zzz", true, "Tatort: Die Goldene Zeit")]
    [InlineData(FilterField.Title, FilterOp.LessThan, "abc", false, "Tatort: Die Goldene Zeit")]
    [InlineData(FilterField.Title, FilterOp.LessThan, "tatort: die goldene zeit", false, "Tatort: Die Goldene Zeit")]
    [InlineData(FilterField.Title, FilterOp.Regex, "^Tatort", true, "Tatort: Die Goldene Zeit")]
    [InlineData(FilterField.Title, FilterOp.Regex, "^tatort", false, "Tatort: Die Goldene Zeit")]
    [InlineData(FilterField.Title, FilterOp.Regex, "^Die", false, "Tatort: Die Goldene Zeit")]
    [InlineData(FilterField.Title, FilterOp.Unknown, "Tatort", false, "Tatort: Die Goldene Zeit")]
    [InlineData(FilterField.Unknown, FilterOp.Eq, "x", false, null)]
    public void Condition_evaluates_and_traces_exact_values(
        FilterField field, FilterOp op, string value, bool passed, string? actual)
    {
        var rule = Run(new FilterSpec([Cond(field, op, value)]));

        var group = Assert.IsType<FilterGroupTrace>(rule.FilterTrace);
        Assert.Equal(passed ? RuleOutcome.Matched : RuleOutcome.FilterFailed, rule.Outcome);
        Assert.Equal(FilterGroupOp.All, group.Operator);
        Assert.Equal(new FilterNodeTrace(field, op, value, actual, passed, false, null), Assert.Single(group.Nodes));
        Assert.Equal(passed, group.Passed);
    }

    [Fact]
    public void Condition_on_null_description_fails_with_null_actual_value()
    {
        var candidate = _candidate with { Description = null };

        var rule = Run(new FilterSpec([Cond(FilterField.Description, FilterOp.NotContains, "x")]), candidate);

        Assert.Equal(RuleOutcome.FilterFailed, rule.Outcome);
        var node = Assert.Single(rule.FilterTrace!.Nodes);
        Assert.Equal(new FilterNodeTrace(
            FilterField.Description, FilterOp.NotContains, "x", null, false, false, null), node);
    }

    [Fact]
    public void Null_filters_pass_without_trace()
    {
        var rule = Run(null);

        Assert.Equal(RuleOutcome.Matched, rule.Outcome);
        Assert.Null(rule.FilterTrace);
    }

    [Fact]
    public void Empty_filter_groups_pass_without_trace()
    {
        var rule = Run(new FilterSpec([], [], []));

        Assert.Equal(RuleOutcome.Matched, rule.Outcome);
        Assert.Null(rule.FilterTrace);
    }

    [Fact]
    public void Empty_all_group_is_ignored_next_to_other_group()
    {
        var rule = Run(new FilterSpec([], [Pass()]));

        Assert.Equal(RuleOutcome.Matched, rule.Outcome);
        Assert.Equal(FilterGroupOp.Any, rule.FilterTrace!.Operator);
        Assert.Single(rule.FilterTrace.Nodes);
    }

    [Fact]
    public void Empty_any_group_is_ignored_next_to_other_group()
    {
        var rule = Run(new FilterSpec([Pass()], []));

        Assert.Equal(RuleOutcome.Matched, rule.Outcome);
        Assert.Equal(FilterGroupOp.All, rule.FilterTrace!.Operator);
        Assert.Single(rule.FilterTrace.Nodes);
    }

    [Fact]
    public void Empty_not_group_is_ignored_next_to_other_group()
    {
        var rule = Run(new FilterSpec([Pass()], null, []));

        Assert.Equal(RuleOutcome.Matched, rule.Outcome);
        Assert.Equal(FilterGroupOp.All, rule.FilterTrace!.Operator);
        Assert.Single(rule.FilterTrace.Nodes);
    }

    [Fact]
    public void Single_any_group_trace_keeps_its_operator()
    {
        var rule = Run(new FilterSpec(null, [Fail(), Pass()]));

        Assert.Equal(RuleOutcome.Matched, rule.Outcome);
        Assert.Equal(FilterGroupOp.Any, rule.FilterTrace!.Operator);
        Assert.True(rule.FilterTrace.Passed);
        Assert.Equal(2, rule.FilterTrace.Nodes.Length);
    }

    [Fact]
    public void Single_not_group_trace_keeps_its_operator_and_fails_on_match()
    {
        var rule = Run(new FilterSpec(null, null, [Pass()]));

        Assert.Equal(RuleOutcome.FilterFailed, rule.Outcome);
        Assert.Equal(FilterGroupOp.Not, rule.FilterTrace!.Operator);
        Assert.False(rule.FilterTrace.Passed);
    }

    [Fact]
    public void Not_group_passes_when_no_node_matches()
    {
        var rule = Run(new FilterSpec(null, null, [Fail(), Cond(FilterField.Topic, FilterOp.Eq, "Serie")]));

        Assert.Equal(RuleOutcome.Matched, rule.Outcome);
        Assert.True(rule.FilterTrace!.Passed);
        Assert.All(rule.FilterTrace.Nodes, n => Assert.False(n.Skipped));
        Assert.All(rule.FilterTrace.Nodes, n => Assert.False(n.Passed));
    }

    [Fact]
    public void Not_group_skips_remaining_nodes_after_first_match()
    {
        var rule = Run(new FilterSpec(null, null,
        [
            Pass(),
            Cond(FilterField.Topic, FilterOp.Eq, "Krimi"),
            new FilterNode.GroupNode(new FilterSpec([Pass()]))
        ]));

        Assert.Equal(RuleOutcome.FilterFailed, rule.Outcome);
        Assert.Equal(
        [
            new FilterNodeTrace(FilterField.Channel, FilterOp.Eq, "ARD", "ARD", true, false, null),
            new FilterNodeTrace(FilterField.Topic, FilterOp.Eq, "Krimi", null, false, true, null),
            new FilterNodeTrace(null, null, null, null, false, true, null)
        ], rule.FilterTrace!.Nodes);
    }

    [Fact]
    public void All_group_skips_remaining_nodes_with_condition_details_after_failure()
    {
        var rule = Run(new FilterSpec(
        [
            Fail(),
            Cond(FilterField.Topic, FilterOp.Contains, "Kri"),
            new FilterNode.GroupNode(new FilterSpec([Pass()]))
        ]));

        Assert.Equal(RuleOutcome.FilterFailed, rule.Outcome);
        Assert.False(rule.FilterTrace!.Passed);
        Assert.Equal(
        [
            new FilterNodeTrace(FilterField.Channel, FilterOp.Eq, "ZDF", "ARD", false, false, null),
            new FilterNodeTrace(FilterField.Topic, FilterOp.Contains, "Kri", null, false, true, null),
            new FilterNodeTrace(null, null, null, null, false, true, null)
        ], rule.FilterTrace.Nodes);
    }

    [Fact]
    public void Any_group_skips_remaining_nodes_with_details_after_success()
    {
        var rule = Run(new FilterSpec(null,
        [
            Fail(),
            Pass(),
            Cond(FilterField.Topic, FilterOp.Eq, "Krimi"),
            new FilterNode.GroupNode(new FilterSpec([Pass()]))
        ]));

        Assert.Equal(RuleOutcome.Matched, rule.Outcome);
        Assert.Equal(
        [
            new FilterNodeTrace(FilterField.Channel, FilterOp.Eq, "ZDF", "ARD", false, false, null),
            new FilterNodeTrace(FilterField.Channel, FilterOp.Eq, "ARD", "ARD", true, false, null),
            new FilterNodeTrace(FilterField.Topic, FilterOp.Eq, "Krimi", null, false, true, null),
            new FilterNodeTrace(null, null, null, null, false, true, null)
        ], rule.FilterTrace!.Nodes);
    }

    [Fact]
    public void Any_group_fails_when_no_node_matches()
    {
        var rule = Run(new FilterSpec(null, [Fail(), Cond(FilterField.Topic, FilterOp.Eq, "Serie")]));

        Assert.Equal(RuleOutcome.FilterFailed, rule.Outcome);
        Assert.False(rule.FilterTrace!.Passed);
        Assert.All(rule.FilterTrace.Nodes, n => Assert.False(n.Skipped));
    }

    [Fact]
    public void Nested_group_node_traces_inner_group()
    {
        var inner = new FilterSpec(null, [Fail(), Pass()]);

        var rule = Run(new FilterSpec([new FilterNode.GroupNode(inner)]));

        Assert.Equal(RuleOutcome.Matched, rule.Outcome);
        var node = Assert.Single(rule.FilterTrace!.Nodes);
        Assert.Equal(FilterGroupOp.Any, node.Group!.Operator);
        Assert.Equal(
        [
            new FilterNodeTrace(FilterField.Channel, FilterOp.Eq, "ZDF", "ARD", false, false, null),
            new FilterNodeTrace(FilterField.Channel, FilterOp.Eq, "ARD", "ARD", true, false, null)
        ], node.Group.Nodes);
        Assert.True(node.Passed);
        Assert.False(node.Skipped);
        Assert.Null(node.Field);
    }

    [Fact]
    public void Nested_group_node_with_failing_inner_group_fails_outer_all()
    {
        var rule = Run(new FilterSpec([new FilterNode.GroupNode(new FilterSpec([Fail()]))]));

        Assert.Equal(RuleOutcome.FilterFailed, rule.Outcome);
        var node = Assert.Single(rule.FilterTrace!.Nodes);
        Assert.False(node.Passed);
        Assert.False(node.Skipped);
        Assert.Equal(FilterGroupOp.All, node.Group!.Operator);
    }

    [Fact]
    public void Nested_group_node_with_empty_spec_passes_without_inner_trace()
    {
        var rule = Run(new FilterSpec([new FilterNode.GroupNode(new FilterSpec())]));

        Assert.Equal(RuleOutcome.Matched, rule.Outcome);
        var node = Assert.Single(rule.FilterTrace!.Nodes);
        Assert.True(node.Passed);
        Assert.Null(node.Group);
    }

    [Theory]
    [InlineData(true, true, true, true)]
    [InlineData(false, true, true, false)]
    [InlineData(true, false, true, false)]
    [InlineData(true, true, false, false)]
    public void Combined_groups_all_must_pass(bool allPasses, bool anyPasses, bool notPasses, bool expected)
    {
        var spec = new FilterSpec(
            [allPasses ? Pass() : Fail()],
            [anyPasses ? Pass() : Fail()],
            [notPasses ? Fail() : Pass()]);

        var rule = Run(spec);

        Assert.Equal(expected ? RuleOutcome.Matched : RuleOutcome.FilterFailed, rule.Outcome);
        var trace = rule.FilterTrace!;
        Assert.Equal(FilterGroupOp.All, trace.Operator);
        Assert.Equal(expected, trace.Passed);
        Assert.Equal(3, trace.Nodes.Length);
        Assert.Equal(allPasses, trace.Nodes[0].Passed);
        Assert.Equal(FilterGroupOp.All, trace.Nodes[0].Group!.Operator);
        Assert.Equal(anyPasses, trace.Nodes[1].Passed);
        Assert.Equal(FilterGroupOp.Any, trace.Nodes[1].Group!.Operator);
        Assert.Equal(notPasses, trace.Nodes[2].Passed);
        Assert.Equal(FilterGroupOp.Not, trace.Nodes[2].Group!.Operator);
        Assert.All(trace.Nodes, n => Assert.Null(n.Field));
        Assert.All(trace.Nodes, n => Assert.False(n.Skipped));
    }

    [Fact]
    public void Failed_filter_records_unattempted_identification()
    {
        var rule = Run(new FilterSpec([Fail()]));

        Assert.Equal("r1", rule.RuleId);
        Assert.Equal(RuleOutcome.FilterFailed, rule.Outcome);
        Assert.Equal(new IdentificationTrace(null, false, null), rule.IdentificationTrace);
    }

    [Fact]
    public void Rules_are_tried_in_priority_order_until_first_match()
    {
        static MatchingRule Rule(string id, int priority, FilterSpec? filter, IdentificationSpec spec) =>
            new(id, priority, null, filter, spec);

        var config = new MatchingConfig("rs", 0.5f,
        [
            Rule("never", 9, null, _acceptAll),
            Rule("matches", 3, null, _acceptAll),
            Rule("id-fails", 2, null, new IdentificationSpec(IdentificationStrategy.AirdateExtraction)),
            Rule("filter-fails", 1, new FilterSpec([Fail()]), _acceptAll)
        ]);

        var (scored, traces) = ScoringEngine.Score(config, [_candidate]);

        var trace = Assert.Single(traces);
        Assert.Equal("matches", trace.MatchedRuleId);
        Assert.Equal(
            [RuleOutcome.FilterFailed, RuleOutcome.IdentificationFailed, RuleOutcome.Matched],
            trace.RuleTraces.Select(r => r.Outcome));
        Assert.Equal(["filter-fails", "id-fails", "matches"], trace.RuleTraces.Select(r => r.RuleId));
        Assert.Equal([1, 2, 3], trace.RuleTraces.Select(r => r.Priority));
        Assert.Equal(
            new IdentificationTrace(IdentificationStrategy.AirdateExtraction, true,
                IdentificationFailureReason.NoDateFoundInTitle),
            trace.RuleTraces[1].IdentificationTrace);
        Assert.Equal(
            new IdentificationTrace(IdentificationStrategy.TitleIncludes, true, null),
            trace.RuleTraces[2].IdentificationTrace);
        Assert.True(Assert.Single(scored).Matched);
    }
}
