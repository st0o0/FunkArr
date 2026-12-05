using System.Diagnostics.Metrics;
using FunkArr.Messages.Scoring;

namespace FunkArr.Scoring.Tests;

[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class ScoringTelemetryCollection
{
    public const string Name = "ScoringTelemetry";
}

[Collection(ScoringTelemetryCollection.Name)]
public sealed class ScoringEngineTelemetryTests : IDisposable
{
    private const string PathologicalPattern = "(a+)+$";

    private readonly MeterListener _listener = new();
    private readonly List<(string Name, long Value, KeyValuePair<string, object?>[] Tags)> _counts = [];
    private readonly List<(string Name, double Value)> _doubles = [];

    public ScoringEngineTelemetryTests()
    {
        _listener.InstrumentPublished = (instrument, listener) =>
        {
            if (instrument.Meter.Name == "FunkArr.Scoring")
            {
                listener.EnableMeasurementEvents(instrument);
            }
        };
        _listener.SetMeasurementEventCallback<long>(
            (instrument, value, tags, _) => _counts.Add((instrument.Name, value, tags.ToArray())));
        _listener.SetMeasurementEventCallback<double>(
            (instrument, value, _, _) => _doubles.Add((instrument.Name, value)));
        _listener.Start();
    }

    public void Dispose() => _listener.Dispose();

    private static MatchingRule Rule(FilterSpec? filters, IdentificationSpec spec) =>
        new("r1", 0, null, filters, spec);

    private static IdentificationSpec Includes(params TitlePart[] parts) =>
        new(IdentificationStrategy.TitleIncludes, TitleParts: parts);

    private static ScoreCandidate Cand(string title) => new(title, "T", "ARD", 60, 720, null, 0);

    private long Sum(string name) => _counts.Where(c => c.Name == name).Sum(c => c.Value);

    [Fact]
    public void Score_records_run_accepted_rejected_and_duration()
    {
        var config = new MatchingConfig("telemetry-rs", 0.5f,
        [
            Rule(null, Includes(new TitlePart(TitlePartType.Static, Value: "Match")))
        ]);

        ScoringEngine.Score(config, [Cand("Match 1"), Cand("Other"), Cand("Other 2"), Cand("Match 2")]);

        Assert.Equal(1, Sum("funkarr.scoring.runs_total"));
        var accepted = Assert.Single(_counts, c => c.Name == "funkarr.scoring.accepted_total");
        var rejected = Assert.Single(_counts, c => c.Name == "funkarr.scoring.rejected_total");
        Assert.Equal(2, accepted.Value);
        Assert.Equal(2, rejected.Value);
        Assert.Equal(new KeyValuePair<string, object?>("ruleSetId", "telemetry-rs"), Assert.Single(accepted.Tags));
        Assert.Equal(new KeyValuePair<string, object?>("ruleSetId", "telemetry-rs"), Assert.Single(rejected.Tags));
        var duration = Assert.Single(_doubles, d => d.Name == "funkarr.scoring.duration_seconds");
        Assert.True(double.IsFinite(duration.Value) && duration.Value >= 0.0);
    }

    [Fact]
    public void Score_records_all_rejected_when_nothing_matches()
    {
        var config = new MatchingConfig("telemetry-none", 0.5f,
        [
            Rule(null, Includes(new TitlePart(TitlePartType.Static, Value: "zzz")))
        ]);

        ScoringEngine.Score(config, [Cand("a"), Cand("b"), Cand("c")]);

        Assert.Equal(0, Sum("funkarr.scoring.accepted_total"));
        Assert.Equal(3, Sum("funkarr.scoring.rejected_total"));
    }

    [Fact]
    public void Filter_regex_timeout_is_counted_and_fails_the_condition()
    {
        var filter = new FilterSpec(
            [new FilterNode.ConditionNode(new FilterCondition(FilterField.Title, FilterOp.Regex, PathologicalPattern))]);
        var config = new MatchingConfig("rs", 0.5f, [Rule(filter, Includes(new TitlePart(TitlePartType.Static, Value: "")))]);

        var (scored, _) = ScoringEngine.Score(config, [Cand(new string('a', 40) + "!")]);

        Assert.False(Assert.Single(scored).Matched);
        Assert.Equal(1, Sum("funkarr.scoring.regex_timeouts_total"));
    }

    [Fact]
    public void Capture_regex_timeout_is_counted_and_fails_identification()
    {
        var config = new MatchingConfig("rs", 0.5f,
        [
            Rule(null, new IdentificationSpec(IdentificationStrategy.AbsoluteEpisodeNumber,
                EpisodePattern: PathologicalPattern))
        ]);

        var (scored, _) = ScoringEngine.Score(config, [Cand(new string('a', 40) + "!")]);

        Assert.False(Assert.Single(scored).Matched);
        Assert.Equal(1, Sum("funkarr.scoring.regex_timeouts_total"));
    }
}
