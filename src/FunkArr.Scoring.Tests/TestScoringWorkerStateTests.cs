using Akka.Actor;
using FunkArr.Messages;
using FunkArr.Messages.Enrichment;
using FunkArr.Messages.Scoring;
using FunkArr.Messages.Scoring.History;

namespace FunkArr.Scoring.Tests;

public sealed class TestScoringWorkerStateTests
{
    private static readonly EnrichmentConfig _enrichmentConfig = new(
        true, [EnrichmentMethod.Title], new TitleMatchConfig(0.8f), new AirdateMatchConfig(2),
        new RuntimeMatchConfig(0.1f, RuntimeMode.Filter), new YearMatchConfig(1));

    private static TestScoringWorkerState Applied(
        MediaType? mediaType = null, int? tvdb = null, int? tmdb = null, string? imdb = null,
        EnrichmentConfig? config = null)
    {
        var state = TestScoringWorkerState.Empty;
        state.Apply(
            new TestScoreWithEnrichment(
                Guid.NewGuid(), new MatchingConfig("rs", 0.5f, []), [], mediaType, tvdb, tmdb, imdb, config),
            ActorRefs.Nobody);
        return state;
    }

    private static ItemTrace Trace(string title, bool matched, long timestamp, int duration,
        TracedIdentification? identification = null) =>
        new(new ScoreCandidate(title, "T", "C", duration, 720, null, timestamp),
            matched, matched ? 0.9 : 0.0, matched ? "r1" : null, identification, []);

    [Fact]
    public void Empty_returns_independent_instances()
    {
        Assert.NotSame(TestScoringWorkerState.Empty, TestScoringWorkerState.Empty);
    }

    [Fact]
    public void HasEnrichmentConfig_reflects_request()
    {
        Assert.True(Applied(config: _enrichmentConfig).HasEnrichmentConfig());
        Assert.False(Applied().HasEnrichmentConfig());
    }

    [Theory]
    [InlineData(MediaType.Show, 5, true)]
    [InlineData(MediaType.Show, null, false)]
    [InlineData(MediaType.Movie, 5, false)]
    [InlineData(null, 5, false)]
    public void IsShowWithTvdb_requires_show_and_tvdb_id(MediaType? mediaType, int? tvdb, bool expected) =>
        Assert.Equal(expected, Applied(mediaType, tvdb).IsShowWithTvdb());

    [Theory]
    [InlineData(MediaType.Movie, 7, null, true)]
    [InlineData(MediaType.Movie, null, "tt1", true)]
    [InlineData(MediaType.Movie, 7, "tt1", true)]
    [InlineData(MediaType.Movie, null, null, false)]
    [InlineData(MediaType.Show, 7, null, false)]
    [InlineData(MediaType.Show, null, "tt1", false)]
    [InlineData(null, 7, "tt1", false)]
    public void IsMovieWithExternalId_requires_movie_and_any_external_id(
        MediaType? mediaType, int? tmdb, string? imdb, bool expected) =>
        Assert.Equal(expected, Applied(mediaType, tmdb: tmdb, imdb: imdb).IsMovieWithExternalId());

    [Fact]
    public void BuildEpisodeCandidates_maps_only_matched_traces_with_compact_indices()
    {
        var state = Applied();
        ItemTrace[] traces =
        [
            Trace("skip", false, 1700000000, 10),
            Trace("first", true, 1700000000, 3000, new TracedIdentification("01", "02", "Constructed")),
            Trace("second", true, 0, 2700),
            Trace("negative", true, -1, 60, new TracedIdentification(null, null, null)),
            Trace("skip2", false, 0, 10),
        ];

        var result = state.BuildEpisodeCandidates(traces);

        Assert.Equal(
        [
            (1, new EpisodeCandidate(0, "first", "Constructed",
                DateTimeOffset.FromUnixTimeSeconds(1700000000), 3000, "01", "02")),
            (2, new EpisodeCandidate(1, "second", null, null, 2700, null, null)),
            (3, new EpisodeCandidate(2, "negative", null, null, 60, null, null))
        ], result);
    }

    [Fact]
    public void BuildEpisodeCandidates_with_no_matches_is_empty() =>
        Assert.Empty(Applied().BuildEpisodeCandidates([Trace("x", false, 5, 1)]));

    [Fact]
    public void BuildMovieCandidates_maps_only_matched_traces_with_compact_indices()
    {
        var state = Applied();
        ItemTrace[] traces =
        [
            Trace("skip", false, 1700000000, 10),
            Trace("first", true, 1700000000, 3000),
            Trace("second", true, 0, 2700),
            Trace("negative", true, -1, 60),
        ];

        var result = state.BuildMovieCandidates(traces);

        Assert.Equal(
        [
            (1, new MovieCandidate(0, "first", DateTimeOffset.FromUnixTimeSeconds(1700000000), 3000)),
            (2, new MovieCandidate(1, "second", null, 2700)),
            (3, new MovieCandidate(2, "negative", null, 60))
        ], result);
    }

    [Fact]
    public void BuildMovieCandidates_with_no_matches_is_empty() =>
        Assert.Empty(Applied().BuildMovieCandidates([Trace("x", false, 5, 1)]));

    [Fact]
    public void BuildEpisodeEnrichRequest_carries_tvdb_id_candidates_and_config()
    {
        var state = Applied(MediaType.Show, tvdb: 42, config: _enrichmentConfig);
        var candidates = new List<(int, EpisodeCandidate)>
        {
            (4, new EpisodeCandidate(0, "a", null, null, 1, null, null)),
            (9, new EpisodeCandidate(1, "b", null, null, 2, null, null))
        };

        var request = state.BuildEpisodeEnrichRequest(candidates);

        Assert.Equal(42, request.TvdbId);
        Assert.Null(request.Season);
        Assert.Equal(candidates.Select(c => c.Item2), request.Candidates);
        Assert.Same(_enrichmentConfig, request.Config);
    }

    [Fact]
    public void BuildMovieEnrichRequest_carries_ids_candidates_and_config()
    {
        var state = Applied(MediaType.Movie, tmdb: 11, imdb: "tt99", config: _enrichmentConfig);
        var candidates = new List<(int, MovieCandidate)>
        {
            (2, new MovieCandidate(0, "a", null, 1)),
            (3, new MovieCandidate(1, "b", null, 2))
        };

        var request = state.BuildMovieEnrichRequest(candidates);

        Assert.Equal("tt99", request.ImdbId);
        Assert.Equal(11, request.TmdbId);
        Assert.Equal(candidates.Select(c => c.Item2), request.Candidates);
        Assert.Same(_enrichmentConfig, request.Config);
    }

    [Fact]
    public void MergeEpisodeEnrichment_sets_trace_for_enriched_and_missing_matches_only()
    {
        var state = Applied();
        var unmatched = Trace("skip", false, 0, 1);
        var found = Trace("found", true, 0, 1);
        var missing = Trace("missing", true, 0, 1);
        ItemTrace[] traces = [unmatched, found, missing];
        var matched = state.BuildEpisodeCandidates(traces);
        var completed = new EnrichEpisodesCompleted(
            [new EnrichedEpisode(0, "03", "07", "Name", 0.75f, MatchMethod.AirdateMatch)]);

        var result = state.MergeEpisodeEnrichment(completed, traces, matched);

        Assert.NotSame(traces, result);
        Assert.Same(unmatched, result[0]);
        Assert.Equal(
            new EnrichmentTrace(MatchMethod.AirdateMatch, 0.75f, true, "03", "07", "Name"),
            result[1].EnrichmentTrace);
        Assert.Equal(
            new EnrichmentTrace(MatchMethod.TitleMatch, 0f, false, Detail: "no matching episode found"),
            result[2].EnrichmentTrace);
        Assert.Null(found.EnrichmentTrace);
        Assert.Null(traces[1].EnrichmentTrace);
        Assert.Null(traces[2].EnrichmentTrace);
    }

    [Fact]
    public void MergeMovieEnrichment_sets_trace_for_enriched_and_missing_matches_only()
    {
        var state = Applied();
        var unmatched = Trace("skip", false, 0, 1);
        var found = Trace("found", true, 0, 1);
        var missing = Trace("missing", true, 0, 1);
        ItemTrace[] traces = [unmatched, found, missing];
        var matched = state.BuildMovieCandidates(traces);
        var completed = new EnrichMoviesCompleted(
            [new EnrichedMovie(0, "Movie Title", 1999, "tt1", 5, 0.5f, MatchMethod.YearMatch)]);

        var result = state.MergeMovieEnrichment(completed, traces, matched);

        Assert.NotSame(traces, result);
        Assert.Same(unmatched, result[0]);
        Assert.Equal(
            new EnrichmentTrace(MatchMethod.YearMatch, 0.5f, true, ResolvedTitle: "Movie Title", ResolvedYear: 1999),
            result[1].EnrichmentTrace);
        Assert.Equal(
            new EnrichmentTrace(MatchMethod.TitleMatch, 0f, false, Detail: "no matching movie found"),
            result[2].EnrichmentTrace);
        Assert.Null(traces[1].EnrichmentTrace);
        Assert.Null(traces[2].EnrichmentTrace);
    }
}
