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

public sealed class MovieEvaluationStateTests
{
    private static readonly IActorRef _sender = ActorRefs.Nobody;

    private static EnrichmentConfig Config(bool enabled) =>
        new(enabled, [], new TitleMatchConfig(0.5f), new AirdateMatchConfig(1),
            new RuntimeMatchConfig(0.1f, RuntimeMode.Filter), new YearMatchConfig(1));

    private static MovieEvaluationState Create(
        MediathekItem[]? items = null, string? imdb = null, int? tmdb = null,
        string? ruleSetId = null, string? mediaName = null, EnrichmentConfig? config = null,
        VariantOptions? variants = null, SearchSource source = SearchSource.Radarr)
    {
        var id = Guid.NewGuid();
        var state = MovieEvaluationState.From(id.ToString(), variants);
        state.Init(new EvaluateMovies(id, source, items ?? [], imdb, tmdb, ruleSetId, mediaName, config), _sender);
        return state;
    }

    private static ItemTrace Trace(string title, bool matched) =>
        new(new ScoreCandidate(title, "Film", "ARD", 5400, 720, null, 0), matched, 1.0, null, null, []);

    [Fact]
    public void From_parses_search_id()
    {
        var id = Guid.NewGuid();

        var state = MovieEvaluationState.From(id.ToString());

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
        var state = MovieEvaluationState.From(id.ToString());
        IActorRef replyTo = null!;
        var item = TestData.Item("Die Brücke", "Film", duration: 100, size: 77, hd: "hd", url: "u", low: "l",
            description: "desc", subtitle: "sub");

        state.Init(new EvaluateMovies(id, SearchSource.Radarr, [item], "tt1", 42), replyTo);

        Assert.Null(state.ReplyTo);
        Assert.Equal(SearchSource.Radarr, state.Source);
        Assert.Equal("tt1", state.ImdbId);
        Assert.Equal(42, state.TmdbId);
        var source = Assert.Single(state.Sources);
        Assert.Equal(SourceInfo.From(item), source);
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
            TestData.Item("A", "Film", duration: 10, hd: "hd", description: "d"),
            TestData.Item("B", "Other", duration: 20, url: "u", timestamp: 0),
            TestData.Item("C", "Other", duration: 30, url: null, low: "l"),
            TestData.Item("D", "Other", duration: 40, url: null)
        ], ruleSetId: "rs", source: SearchSource.Prowlarr);

        Assert.True(state.TryGetScoringRequest(out var request));
        Assert.NotNull(request);

        Assert.NotEqual(Guid.Empty, request.RequestId);
        Assert.Equal("rs", request.RuleSetId);
        Assert.Equal(new ScoringOrigin(SearchSource.Prowlarr, "Film"), request.Origin);
        Assert.Equal(4, request.Candidates.Length);
        Assert.Equal(new ScoreCandidate("A", "Film", "ARD", 10, 1080, "d", TestData.Aired2024), request.Candidates[0]);
        Assert.Equal(new ScoreCandidate("B", "Other", "ARD", 20, 720, null, 0), request.Candidates[1]);
        Assert.Equal(480, request.Candidates[2].Quality);
        Assert.Equal(0, request.Candidates[3].Quality);
    }

    [Fact]
    public void Scoring_request_marks_only_excluded_variants()
    {
        var state = Create(
        [
            TestData.Item("Film (OV)"),
            TestData.Item("Film (AD)"),
            TestData.Item("Film")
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
        Assert.NotNull(first);
        state.TryGetScoringRequest(out var second);
        Assert.NotNull(second);

        Assert.NotEqual(first.RequestId, second.RequestId);
    }

    [Fact]
    public void Apply_score_builds_items_with_display_and_identity()
    {
        var state = Create(
            [TestData.Item("Film - Der Titel", "Topic"), TestData.Item("Zweiter", "Topic")],
            imdb: "tt9", tmdb: 5, ruleSetId: "rs", mediaName: "Film");
        var traces = new[] { Trace("Film - Der Titel", true) };

        state.Apply(new ScoreCompleted(Guid.Empty,
        [
            new ScoredItem(1, 0.25, false),
            new ScoredItem(0, 0.75, true, new MetadataSpec(null, null, null))
        ], traces));

        Assert.Equal(2, state.Items.Length);
        var second = state.Items[0];
        Assert.Equal(1, second.Index);
        Assert.Same(state.Sources[1], second.Source);
        Assert.Equal(0.25, second.Score);
        Assert.False(second.Matched);
        Assert.False(second.HasScoringMetadata);
        Assert.Equal(new MovieIdentity("tt9", 5, null), second.Identity);
        Assert.Null(second.Match);
        Assert.Equal(new ReleaseDisplay("Film", "Zweiter"), second.Display);

        var first = state.Items[1];
        Assert.Equal(0, first.Index);
        Assert.True(first.Matched);
        Assert.True(first.HasScoringMetadata);
        Assert.Equal(new ReleaseDisplay("Film", "Der Titel"), first.Display);
        Assert.Same(traces, state.ItemTraces);
    }

    [Fact]
    public void Apply_score_falls_back_to_first_topic_when_media_name_missing()
    {
        var state = Create([TestData.Item("Tatort - Folge", "Tatort")], ruleSetId: "rs");

        state.Apply(new ScoreCompleted(Guid.Empty, [new ScoredItem(0, 1, true)], []));

        Assert.Equal(new ReleaseDisplay("Tatort", "Folge"), state.Items[0].Display);
    }

    [Fact]
    public void Apply_score_uses_constructed_title_as_episode_title()
    {
        var state = Create([TestData.Item("Film - Der Titel", "Topic")], ruleSetId: "rs", mediaName: "Film");

        state.Apply(new ScoreCompleted(Guid.Empty,
            [new ScoredItem(0, 1, true, new MetadataSpec(null, null, null, "Konstruiert"))], []));

        Assert.Equal(new ReleaseDisplay("Film", "Konstruiert"), state.Items[0].Display);
    }

    [Fact]
    public void Apply_enrichment_updates_identity_match_and_display()
    {
        var state = Create([TestData.Item("Film - A", "T"), TestData.Item("Film - B", "T")],
            imdb: "tt1", tmdb: 1, ruleSetId: "rs", mediaName: "Film");
        state.Apply(new ScoreCompleted(Guid.Empty,
            [new ScoredItem(0, 1, true), new ScoredItem(1, 1, true)], []));

        state.Apply(new EnrichMoviesCompleted(
            [new EnrichedMovie(1, "Echter Titel", 1999, "tt2", 22, 0.95f, MatchMethod.YearMatch)]));

        var untouched = state.Items[0];
        Assert.Null(untouched.Match);
        Assert.Equal(new MovieIdentity("tt1", 1, null), untouched.Identity);
        Assert.Equal("A", untouched.Display!.EpisodeTitle);

        var enriched = state.Items[1];
        Assert.Equal(new MovieIdentity("tt2", 22, 1999), enriched.Identity);
        Assert.Equal(new MatchInfo(0.95f, MatchMethod.YearMatch), enriched.Match);
        Assert.Equal("Echter Titel", enriched.Display!.EpisodeTitle);
        Assert.Equal("Film", enriched.Display.MediaName);
    }

    [Fact]
    public void Apply_enrichment_keeps_existing_ids_when_result_has_none()
    {
        var state = Create([TestData.Item("Film - A", "T")], imdb: "tt1", tmdb: 1, ruleSetId: "rs", mediaName: "Film");
        state.Apply(new ScoreCompleted(Guid.Empty, [new ScoredItem(0, 1, true)], []));

        state.Apply(new EnrichMoviesCompleted(
            [new EnrichedMovie(0, "X", 2001, null, null, 0.5f, MatchMethod.TitleMatch)]));

        Assert.Equal(new MovieIdentity("tt1", 1, 2001), state.Items[0].Identity);
    }

    [Fact]
    public void Apply_enrichment_title_requires_confidence_of_at_least_point_nine()
    {
        var state = Create([TestData.Item("Film - A", "T"), TestData.Item("Film - B", "T")],
            ruleSetId: "rs", mediaName: "Film");
        state.Apply(new ScoreCompleted(Guid.Empty,
            [new ScoredItem(0, 1, true), new ScoredItem(1, 1, true)], []));

        state.Apply(new EnrichMoviesCompleted(
        [
            new EnrichedMovie(0, "AtBoundary", 2000, null, null, 0.9f, MatchMethod.TitleMatch),
            new EnrichedMovie(1, "BelowBoundary", 2000, null, null, 0.89f, MatchMethod.TitleMatch)
        ]));

        Assert.Equal("AtBoundary", state.Items[0].Display!.EpisodeTitle);
        Assert.Equal("B", state.Items[1].Display!.EpisodeTitle);
    }

    [Fact]
    public void Apply_enrichment_does_not_replace_title_with_empty_title()
    {
        var state = Create([TestData.Item("Film - A", "T")], ruleSetId: "rs", mediaName: "Film");
        state.Apply(new ScoreCompleted(Guid.Empty, [new ScoredItem(0, 1, true)], []));

        state.Apply(new EnrichMoviesCompleted(
            [new EnrichedMovie(0, "", 2000, null, null, 1f, MatchMethod.TitleMatch)]));

        Assert.Equal("A", state.Items[0].Display!.EpisodeTitle);
    }

    [Fact]
    public void Enrichment_request_requires_external_id()
    {
        var state = Create([TestData.Item()], null, null, "rs");
        state.Apply(new ScoreCompleted(Guid.Empty, [new ScoredItem(0, 1, true)], []));

        Assert.False(state.TryGetEnrichmentRequest(out var request));
        Assert.Null(request);
    }

    [Fact]
    public void Enrichment_request_with_tmdb_only_is_built()
    {
        var state = Create([TestData.Item()], null, 9, "rs");
        state.Apply(new ScoreCompleted(Guid.Empty, [new ScoredItem(0, 1, true)], []));

        Assert.True(state.TryGetEnrichmentRequest(out var request));
        Assert.NotNull(request);
        Assert.Null(request.ImdbId);
        Assert.Equal(9, request.TmdbId);
    }

    [Fact]
    public void Enrichment_request_with_imdb_only_is_built()
    {
        var state = Create([TestData.Item()], "tt1", null, "rs");
        state.Apply(new ScoreCompleted(Guid.Empty, [new ScoredItem(0, 1, true)], []));

        Assert.True(state.TryGetEnrichmentRequest(out var request));
        Assert.NotNull(request);
        Assert.Equal("tt1", request.ImdbId);
        Assert.Null(request.TmdbId);
    }

    [Fact]
    public void Enrichment_request_is_absent_when_disabled()
    {
        var state = Create([TestData.Item()], "tt1", 1, "rs", config: Config(false));
        state.Apply(new ScoreCompleted(Guid.Empty, [new ScoredItem(0, 1, true)], []));

        Assert.False(state.TryGetEnrichmentRequest(out var request));
        Assert.Null(request);
    }

    [Fact]
    public void Enrichment_request_is_absent_without_matched_items()
    {
        var state = Create([TestData.Item()], "tt1", 1, "rs");
        state.Apply(new ScoreCompleted(Guid.Empty, [new ScoredItem(0, 0, false)], []));

        Assert.False(state.TryGetEnrichmentRequest(out var request));
        Assert.Null(request);
    }

    [Fact]
    public void Enrichment_request_contains_only_matched_candidates()
    {
        var config = Config(true);
        var state = Create(
        [
            TestData.Item("A", duration: 11),
            TestData.Item("B", duration: 22),
            TestData.Item("C", duration: 33, timestamp: 0)
        ], "tt1", 7, "rs", config: config);
        state.Apply(new ScoreCompleted(Guid.Empty,
            [new ScoredItem(0, 1, true), new ScoredItem(1, 0, false), new ScoredItem(2, 1, true)], []));

        Assert.True(state.TryGetEnrichmentRequest(out var request));
        Assert.NotNull(request);

        Assert.Equal("tt1", request.ImdbId);
        Assert.Equal(7, request.TmdbId);
        Assert.Same(config, request.Config);
        Assert.Equal(2, request.Candidates.Length);
        Assert.Equal(new MovieCandidate(0, "A", DateTimeOffset.FromUnixTimeSeconds(TestData.Aired2024), 11),
            request.Candidates[0]);
        Assert.Equal(new MovieCandidate(2, "C", null, 33), request.Candidates[1]);
    }

    [Fact]
    public void Completed_without_scoring_returns_unscored_releases()
    {
        var state = Create([TestData.Item("Die Bruecke - Der Film", "Film")], ruleSetId: "rs", mediaName: "Die Bruecke");

        var result = state.ToCompleted();

        Assert.Equal(state.SearchId, result.SearchId);
        Assert.Equal(1, result.Total);
        var item = Assert.Single(result.Items);
        Assert.Equal("Die.Bruecke.2024.Der.Film.GERMAN.720p.WEB.h264-FunkArr", item.Title);
        Assert.Equal(0.0, item.Score);
        Assert.Equal("https://v.mp4", item.Url);
    }

    [Fact]
    public void Completed_unscored_falls_back_to_topic_as_media_name()
    {
        var state = Create([TestData.Item("Film - Der Film", "Film")]);

        var result = state.ToCompleted();

        Assert.Equal("Film.2024.Der.Film.GERMAN.720p.WEB.h264-FunkArr", Assert.Single(result.Items).Title);
    }

    [Fact]
    public void Completed_with_scoring_orders_by_score_and_expands_qualities()
    {
        var state = Create(
        [
            TestData.Item("Film - Niedrig", "Film", hd: "https://hd.mp4", url: "https://sd.mp4", duration: 10),
            TestData.Item("Film - Hoch", "Film", duration: 10)
        ], "tt1", 3, "rs", "Film");
        state.Apply(new ScoreCompleted(Guid.Empty,
            [new ScoredItem(0, 0.2, true), new ScoredItem(1, 0.9, true)], []));

        var result = state.ToCompleted();

        Assert.Equal(3, result.Total);
        Assert.Equal(
        [
            "Film.2024.Hoch.GERMAN.720p.WEB.h264-FunkArr",
            "Film.2024.Niedrig.GERMAN.1080p.WEB.h264-FunkArr",
            "Film.2024.Niedrig.GERMAN.720p.WEB.h264-FunkArr"
        ], result.Items.Select(i => i.Title));
        Assert.Equal([0.9, 0.2, 0.2], result.Items.Select(i => i.Score));
        Assert.Equal(new ExternalIdsProbe("tt1", 3), ExternalIdsProbe.From(result.Items[0]));
    }

    [Fact]
    public void Completed_filters_excluded_variants_and_keeps_allowed_ones()
    {
        var state = Create([TestData.Item("Film (OV)", "Film"), TestData.Item("Film", "Film")], mediaName: "Film");

        var excluded = state.ToCompleted();

        Assert.Equal(1, excluded.Total);
        Assert.DoesNotContain(excluded.Items, i => i.Title.Contains(".OV."));

        var allowing = Create([TestData.Item("Film (OV)", "Film"), TestData.Item("Film", "Film")],
            mediaName: "Film", variants: new VariantOptions { OriginalVersion = VariantPolicy.Allow });

        Assert.Equal(2, allowing.ToCompleted().Total);
    }

    [Fact]
    public void Merge_enrichment_adds_trace_for_enriched_candidate()
    {
        var state = Create([TestData.Item("Film - A", "T"), TestData.Item("Film - B", "T")], ruleSetId: "rs", mediaName: "Film");
        state.Apply(new ScoreCompleted(Guid.Empty,
            [new ScoredItem(0, 1, true), new ScoredItem(1, 1, true)],
            [Trace("Film - A", true), Trace("Film - B", true)]));

        state.MergeEnrichmentIntoTraces(
            [new EnrichedMovie(1, "Titel B", 1990, "tt", 1, 0.8f, MatchMethod.YearMatch)]);

        Assert.Equal(new EnrichmentTrace(MatchMethod.TitleMatch, 0f, false, Detail: "no matching movie found"),
            state.ItemTraces[0].EnrichmentTrace);
        Assert.Equal(
            new EnrichmentTrace(MatchMethod.YearMatch, 0.8f, true, ResolvedTitle: "Titel B", ResolvedYear: 1990),
            state.ItemTraces[1].EnrichmentTrace);
    }

    [Fact]
    public void Merge_enrichment_leaves_unmatched_and_unknown_traces_untouched()
    {
        var state = Create([TestData.Item("Film - A", "T"), TestData.Item("Film - B", "T")], ruleSetId: "rs", mediaName: "Film");
        var unmatched = Trace("Film - A", false);
        var unknown = Trace("Not in items", true);
        var unmatchedItem = Trace("Film - B", true);
        state.Apply(new ScoreCompleted(Guid.Empty,
            [new ScoredItem(0, 1, true), new ScoredItem(1, 0, false)], [unmatched, unknown, unmatchedItem]));

        state.MergeEnrichmentIntoTraces([new EnrichedMovie(0, "T", 1, null, null, 1f, MatchMethod.TitleMatch)]);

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
        state.Apply(new ScoreCompleted(Guid.Empty, [new ScoredItem(0, 1, true)], []));

        Assert.Null(state.BuildRecordHistory(DateTimeOffset.UnixEpoch));
    }

    [Fact]
    public void Record_history_counts_matched_and_enriched()
    {
        var now = new DateTimeOffset(2025, 1, 2, 3, 4, 5, TimeSpan.Zero);
        var state = Create([TestData.Item("A"), TestData.Item("B"), TestData.Item("C"), TestData.Item("D"), TestData.Item("E")], "tt1", 1, "rs", "M");
        state.TryGetScoringRequest(out var scoring);
        Assert.NotNull(scoring);
        var traces = new[] { Trace("A", true), Trace("B", true), Trace("C", true), Trace("D", false), Trace("E", false) };
        state.Apply(new ScoreCompleted(scoring.RequestId,
            [new ScoredItem(0, 1, true), new ScoredItem(1, 1, true), new ScoredItem(2, 1, true), new ScoredItem(3, 0, false), new ScoredItem(4, 0, false)], traces));
        state.MergeEnrichmentIntoTraces(
        [
            new EnrichedMovie(0, "A", 2000, null, null, 1f, MatchMethod.TitleMatch),
            new EnrichedMovie(1, "B", 2001, null, null, 1f, MatchMethod.TitleMatch)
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

        state.Apply(new ScoreCompleted(Guid.Empty, [], []));

        Assert.Empty(state.Items);
    }

    [Fact]
    public void Completed_without_any_sources_is_empty()
    {
        var result = Create().ToCompleted();

        Assert.Empty(result.Items);
        Assert.Equal(0, result.Total);
    }

    private sealed record ExternalIdsProbe(string? ImdbId, int? TmdbId)
    {
        public static ExternalIdsProbe From(SearchResultItem item) =>
            new(item.Metadata?.Ids?.ImdbId, item.Metadata?.Ids?.TmdbId);
    }
}
