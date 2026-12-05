using FunkArr.Messages.Scoring;
using FunkArr.Messages.Scoring.History;

namespace FunkArr.Scoring.Tests;

public sealed class ScoringEngineIdentificationTests
{
    private static ScoreCandidate Cand(
        string title = "Titel", long timestamp = 0, string topic = "Krimi",
        string channel = "ARD", string? description = "Beschreibung", int duration = 5400) =>
        new(title, topic, channel, duration, 720, description, timestamp);

    private static (ScoredItem Scored, ItemTrace Trace) Run(
        IdentificationSpec spec, ScoreCandidate candidate, float? ruleConfidence = null, float defaultConfidence = 0.4f)
    {
        var config = new MatchingConfig("rs", defaultConfidence,
            [new MatchingRule("r1", 0, ruleConfidence, null, spec)]);
        var (scored, traces) = ScoringEngine.Score(config, [candidate]);
        return (Assert.Single(scored), Assert.Single(traces));
    }

    private static void AssertFailed(
        IdentificationSpec spec, ScoreCandidate candidate, IdentificationFailureReason reason,
        IdentificationStrategy? traceStrategy)
    {
        var (scored, trace) = Run(spec, candidate);

        Assert.False(scored.Matched);
        Assert.Equal(0.0, scored.Score);
        Assert.Null(scored.Metadata);
        Assert.Equal(0, scored.Index);
        Assert.False(trace.Matched);
        Assert.Equal(0.0, trace.Score);
        Assert.Null(trace.MatchedRuleId);
        Assert.Null(trace.Identification);
        var rule = Assert.Single(trace.RuleTraces);
        Assert.Equal(RuleOutcome.IdentificationFailed, rule.Outcome);
        Assert.Equal(new IdentificationTrace(traceStrategy, traceStrategy is not null, reason), rule.IdentificationTrace);
    }

    private static IdentificationSpec Title(IdentificationStrategy strategy, params TitlePart[] parts) =>
        new(strategy, TitleParts: parts);

    [Fact]
    public void Matched_item_uses_rule_confidence_over_default()
    {
        var (scored, trace) = Run(
            new IdentificationSpec(IdentificationStrategy.AbsoluteEpisodeNumber, EpisodePattern: @"(\d+)"),
            Cand("Folge 7"), ruleConfidence: 0.8f, defaultConfidence: 0.4f);

        Assert.Equal(0.8f, scored.Score, 3);
        Assert.Equal(0.8f, trace.Score, 3);
        Assert.Equal("r1", trace.MatchedRuleId);
    }

    [Fact]
    public void Matched_item_uses_default_confidence_without_rule_confidence()
    {
        var (scored, trace) = Run(
            new IdentificationSpec(IdentificationStrategy.AbsoluteEpisodeNumber, EpisodePattern: @"(\d+)"),
            Cand("Folge 7"));

        Assert.Equal(0.4f, scored.Score, 3);
        Assert.Equal(0.4f, trace.Score, 3);
    }

    [Fact]
    public void Scored_items_keep_candidate_index()
    {
        var config = new MatchingConfig("rs", 0.5f,
        [
            new MatchingRule("r1", 0, null, null,
                new IdentificationSpec(IdentificationStrategy.AbsoluteEpisodeNumber, EpisodePattern: @"(\d+)"))
        ]);

        var (scored, traces) = ScoringEngine.Score(config, [Cand("none"), Cand("Folge 3"), Cand("x")]);

        Assert.Equal([0, 1, 2], scored.Select(s => s.Index));
        Assert.Equal([false, true, false], scored.Select(s => s.Matched));
        Assert.Equal([false, true, false], traces.Select(t => t.Matched));
        Assert.Equal("3", traces[1].Identification!.Episode);
    }

    [Fact]
    public void Unknown_strategy_fails_with_unattempted_trace()
    {
        var (scored, trace) = Run(new IdentificationSpec((IdentificationStrategy)99), Cand());

        Assert.False(scored.Matched);
        var rule = Assert.Single(trace.RuleTraces);
        Assert.Equal(RuleOutcome.IdentificationFailed, rule.Outcome);
        Assert.Equal(new IdentificationTrace(null, false, IdentificationFailureReason.UnknownStrategy),
            rule.IdentificationTrace);
        Assert.Null(trace.Identification);
    }

    // --- SeasonAndEpisode / AbsoluteEpisode ---

    [Theory]
    [InlineData(IdentificationStrategy.SeasonAndEpisodeNumber)]
    [InlineData(IdentificationStrategy.AbsoluteEpisodeNumber)]
    public void Season_pattern_not_matching_fails(IdentificationStrategy strategy) =>
        AssertFailed(
            new IdentificationSpec(strategy, SeasonPattern: @"S(\d+)", EpisodePattern: @"E(\d+)"),
            Cand("Show E05"), IdentificationFailureReason.SeasonPatternNotMatched, strategy);

    [Fact]
    public void Season_pattern_without_episode_pattern_reports_season_failure_first()
    {
        AssertFailed(
            new IdentificationSpec(IdentificationStrategy.SeasonAndEpisodeNumber, SeasonPattern: @"S(\d+)"),
            Cand("Show"), IdentificationFailureReason.SeasonPatternNotMatched,
            IdentificationStrategy.SeasonAndEpisodeNumber);
    }

    [Fact]
    public void Missing_episode_pattern_fails_even_when_season_matches()
    {
        AssertFailed(
            new IdentificationSpec(IdentificationStrategy.SeasonAndEpisodeNumber, SeasonPattern: @"S(\d+)"),
            Cand("Show S01E05"), IdentificationFailureReason.NoEpisodePatternConfigured,
            IdentificationStrategy.SeasonAndEpisodeNumber);
    }

    [Fact]
    public void Missing_episode_pattern_fails_without_season_pattern()
    {
        AssertFailed(
            new IdentificationSpec(IdentificationStrategy.AbsoluteEpisodeNumber),
            Cand("Show"), IdentificationFailureReason.NoEpisodePatternConfigured,
            IdentificationStrategy.AbsoluteEpisodeNumber);
    }

    [Fact]
    public void Episode_pattern_not_matching_fails()
    {
        AssertFailed(
            new IdentificationSpec(IdentificationStrategy.SeasonAndEpisodeNumber,
                SeasonPattern: @"S(\d+)", EpisodePattern: @"E(\d+)"),
            Cand("Show S01"), IdentificationFailureReason.EpisodePatternNotMatched,
            IdentificationStrategy.SeasonAndEpisodeNumber);
    }

    [Fact]
    public void Empty_capture_counts_as_not_matched()
    {
        AssertFailed(
            new IdentificationSpec(IdentificationStrategy.AbsoluteEpisodeNumber, EpisodePattern: @"Folge (\d*)"),
            Cand("Folge "), IdentificationFailureReason.EpisodePatternNotMatched,
            IdentificationStrategy.AbsoluteEpisodeNumber);
    }

    [Fact]
    public void Regex_capture_matched_trace_and_metadata_are_exact()
    {
        var (scored, trace) = Run(
            new IdentificationSpec(IdentificationStrategy.SeasonAndEpisodeNumber,
                SeasonPattern: @"S(\d+)", EpisodePattern: @"E(\d+)"),
            Cand("Show S02E05", timestamp: 1700000000));

        Assert.Equal(new TracedIdentification("02", "05", null), trace.Identification);
        var rule = Assert.Single(trace.RuleTraces);
        Assert.Equal(RuleOutcome.Matched, rule.Outcome);
        Assert.Equal(new IdentificationTrace(IdentificationStrategy.SeasonAndEpisodeNumber, true, null),
            rule.IdentificationTrace);
        Assert.Equal(new MetadataSpec("02", "05", DateTimeOffset.FromUnixTimeSeconds(1700000000)), scored.Metadata);
    }

    [Fact]
    public void Default_capture_group_is_the_last_group()
    {
        var (_, trace) = Run(
            new IdentificationSpec(IdentificationStrategy.AbsoluteEpisodeNumber, EpisodePattern: @"(Folge) (\d+)"),
            Cand("Folge 12"));

        Assert.Equal("12", trace.Identification!.Episode);
    }

    [Theory]
    [InlineData(0, "Folge 12")]
    [InlineData(1, "Folge")]
    [InlineData(2, "12")]
    public void Explicit_capture_group_selects_that_group(int group, string expected)
    {
        var (_, trace) = Run(
            new IdentificationSpec(IdentificationStrategy.AbsoluteEpisodeNumber,
                EpisodePattern: @"(Folge) (\d+)", CaptureGroup: group),
            Cand("Folge 12"));

        Assert.Equal(expected, trace.Identification!.Episode);
    }

    [Theory]
    [InlineData(3)]
    [InlineData(-1)]
    public void Out_of_range_capture_group_is_not_matched(int group) =>
        AssertFailed(
            new IdentificationSpec(IdentificationStrategy.AbsoluteEpisodeNumber,
                EpisodePattern: @"(Folge) (\d+)", CaptureGroup: group),
            Cand("Folge 12"), IdentificationFailureReason.EpisodePatternNotMatched,
            IdentificationStrategy.AbsoluteEpisodeNumber);

    [Fact]
    public void Capture_group_applies_to_season_pattern_too()
    {
        var (_, trace) = Run(
            new IdentificationSpec(IdentificationStrategy.SeasonAndEpisodeNumber,
                SeasonPattern: @"(S)(\d+)", EpisodePattern: @"(E)(\d+)", CaptureGroup: 1),
            Cand("S02E05"));

        Assert.Equal(new TracedIdentification("S", "E", null), trace.Identification);
    }

    // --- Metadata aired-at ---

    [Theory]
    [InlineData(0L, null)]
    [InlineData(-5L, null)]
    [InlineData(1L, 1L)]
    [InlineData(1700000000L, 1700000000L)]
    public void Metadata_aired_at_comes_from_positive_timestamp_only(long timestamp, long? expectedUnix)
    {
        var (scored, _) = Run(
            new IdentificationSpec(IdentificationStrategy.AbsoluteEpisodeNumber, EpisodePattern: @"(\d+)"),
            Cand("Folge 1", timestamp));

        DateTimeOffset? expected = expectedUnix is { } s ? DateTimeOffset.FromUnixTimeSeconds(s) : null;
        Assert.Equal(expected, scored.Metadata!.AiredAt);
    }

    // --- Title strategies ---

    [Theory]
    [InlineData(IdentificationStrategy.TitleExact)]
    [InlineData(IdentificationStrategy.TitleIncludes)]
    public void Title_strategies_without_parts_fail(IdentificationStrategy strategy)
    {
        AssertFailed(new IdentificationSpec(strategy), Cand(),
            IdentificationFailureReason.NoTitlePartsConfigured, strategy);
        AssertFailed(new IdentificationSpec(strategy, TitleParts: []), Cand(),
            IdentificationFailureReason.NoTitlePartsConfigured, strategy);
    }

    [Fact]
    public void Title_exact_matches_ignoring_case_and_reports_constructed_title()
    {
        var (scored, trace) = Run(
            Title(IdentificationStrategy.TitleExact, new TitlePart(TitlePartType.Static, Value: "tatort: x")),
            Cand("Tatort: X"));

        Assert.True(scored.Matched);
        Assert.Equal(new TracedIdentification(null, null, "tatort: x"), trace.Identification);
        Assert.Equal(new MetadataSpec(null, null, null, "tatort: x"), scored.Metadata);
        Assert.Equal(new IdentificationTrace(IdentificationStrategy.TitleExact, true, null),
            trace.RuleTraces[0].IdentificationTrace);
    }

    [Fact]
    public void Title_exact_rejects_substring()
    {
        AssertFailed(
            Title(IdentificationStrategy.TitleExact, new TitlePart(TitlePartType.Static, Value: "Tatort")),
            Cand("Tatort: X"), IdentificationFailureReason.TitleDoesNotMatch, IdentificationStrategy.TitleExact);
    }

    [Fact]
    public void Title_exact_does_not_normalize_umlauts()
    {
        AssertFailed(
            Title(IdentificationStrategy.TitleExact, new TitlePart(TitlePartType.Static, Value: "Schoene")),
            Cand("Schöne"), IdentificationFailureReason.TitleDoesNotMatch, IdentificationStrategy.TitleExact);
    }

    [Fact]
    public void Title_includes_accepts_substring_ignoring_case()
    {
        var (scored, trace) = Run(
            Title(IdentificationStrategy.TitleIncludes, new TitlePart(TitlePartType.Static, Value: "bc d")),
            Cand("ABC DEF"));

        Assert.True(scored.Matched);
        Assert.Equal(new TracedIdentification(null, null, "bc d"), trace.Identification);
    }

    [Fact]
    public void Title_includes_rejects_non_substring()
    {
        AssertFailed(
            Title(IdentificationStrategy.TitleIncludes, new TitlePart(TitlePartType.Static, Value: "xyz")),
            Cand("ABC DEF"), IdentificationFailureReason.TitleDoesNotMatch, IdentificationStrategy.TitleIncludes);
    }

    [Theory]
    [InlineData("Schöne Bescherung", "Schoene")]
    [InlineData("Schoene Bescherung", "Schöne")]
    [InlineData("Große Fuesse", "Grosse")]
    public void Title_includes_normalizes_umlauts_on_both_sides(string title, string part)
    {
        var (scored, _) = Run(
            Title(IdentificationStrategy.TitleIncludes, new TitlePart(TitlePartType.Static, Value: part)),
            Cand(title));

        Assert.True(scored.Matched);
    }

    [Fact]
    public void Title_parts_are_concatenated_in_order_from_selected_fields()
    {
        var (scored, trace) = Run(
            Title(IdentificationStrategy.TitleExact,
                new TitlePart(TitlePartType.Regex, Pattern: "(.+)", Field: FilterField.Topic),
                new TitlePart(TitlePartType.Static, Value: " - "),
                new TitlePart(TitlePartType.Regex, Pattern: "(.+)", Field: FilterField.Channel)),
            Cand("Krimi - ARD"));

        Assert.True(scored.Matched);
        Assert.Equal("Krimi - ARD", trace.Identification!.Title);
    }

    [Fact]
    public void Title_part_regex_reads_title_by_default_and_description_when_selected()
    {
        var (_, byTitle) = Run(
            Title(IdentificationStrategy.TitleIncludes,
                new TitlePart(TitlePartType.Regex, Pattern: @"#(\w+)")),
            Cand("Film #Eins"));
        var (_, byDescription) = Run(
            Title(IdentificationStrategy.TitleIncludes,
                new TitlePart(TitlePartType.Regex, Pattern: @"#(\w+)", Field: FilterField.Description)),
            Cand("Eins", description: "Text #Eins"));
        var (_, explicitTitle) = Run(
            Title(IdentificationStrategy.TitleIncludes,
                new TitlePart(TitlePartType.Regex, Pattern: @"#(\w+)", Field: FilterField.Title)),
            Cand("Film #Eins"));

        Assert.Equal("Eins", byTitle.Identification!.Title);
        Assert.Equal("Eins", byDescription.Identification!.Title);
        Assert.Equal("Eins", explicitTitle.Identification!.Title);
    }

    [Fact]
    public void Title_part_regex_capture_group_is_honoured()
    {
        var (_, trace) = Run(
            Title(IdentificationStrategy.TitleIncludes,
                new TitlePart(TitlePartType.Regex, Pattern: @"(Tat)(ort)", CaptureGroup: 1)),
            Cand("Tatort"));

        Assert.Equal("Tat", trace.Identification!.Title);
    }

    [Fact]
    public void Title_part_static_without_value_contributes_nothing()
    {
        var (scored, trace) = Run(
            Title(IdentificationStrategy.TitleIncludes,
                new TitlePart(TitlePartType.Static),
                new TitlePart(TitlePartType.Static, Value: "Tat")),
            Cand("Tatort"));

        Assert.True(scored.Matched);
        Assert.Equal("Tat", trace.Identification!.Title);
    }

    [Fact]
    public void Title_part_regex_not_matching_fails()
    {
        AssertFailed(
            Title(IdentificationStrategy.TitleIncludes, new TitlePart(TitlePartType.Regex, Pattern: @"#(\w+)")),
            Cand("Film"), IdentificationFailureReason.TitlePartRegexNotMatched,
            IdentificationStrategy.TitleIncludes);
    }

    [Fact]
    public void Title_part_regex_on_null_description_fails()
    {
        AssertFailed(
            Title(IdentificationStrategy.TitleIncludes,
                new TitlePart(TitlePartType.Regex, Pattern: "(.+)", Field: FilterField.Description)),
            Cand("Film", description: null), IdentificationFailureReason.TitlePartRegexNotMatched,
            IdentificationStrategy.TitleIncludes);
    }

    [Fact]
    public void Title_part_regex_on_unsupported_field_fails()
    {
        AssertFailed(
            Title(IdentificationStrategy.TitleIncludes,
                new TitlePart(TitlePartType.Regex, Pattern: "(.+)", Field: FilterField.Duration)),
            Cand("Film"), IdentificationFailureReason.TitlePartRegexNotMatched,
            IdentificationStrategy.TitleIncludes);
    }

    [Fact]
    public void Title_part_regex_without_pattern_fails()
    {
        AssertFailed(
            Title(IdentificationStrategy.TitleIncludes, new TitlePart(TitlePartType.Regex)),
            Cand("Film"), IdentificationFailureReason.TitlePartRegexNotMatched,
            IdentificationStrategy.TitleIncludes);
    }

    [Fact]
    public void Title_part_of_unknown_type_fails()
    {
        AssertFailed(
            Title(IdentificationStrategy.TitleIncludes, new TitlePart(TitlePartType.Unknown, Value: "Film")),
            Cand("Film"), IdentificationFailureReason.TitlePartRegexNotMatched,
            IdentificationStrategy.TitleIncludes);
    }

    // --- Airdate ---

    [Theory]
    [InlineData("Sendung vom 25.06.2024", "2024-06-25")]
    [InlineData("Sendung vom 5.1.24", "2024-01-05")]
    [InlineData("Sendung vom 01.01.99", "2099-01-01")]
    [InlineData("Sendung vom 01.01.0100", "0100-01-01")]
    [InlineData("Sendung vom 25. Dezember 2024", "2024-12-25")]
    [InlineData("Sendung vom 3. März 2023", "2023-03-03")]
    [InlineData("12.05.2024 und 3. März 2023", "2024-05-12")]
    public void Airdate_extracts_german_dates(string title, string expected)
    {
        var (scored, trace) = Run(new IdentificationSpec(IdentificationStrategy.AirdateExtraction), Cand(title));

        Assert.True(scored.Matched);
        Assert.Equal(new TracedIdentification(null, null, expected), trace.Identification);
        Assert.Equal(new MetadataSpec(null, null, null, expected), scored.Metadata);
        Assert.Equal(new IdentificationTrace(IdentificationStrategy.AirdateExtraction, true, null),
            trace.RuleTraces[0].IdentificationTrace);
    }

    [Theory]
    [InlineData("Keine Folge hier")]
    [InlineData("Folge 3.2")]
    [InlineData("Sendung vom 31.02.2024")]
    [InlineData("Sendung vom 00.05.2024")]
    [InlineData("Sendung vom 12.13.2024")]
    [InlineData("Sendung vom 12. Foo 2024")]
    [InlineData("Sendung vom 31. Februar 2024")]
    [InlineData("Sendung vom 3.   März 2023")]
    public void Airdate_without_valid_date_fails(string title) =>
        AssertFailed(new IdentificationSpec(IdentificationStrategy.AirdateExtraction), Cand(title),
            IdentificationFailureReason.NoDateFoundInTitle, IdentificationStrategy.AirdateExtraction);
}
