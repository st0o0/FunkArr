using Akka.Actor;
using FunkArr.Core;
using FunkArr.Core.Configuration;
using FunkArr.Messages;
using FunkArr.Messages.Enrichment;
using FunkArr.Messages.Mediathek;
using FunkArr.Messages.Scoring;
using FunkArr.Messages.Scoring.History;
using FunkArr.Messages.Search;
using FunkArr.Search.Models;
using FunkArr.Search.Workers;

namespace FunkArr.Search.Tests;

public sealed class TvEvaluationStateTests
{
    private static readonly IActorRef _sender = ActorRefs.Nobody;

    private static EnrichmentConfig Config(bool enabled) =>
        new(enabled, [], new TitleMatchConfig(0.5f), new AirdateMatchConfig(1),
            new RuntimeMatchConfig(0.1f, RuntimeMode.Filter), new YearMatchConfig(1));

    private static TvEvaluationState Create(
        MediathekItem[]? items = null, int? tvdb = null, string? imdb = null, int? season = null,
        string? ruleSetId = null, string? mediaName = null, EnrichmentConfig? config = null,
        VariantOptions? variants = null, SearchSource source = SearchSource.Sonarr)
    {
        var id = Guid.NewGuid();
        var state = TvEvaluationState.From(id.ToString(), variants);
        state.Init(new EvaluateSeries(id, source, items ?? [], tvdb, imdb, season, ruleSetId, mediaName, config), _sender);
        return state;
    }

    private static ItemTrace Trace(string title, bool matched) =>
        new(new ScoreCandidate(title, "Tatort", "ARD", 5400, 720, null, 0), matched, 1.0, null, null, []);

    private static ScoreCompleted Scored(params ScoredItem[] items) => new(Guid.Empty, items, []);

    [Fact]
    public void From_parses_search_id()
    {
        var id = Guid.NewGuid();

        var state = TvEvaluationState.From(id.ToString());

        Assert.Equal(id, state.SearchId);
        Assert.Empty(state.Sources);
        Assert.Empty(state.Items);
        Assert.Empty(state.ItemTraces);
        Assert.Null(state.RuleSetId);
    }

    [Fact]
    public void Init_copies_command_values_and_maps_sources()
    {
        var id = Guid.NewGuid();
        var state = TvEvaluationState.From(id.ToString());
        IActorRef replyTo = null!;
        var item = TestData.Item("Folge", "Tatort", duration: 100, size: 77, hd: "hd", url: "u", low: "l",
            description: "desc", subtitle: "sub");

        state.Init(new EvaluateSeries(id, SearchSource.Prowlarr, [item], 11, "tt1", 3), replyTo);

        Assert.Null(state.ReplyTo);
        Assert.Equal(SearchSource.Prowlarr, state.Source);
        Assert.Equal(11, state.TvdbId);
        Assert.Equal("tt1", state.ImdbId);
        Assert.Equal(3, state.Season);
        Assert.Equal(SourceInfo.From(item), Assert.Single(state.Sources));
        Assert.Null(state.RuleSetId);
        Assert.Null(state.MediaName);
        Assert.Null(state.EnrichmentConfig);
    }

    [Fact]
    public void Init_with_rule_set_applies_rule_set_values()
    {
        var config = Config(true);

        var state = Create(ruleSetId: "rs", mediaName: "Name", config: config);

        Assert.Equal("rs", state.RuleSetId);
        Assert.Equal("Name", state.MediaName);
        Assert.Same(config, state.EnrichmentConfig);
    }

    [Fact]
    public void Apply_query_result_replaces_sources()
    {
        var state = Create([TestData.Item("old")]);

        state.Apply(new QueryMediathekCompleted([TestData.Item("a"), TestData.Item("b")], 2));

        Assert.Equal(["a", "b"], state.Sources.Select(s => s.Title));
    }

    [Fact]
    public void Rule_set_request_is_absent_when_rule_set_known()
    {
        var state = Create([TestData.Item()], ruleSetId: "rs");

        Assert.False(state.TryGetRuleSetRequest(out var request));
        Assert.Null(request);
    }

    [Fact]
    public void Rule_set_request_is_absent_without_sources()
    {
        var state = Create();

        Assert.False(state.TryGetRuleSetRequest(out var request));
        Assert.Null(request);
    }

    [Fact]
    public void Rule_set_request_uses_first_source_topic()
    {
        var state = Create([TestData.Item(topic: "First"), TestData.Item(topic: "Second")]);

        Assert.True(state.TryGetRuleSetRequest(out var request));
        Assert.NotNull(request);
        Assert.Equal("First", request.TopicOrAlias);
        Assert.Null(request.Ids);
    }

    [Fact]
    public void Scoring_request_is_absent_without_sources()
    {
        var state = Create(ruleSetId: "rs");

        Assert.False(state.TryGetScoringRequest(out var request));
        Assert.Null(request);
    }

    [Fact]
    public void Scoring_request_is_absent_without_rule_set()
    {
        var state = Create([TestData.Item()]);

        Assert.False(state.TryGetScoringRequest(out var request));
        Assert.Null(request);
    }

    [Fact]
    public void Scoring_request_maps_candidates_and_origin()
    {
        var state = Create(
        [
            TestData.Item("A", "Tatort", duration: 10, hd: "hd", description: "d"),
            TestData.Item("B", "Other", duration: 20, url: "u", timestamp: 0),
            TestData.Item("C", "Other", duration: 30, url: null, low: "l"),
            TestData.Item("D", "Other", duration: 40, url: null)
        ], ruleSetId: "rs", source: SearchSource.Feed);

        Assert.True(state.TryGetScoringRequest(out var request));
        Assert.NotNull(request);

        Assert.NotEqual(Guid.Empty, request.RequestId);
        Assert.Equal("rs", request.RuleSetId);
        Assert.Equal(new ScoringOrigin(SearchSource.Feed, "Tatort"), request.Origin);
        Assert.Equal(4, request.Candidates.Length);
        Assert.Equal(new ScoreCandidate("A", "Tatort", "ARD", 10, 1080, "d", TestData.Aired2024), request.Candidates[0]);
        Assert.Equal(new ScoreCandidate("B", "Other", "ARD", 20, 720, null, 0), request.Candidates[1]);
        Assert.Equal(480, request.Candidates[2].Quality);
        Assert.Equal(0, request.Candidates[3].Quality);
    }

    [Fact]
    public void Scoring_request_marks_only_excluded_variants()
    {
        var state = Create(
        [
            TestData.Item("Folge (OV)"),
            TestData.Item("Folge (AD)"),
            TestData.Item("Folge")
        ], ruleSetId: "rs", variants: new VariantOptions { OriginalVersion = VariantPolicy.Allow });

        Assert.True(state.TryGetScoringRequest(out var request));
        Assert.NotNull(request);

        Assert.Null(request.Candidates[0].ExcludedVariant);
        Assert.Equal(MediathekVariant.AudioDescription, request.Candidates[1].ExcludedVariant);
        Assert.Null(request.Candidates[2].ExcludedVariant);
    }

    [Fact]
    public void Scoring_request_gets_fresh_request_id_each_time()
    {
        var state = Create([TestData.Item()], ruleSetId: "rs");

        state.TryGetScoringRequest(out var first);
        state.TryGetScoringRequest(out var second);

        Assert.NotNull(first);
        Assert.NotNull(second);
        Assert.NotEqual(first.RequestId, second.RequestId);
    }

    [Fact]
    public void Apply_score_builds_items_with_display_and_identity()
    {
        var state = Create(
            [TestData.Item("Serie - Der Titel", "Topic"), TestData.Item("Zweiter", "Topic")],
            tvdb: 5, imdb: "tt9", ruleSetId: "rs", mediaName: "Serie");
        var traces = new[] { Trace("Serie - Der Titel", true) };

        state.Apply(new ScoreCompleted(Guid.Empty,
        [
            new ScoredItem(1, 0.25, false),
            new ScoredItem(0, 0.75, true, new MetadataSpec("2", "7", null))
        ], traces));

        Assert.Equal(2, state.Items.Length);
        var second = state.Items[0];
        Assert.Equal(1, second.Index);
        Assert.Same(state.Sources[1], second.Source);
        Assert.Equal(0.25, second.Score);
        Assert.False(second.Matched);
        Assert.False(second.HasScoringMetadata);
        Assert.Equal(new ShowIdentity("tt9", 5, null, null), second.Identity);
        Assert.Null(second.Match);
        Assert.Equal(new ReleaseDisplay("Serie", "Zweiter"), second.Display);

        var first = state.Items[1];
        Assert.Equal(0, first.Index);
        Assert.True(first.Matched);
        Assert.True(first.HasScoringMetadata);
        Assert.Equal(new ShowIdentity("tt9", 5, "2", "7"), first.Identity);
        Assert.Equal(new ReleaseDisplay("Serie", "Der Titel"), first.Display);
        Assert.Same(traces, state.ItemTraces);
    }

    [Fact]
    public void Apply_score_falls_back_to_first_topic_when_media_name_missing()
    {
        var state = Create([TestData.Item("Tatort - Folge", "Tatort")], ruleSetId: "rs");

        state.Apply(Scored(new ScoredItem(0, 1, true)));

        Assert.Equal(new ReleaseDisplay("Tatort", "Folge"), state.Items[0].Display);
    }

    [Fact]
    public void Apply_score_uses_constructed_title_as_episode_title()
    {
        var state = Create([TestData.Item("Serie - Der Titel", "Topic")], ruleSetId: "rs", mediaName: "Serie");

        state.Apply(Scored(new ScoredItem(0, 1, true, new MetadataSpec("1", "1", null, "Konstruiert"))));

        Assert.Equal(new ReleaseDisplay("Serie", "Konstruiert"), state.Items[0].Display);
    }

    [Fact]
    public void Apply_score_discards_constructed_titles_of_previous_scoring()
    {
        var state = Create([TestData.Item("Serie - A", "T")], tvdb: 1, ruleSetId: "rs", mediaName: "Serie");
        state.Apply(Scored(new ScoredItem(0, 1, true, new MetadataSpec("1", "1", null, "Alt"))));

        state.Apply(Scored(new ScoredItem(0, 1, true, new MetadataSpec("1", "1", null))));

        Assert.Equal("A", state.Items[0].Display!.EpisodeTitle);
        Assert.True(state.TryGetEnrichmentRequest(out var request));
        Assert.NotNull(request);
        Assert.Null(Assert.Single(request.Candidates).ConstructedTitle);
    }

    [Fact]
    public void Apply_enrichment_updates_identity_match_and_display()
    {
        var state = Create([TestData.Item("Serie - A", "T"), TestData.Item("Serie - B", "T")],
            tvdb: 1, imdb: "tt1", ruleSetId: "rs", mediaName: "Serie");
        state.Apply(Scored(new ScoredItem(0, 1, true), new ScoredItem(1, 1, true)));

        state.Apply(new EnrichEpisodesCompleted(
            [new EnrichedEpisode(1, "4", "9", "Echter Titel", 0.95f, MatchMethod.AirdateMatch)]));

        var untouched = state.Items[0];
        Assert.Null(untouched.Match);
        Assert.Equal(new ShowIdentity("tt1", 1, null, null), untouched.Identity);
        Assert.Equal("A", untouched.Display!.EpisodeTitle);

        var enriched = state.Items[1];
        Assert.Equal(new ShowIdentity("tt1", 1, "4", "9"), enriched.Identity);
        Assert.Equal(new MatchInfo(0.95f, MatchMethod.AirdateMatch), enriched.Match);
        Assert.Equal("Echter Titel", enriched.Display!.EpisodeTitle);
        Assert.Equal("Serie", enriched.Display.MediaName);
    }

    [Fact]
    public void Apply_enrichment_title_requires_confidence_of_at_least_point_nine()
    {
        var state = Create([TestData.Item("Serie - A", "T"), TestData.Item("Serie - B", "T")],
            ruleSetId: "rs", mediaName: "Serie");
        state.Apply(Scored(new ScoredItem(0, 1, true), new ScoredItem(1, 1, true)));

        state.Apply(new EnrichEpisodesCompleted(
        [
            new EnrichedEpisode(0, "1", "1", "AtBoundary", 0.9f, MatchMethod.TitleMatch),
            new EnrichedEpisode(1, "1", "2", "BelowBoundary", 0.89f, MatchMethod.TitleMatch)
        ]));

        Assert.Equal("AtBoundary", state.Items[0].Display!.EpisodeTitle);
        Assert.Equal("B", state.Items[1].Display!.EpisodeTitle);
    }

    [Fact]
    public void Apply_enrichment_does_not_replace_title_with_empty_name()
    {
        var state = Create([TestData.Item("Serie - A", "T")], ruleSetId: "rs", mediaName: "Serie");
        state.Apply(Scored(new ScoredItem(0, 1, true)));

        state.Apply(new EnrichEpisodesCompleted([new EnrichedEpisode(0, "1", "1", "", 1f, MatchMethod.TitleMatch)]));

        Assert.Equal("A", state.Items[0].Display!.EpisodeTitle);
    }

    [Fact]
    public void Apply_enrichment_remaps_season_to_air_year()
    {
        var state = Create([TestData.Item("Serie - A", "T")], tvdb: 1, season: 2024, ruleSetId: "rs", mediaName: "Serie");
        state.Apply(Scored(new ScoredItem(0, 1, true)));

        state.Apply(new EnrichEpisodesCompleted([new EnrichedEpisode(0, "3", "5", "X", 0.5f, MatchMethod.TitleMatch)]));

        Assert.Equal("2024", ((ShowIdentity)state.Items[0].Identity).Season);
        Assert.Equal("5", ((ShowIdentity)state.Items[0].Identity).Episode);
    }

    [Fact]
    public void Remap_keeps_enriched_season_without_requested_season()
    {
        var state = Create(season: null);

        Assert.Equal("3", state.RemapSeasonToAirYear("3", DateTimeOffset.FromUnixTimeSeconds(TestData.Aired2024)));
    }

    [Fact]
    public void Remap_keeps_enriched_season_without_air_date()
    {
        var state = Create(season: 2024);

        Assert.Equal("3", state.RemapSeasonToAirYear("3", null));
    }

    [Fact]
    public void Remap_keeps_enriched_season_when_it_equals_requested_season()
    {
        var state = Create(season: 2024);

        Assert.Equal("2024", state.RemapSeasonToAirYear("2024", DateTimeOffset.FromUnixTimeSeconds(TestData.Aired2024)));
        Assert.Equal("2023", state.RemapSeasonToAirYear("2023", DateTimeOffset.FromUnixTimeSeconds(1688000000)));
    }

    [Theory]
    [InlineData("02024")]
    [InlineData(" 2024")]
    [InlineData("+2024")]
    public void Remap_returns_an_equal_enriched_season_verbatim_even_when_the_air_year_matches(string enrichedSeason)
    {
        var state = Create(season: 2024);

        Assert.Equal(enrichedSeason, state.RemapSeasonToAirYear(enrichedSeason, DateTimeOffset.FromUnixTimeSeconds(TestData.Aired2024)));
    }

    [Fact]
    public void Remap_uses_requested_season_when_air_year_matches()
    {
        var state = Create(season: 2024);

        Assert.Equal("2024", state.RemapSeasonToAirYear("3", DateTimeOffset.FromUnixTimeSeconds(TestData.Aired2024)));
        Assert.Equal("2024", state.RemapSeasonToAirYear("S03", DateTimeOffset.FromUnixTimeSeconds(TestData.Aired2024)));
    }

    [Fact]
    public void Remap_keeps_enriched_season_when_air_year_differs()
    {
        var state = Create(season: 2023);

        Assert.Equal("3", state.RemapSeasonToAirYear("3", DateTimeOffset.FromUnixTimeSeconds(TestData.Aired2024)));
    }

    [Fact]
    public void Enrichment_request_requires_tvdb_id()
    {
        var state = Create([TestData.Item()], null, "tt1", null, "rs");
        state.Apply(Scored(new ScoredItem(0, 1, true, new MetadataSpec("1", "1", null))));

        Assert.False(state.TryGetEnrichmentRequest(out var request));
        Assert.Null(request);
    }

    [Fact]
    public void Enrichment_request_is_absent_when_disabled()
    {
        var state = Create([TestData.Item()], 1, null, null, "rs", config: Config(false));
        state.Apply(Scored(new ScoredItem(0, 1, true, new MetadataSpec("1", "1", null))));

        Assert.False(state.TryGetEnrichmentRequest(out var request));
        Assert.Null(request);
    }

    [Fact]
    public void Enrichment_request_is_absent_without_eligible_items()
    {
        var state = Create([TestData.Item(), TestData.Item(), TestData.Item()], 1, null, null, "rs");
        state.Apply(Scored(
            new ScoredItem(0, 0, false, new MetadataSpec("1", "1", null)),
            new ScoredItem(1, 1, true),
            new ScoredItem(2, 1, true, new MetadataSpec("1", "1", null))));
        state.Apply(new EnrichEpisodesCompleted([new EnrichedEpisode(2, "1", "1", "T", 0.5f, MatchMethod.TitleMatch)]));

        Assert.False(state.TryGetEnrichmentRequest(out var request));
        Assert.Null(request);
    }

    [Fact]
    public void Enrichment_request_contains_only_eligible_candidates()
    {
        var config = Config(true);
        var state = Create(
        [
            TestData.Item("A", duration: 11),
            TestData.Item("B", duration: 22),
            TestData.Item("C", duration: 33, timestamp: 0),
            TestData.Item("D", duration: 44)
        ], 7, null, 2024, "rs", config: config);
        state.Apply(Scored(
            new ScoredItem(0, 1, true, new MetadataSpec("2", "5", null, "Gebaut")),
            new ScoredItem(1, 0, false, new MetadataSpec("1", "1", null)),
            new ScoredItem(2, 1, true, new MetadataSpec(null, null, null)),
            new ScoredItem(3, 1, true)));

        Assert.True(state.TryGetEnrichmentRequest(out var request));
        Assert.NotNull(request);

        Assert.Equal(7, request.TvdbId);
        Assert.Equal(2024, request.Season);
        Assert.Same(config, request.Config);
        Assert.Equal(2, request.Candidates.Length);
        Assert.Equal(
            new EpisodeCandidate(0, "A", "Gebaut", DateTimeOffset.FromUnixTimeSeconds(TestData.Aired2024), 11, "2", "5"),
            request.Candidates[0]);
        Assert.Equal(new EpisodeCandidate(2, "C", null, null, 33, null, null), request.Candidates[1]);
    }

    [Fact]
    public void Completed_without_scoring_returns_unscored_releases()
    {
        var state = Create([TestData.Item("Serie - Der Film", "Topic")], ruleSetId: "rs", mediaName: "Serie");

        var result = state.ToCompleted();

        Assert.Equal(state.SearchId, result.SearchId);
        Assert.Equal(1, result.Total);
        var item = Assert.Single(result.Items);
        Assert.Equal("Serie.2024-06-24.Der.Film.GERMAN.720p.WEB.h264-FunkArr", item.Title);
        Assert.Equal(0.0, item.Score);
        Assert.Equal("https://v.mp4", item.Url);
    }

    [Fact]
    public void Completed_unscored_falls_back_to_topic_as_media_name()
    {
        var state = Create([TestData.Item("Tatort - Folge", "Tatort")]);

        var result = state.ToCompleted();

        Assert.Equal("Tatort.2024-06-24.Folge.GERMAN.720p.WEB.h264-FunkArr", Assert.Single(result.Items).Title);
    }

    [Fact]
    public void Completed_with_scoring_orders_by_score_and_expands_qualities()
    {
        var state = Create(
        [
            TestData.Item("Serie - Niedrig", "T", hd: "https://hd.mp4", url: "https://sd.mp4", duration: 10),
            TestData.Item("Serie - Hoch", "T", duration: 10)
        ], 9, "tt1", null, "rs", "Serie");
        state.Apply(Scored(
            new ScoredItem(0, 0.2, true, new MetadataSpec("1", "2", null)),
            new ScoredItem(1, 0.9, true, new MetadataSpec("10", "3", null))));

        var result = state.ToCompleted();

        Assert.Equal(3, result.Total);
        Assert.Equal(
        [
            "Serie.S10E03.Hoch.GERMAN.720p.WEB.h264-FunkArr",
            "Serie.S01E02.Niedrig.GERMAN.1080p.WEB.h264-FunkArr",
            "Serie.S01E02.Niedrig.GERMAN.720p.WEB.h264-FunkArr"
        ], result.Items.Select(i => i.Title));
        Assert.Equal([0.9, 0.2, 0.2], result.Items.Select(i => i.Score));
        Assert.Equal(9, result.Items[0].Metadata?.Ids?.TvdbId);
        Assert.Equal("tt1", result.Items[0].Metadata?.Ids?.ImdbId);
    }

    [Fact]
    public void Completed_filters_excluded_variants_and_keeps_allowed_ones()
    {
        var state = Create([TestData.Item("Folge (AD)", "Tatort"), TestData.Item("Folge", "Tatort")]);

        var excluded = state.ToCompleted();

        Assert.Equal(1, excluded.Total);
        Assert.DoesNotContain(excluded.Items, i => i.Title.Contains(".AD."));

        var allowing = Create([TestData.Item("Folge (AD)", "Tatort"), TestData.Item("Folge", "Tatort")],
            variants: new VariantOptions { AudioDescription = VariantPolicy.Allow });

        Assert.Equal(2, allowing.ToCompleted().Total);
    }

    [Fact]
    public void Merge_enrichment_adds_trace_for_enriched_candidate()
    {
        var state = Create([TestData.Item("Serie - A", "T"), TestData.Item("Serie - B", "T")], ruleSetId: "rs", mediaName: "Serie");
        state.Apply(new ScoreCompleted(Guid.Empty,
            [new ScoredItem(0, 1, true), new ScoredItem(1, 1, true)],
            [Trace("Serie - A", true), Trace("Serie - B", true)]));

        state.MergeEnrichmentIntoTraces(
            [new EnrichedEpisode(1, "2", "3", "Titel B", 0.8f, MatchMethod.AirdateMatch)]);

        Assert.Equal(new EnrichmentTrace(MatchMethod.TitleMatch, 0f, false, Detail: "no matching episode found"),
            state.ItemTraces[0].EnrichmentTrace);
        Assert.Equal(new EnrichmentTrace(MatchMethod.AirdateMatch, 0.8f, true, "2", "3", "Titel B"),
            state.ItemTraces[1].EnrichmentTrace);
    }

    [Fact]
    public void Merge_enrichment_leaves_unmatched_and_unknown_traces_untouched()
    {
        var state = Create([TestData.Item("Serie - A", "T"), TestData.Item("Serie - B", "T")], ruleSetId: "rs", mediaName: "Serie");
        var unmatched = Trace("Serie - A", false);
        var unknown = Trace("Not in items", true);
        var unmatchedItem = Trace("Serie - B", true);
        state.Apply(new ScoreCompleted(Guid.Empty,
            [new ScoredItem(0, 1, true), new ScoredItem(1, 0, false)], [unmatched, unknown, unmatchedItem]));

        state.MergeEnrichmentIntoTraces([new EnrichedEpisode(0, "1", "1", "T", 1f, MatchMethod.TitleMatch)]);

        Assert.Same(unmatched, state.ItemTraces[0]);
        Assert.Same(unknown, state.ItemTraces[1]);
        Assert.Null(state.ItemTraces[2].EnrichmentTrace);
    }

    [Fact]
    public void Record_history_is_absent_without_rule_set()
    {
        var state = Create([TestData.Item()]);

        Assert.Null(state.BuildRecordHistory(DateTimeOffset.UnixEpoch));
    }

    [Fact]
    public void Record_history_is_absent_without_scoring_request()
    {
        var state = Create([TestData.Item()], ruleSetId: "rs");
        state.Apply(new ScoreCompleted(Guid.Empty, [new ScoredItem(0, 1, true)], [Trace("Folge 1", true)]));

        Assert.Null(state.BuildRecordHistory(DateTimeOffset.UnixEpoch));
    }

    [Fact]
    public void Record_history_is_absent_without_item_traces()
    {
        var state = Create([TestData.Item()], ruleSetId: "rs");
        state.TryGetScoringRequest(out _);
        state.Apply(Scored(new ScoredItem(0, 1, true)));

        Assert.Null(state.BuildRecordHistory(DateTimeOffset.UnixEpoch));
    }

    [Fact]
    public void Record_history_counts_matched_and_enriched()
    {
        var now = new DateTimeOffset(2025, 1, 2, 3, 4, 5, TimeSpan.Zero);
        var state = Create([TestData.Item("A"), TestData.Item("B"), TestData.Item("C"), TestData.Item("D"), TestData.Item("E")], 1, null, null, "rs", "M");
        state.TryGetScoringRequest(out var scoring);
        Assert.NotNull(scoring);
        var traces = new[] { Trace("A", true), Trace("B", true), Trace("C", true), Trace("D", false), Trace("E", false) };
        state.Apply(new ScoreCompleted(scoring.RequestId,
            [new ScoredItem(0, 1, true), new ScoredItem(1, 1, true), new ScoredItem(2, 1, true), new ScoredItem(3, 0, false), new ScoredItem(4, 0, false)], traces));
        state.MergeEnrichmentIntoTraces(
        [
            new EnrichedEpisode(0, "1", "1", "A", 1f, MatchMethod.TitleMatch),
            new EnrichedEpisode(1, "1", "2", "B", 1f, MatchMethod.TitleMatch)
        ]);

        var history = state.BuildRecordHistory(now);

        Assert.NotNull(history);
        Assert.Equal(scoring.RequestId, history.RequestId);
        Assert.Equal("rs", history.HistoryId);
        Assert.Equal(scoring.Origin, history.Origin);
        Assert.Equal(now, history.Timestamp);
        Assert.Equal(5, history.CandidateCount);
        Assert.Equal(3, history.MatchedCount);
        Assert.Equal(2, history.EnrichedCount);
        Assert.Same(state.ItemTraces, history.ItemTraces);
    }

    [Fact]
    public void Apply_scored_without_sources_or_results_yields_no_items()
    {
        var state = Create(ruleSetId: "rs");

        state.Apply(Scored());

        Assert.Empty(state.Items);
    }

    [Fact]
    public void Completed_without_any_sources_is_empty()
    {
        var result = Create().ToCompleted();

        Assert.Empty(result.Items);
        Assert.Equal(0, result.Total);
    }
}
