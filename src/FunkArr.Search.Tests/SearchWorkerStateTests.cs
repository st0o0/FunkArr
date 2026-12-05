using FunkArr.Messages;
using FunkArr.Messages.Enrichment;
using FunkArr.Messages.Mediathek;
using FunkArr.Messages.RuleSet;
using FunkArr.Messages.Search;
using FunkArr.Messages.Shared;
using FunkArr.Search.Workers;

namespace FunkArr.Search.Tests;

public sealed class SearchWorkerStateTests
{
    private static readonly Guid _id = Guid.Parse("11111111-2222-3333-4444-555555555555");

    private static MovieSearchWorkerState Movie(string? query = null, string? imdb = null, int? tmdb = null,
        int? limit = null, int? offset = null)
    {
        var state = MovieSearchWorkerState.From(_id.ToString());
        state.Apply(new SearchMovie(_id, SearchSource.Radarr, query, imdb, tmdb, limit, offset), null!);
        return state;
    }

    private static TvSearchWorkerState Tv(string? query = null, int? tvdb = null, string? imdb = null,
        int? season = null, int? limit = null, int? offset = null)
    {
        var state = TvSearchWorkerState.From(_id.ToString());
        state.Init(new SearchSeries(_id, SearchSource.Sonarr, query, season, null, tvdb, imdb, limit, offset), null!);
        return state;
    }

    // ---- Movie ----

    [Fact]
    public void Movie_apply_command_copies_all_fields()
    {
        var state = Movie("Das Boot", "tt1", 2, 7, 9);

        Assert.Equal(_id, state.SearchId);
        Assert.Null(state.ReplyTo);
        Assert.Equal(SearchSource.Radarr, state.Source);
        Assert.Equal("Das Boot", state.Query);
        Assert.Equal("tt1", state.ImdbId);
        Assert.Equal(2, state.TmdbId);
        Assert.Equal(7, state.Limit);
        Assert.Equal(9, state.Offset);
        Assert.Equal(0, state.Attempt);
        Assert.Empty(state.Items);
    }

    [Fact]
    public void Movie_rule_set_request_requires_external_id()
    {
        Assert.False(Movie("Das Boot").TryGetRuleSetRequest(out var none));
        Assert.Null(none);

        Assert.True(Movie(imdb: "tt1").TryGetRuleSetRequest(out var byImdb));
        Assert.Equal(new ResolveRuleSet(null, new ExternalIds(null, "tt1", null)), byImdb);

        Assert.True(Movie(tmdb: 5).TryGetRuleSetRequest(out var byTmdb));
        Assert.Equal(new ResolveRuleSet(null, new ExternalIds(null, null, 5)), byTmdb);
    }

    [Fact]
    public void Movie_rule_set_request_is_absent_once_resolved()
    {
        var state = Movie(imdb: "tt1");
        state.Apply(new RuleSetResolved("rs", "Topic"));

        Assert.False(state.TryGetRuleSetRequest(out var request));
        Assert.Null(request);
    }

    [Fact]
    public void Movie_attempt_can_be_set_and_reset()
    {
        var state = Movie();

        state.SetAttempt(3);
        Assert.Equal(3, state.Attempt);

        state.ResetAttempt();
        Assert.Equal(0, state.Attempt);
    }

    [Fact]
    public void Movie_query_without_rule_set_uses_query_limit_and_offset()
    {
        var query = Movie("Das Boot", limit: 20, offset: 40).GetMediathekQuery();

        Assert.Equal([new MediathekQueryField(["title", "topic"], "Das Boot")], query.Fields, FieldComparer.Instance);
        Assert.Equal("timestamp", query.SortBy);
        Assert.Equal("desc", query.SortOrder);
        Assert.False(query.Future);
        Assert.Equal(40, query.Offset);
        Assert.Equal(20, query.Size);
        Assert.Equal(3600, query.DurationMin);
        Assert.Null(query.DurationMax);
    }

    [Fact]
    public void Movie_query_uses_defaults_for_missing_limit_and_offset()
    {
        var query = Movie("Das Boot").GetMediathekQuery();

        Assert.Equal(0, query.Offset);
        Assert.Equal(50, query.Size);
    }

    [Fact]
    public void Movie_query_with_rule_set_uses_topic_and_ignores_offset()
    {
        var state = Movie("Das Boot", limit: 5, offset: 40);
        state.Apply(new RuleSetResolved("rs", "Rule Topic"));

        var query = state.GetMediathekQuery();

        Assert.Equal([new MediathekQueryField(["title", "topic"], "Rule Topic")], query.Fields, FieldComparer.Instance);
        Assert.Equal(0, query.Offset);
        Assert.Equal(5, query.Size);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Movie_query_has_no_fields_for_blank_topic(string? text)
    {
        Assert.Empty(Movie(text).GetMediathekQuery().Fields);
    }

    [Fact]
    public void Movie_apply_result_stores_items()
    {
        var state = Movie();
        var items = new[] { TestData.Item("A"), TestData.Item("B") };

        state.Apply(new QueryMediathekCompleted(items, 2));

        Assert.Same(items, state.Items);
    }

    [Fact]
    public void Movie_to_evaluation_carries_state_and_rule_set()
    {
        var state = Movie("Q", "tt1", 2);
        var items = new[] { TestData.Item("A") };
        state.Apply(new QueryMediathekCompleted(items, 1));
        var config = new EnrichmentConfig(true, [], new TitleMatchConfig(0.5f), new AirdateMatchConfig(1),
            new RuntimeMatchConfig(0.1f, RuntimeMode.Filter), new YearMatchConfig(1));
        state.Apply(new RuleSetResolved("rs", "Topic", "Name", config));
        var evaluationId = Guid.NewGuid();

        var evaluation = state.ToEvaluation(evaluationId);

        Assert.Equal(evaluationId, evaluation.SearchId);
        Assert.Equal(SearchSource.Radarr, evaluation.Source);
        Assert.Same(items, evaluation.Items);
        Assert.Equal("tt1", evaluation.ImdbId);
        Assert.Equal(2, evaluation.TmdbId);
        Assert.Equal("rs", evaluation.RuleSetId);
        Assert.Equal("Name", evaluation.MediaName);
        Assert.Same(config, evaluation.Enrichment);
    }

    [Fact]
    public void Movie_to_evaluation_without_rule_set_has_no_rule_set_values()
    {
        var evaluation = Movie("Q").ToEvaluation(Guid.NewGuid());

        Assert.Null(evaluation.RuleSetId);
        Assert.Null(evaluation.MediaName);
        Assert.Null(evaluation.Enrichment);
    }

    [Fact]
    public void Movie_search_completed_uses_evaluation_items()
    {
        var items = new[] { Result("a"), Result("b"), Result("c") };

        var completed = Movie().ToSearchCompleted(new EvaluateMoviesCompleted(Guid.NewGuid(), items, 99));

        Assert.Equal(_id, completed.SearchId);
        Assert.Same(items, completed.Items);
        Assert.Equal(3, completed.Total);
    }

    [Fact]
    public void Movie_empty_completion_has_no_items()
    {
        var completed = Movie().Empty();

        Assert.Equal(_id, completed.SearchId);
        Assert.Empty(completed.Items);
        Assert.Equal(0, completed.Total);
    }

    // ---- Tv ----

    [Fact]
    public void Tv_init_copies_all_fields()
    {
        var state = Tv("Tatort", 4, "tt1", 3, 7, 9);

        Assert.Equal(_id, state.SearchId);
        Assert.Null(state.ReplyTo);
        Assert.Equal(SearchSource.Sonarr, state.Source);
        Assert.Equal("Tatort", state.Query);
        Assert.Equal(4, state.TvdbId);
        Assert.Equal("tt1", state.ImdbId);
        Assert.Equal(3, state.Season);
        Assert.Equal(7, state.Limit);
        Assert.Equal(9, state.Offset);
        Assert.Equal(0, state.Attempt);
        Assert.Empty(state.Items);
    }

    [Fact]
    public void Tv_rule_set_request_requires_external_id()
    {
        Assert.False(Tv("Tatort").TryGetRuleSetRequest(out var none));
        Assert.Null(none);

        Assert.True(Tv(tvdb: 4).TryGetRuleSetRequest(out var byTvdb));
        Assert.Equal(new ResolveRuleSet(null, new ExternalIds(4, null, null)), byTvdb);

        Assert.True(Tv(imdb: "tt1").TryGetRuleSetRequest(out var byImdb));
        Assert.Equal(new ResolveRuleSet(null, new ExternalIds(null, "tt1", null)), byImdb);

        Assert.True(Tv(tvdb: 4, imdb: "tt1").TryGetRuleSetRequest(out var both));
        Assert.Equal(new ResolveRuleSet(null, new ExternalIds(4, "tt1", null)), both);
    }

    [Fact]
    public void Tv_rule_set_request_is_absent_once_resolved()
    {
        var state = Tv(tvdb: 4);
        state.Apply(new RuleSetResolved("rs", "Topic"));

        Assert.False(state.TryGetRuleSetRequest(out var request));
        Assert.Null(request);
    }

    [Fact]
    public void Tv_attempt_can_be_set_and_reset()
    {
        var state = Tv();

        state.SetAttempt(4);
        Assert.Equal(4, state.Attempt);

        state.ResetAttempt();
        Assert.Equal(0, state.Attempt);
    }

    [Fact]
    public void Tv_query_without_rule_set_uses_query_limit_and_offset()
    {
        var query = Tv("Tatort", limit: 20, offset: 40).GetMediathekQuery();

        Assert.Equal([new MediathekQueryField(["topic"], "Tatort")], query.Fields, FieldComparer.Instance);
        Assert.Equal("timestamp", query.SortBy);
        Assert.Equal("desc", query.SortOrder);
        Assert.False(query.Future);
        Assert.Equal(40, query.Offset);
        Assert.Equal(20, query.Size);
        Assert.Equal(300, query.DurationMin);
        Assert.Null(query.DurationMax);
    }

    [Fact]
    public void Tv_query_uses_defaults_for_missing_limit_and_offset()
    {
        var query = Tv("Tatort").GetMediathekQuery();

        Assert.Equal(0, query.Offset);
        Assert.Equal(50, query.Size);
    }

    [Fact]
    public void Tv_query_with_rule_set_uses_topic_and_ignores_offset()
    {
        var state = Tv("Tatort", limit: 5, offset: 40);
        state.Apply(new RuleSetResolved("rs", "Rule Topic"));

        var query = state.GetMediathekQuery();

        Assert.Equal([new MediathekQueryField(["topic"], "Rule Topic")], query.Fields, FieldComparer.Instance);
        Assert.Equal(0, query.Offset);
        Assert.Equal(5, query.Size);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Tv_query_has_no_fields_for_blank_topic(string? text)
    {
        Assert.Empty(Tv(text).GetMediathekQuery().Fields);
    }

    [Fact]
    public void Tv_apply_result_stores_items()
    {
        var state = Tv();
        var items = new[] { TestData.Item("A"), TestData.Item("B") };

        state.Apply(new QueryMediathekCompleted(items, 2));

        Assert.Same(items, state.Items);
    }

    [Fact]
    public void Tv_to_evaluation_carries_state_and_rule_set()
    {
        var state = Tv("Q", 4, "tt1", 3);
        var items = new[] { TestData.Item("A") };
        state.Apply(new QueryMediathekCompleted(items, 1));
        var config = new EnrichmentConfig(true, [], new TitleMatchConfig(0.5f), new AirdateMatchConfig(1),
            new RuntimeMatchConfig(0.1f, RuntimeMode.Filter), new YearMatchConfig(1));
        state.Apply(new RuleSetResolved("rs", "Topic", "Name", config));
        var evaluationId = Guid.NewGuid();

        var evaluation = state.ToEvaluation(evaluationId);

        Assert.Equal(evaluationId, evaluation.SearchId);
        Assert.Equal(SearchSource.Sonarr, evaluation.Source);
        Assert.Same(items, evaluation.Items);
        Assert.Equal(4, evaluation.TvdbId);
        Assert.Equal("tt1", evaluation.ImdbId);
        Assert.Equal(3, evaluation.Season);
        Assert.Equal("rs", evaluation.RuleSetId);
        Assert.Equal("Name", evaluation.MediaName);
        Assert.Same(config, evaluation.Enrichment);
    }

    [Fact]
    public void Tv_to_evaluation_without_rule_set_has_no_rule_set_values()
    {
        var evaluation = Tv("Q").ToEvaluation(Guid.NewGuid());

        Assert.Null(evaluation.RuleSetId);
        Assert.Null(evaluation.MediaName);
        Assert.Null(evaluation.Enrichment);
    }

    [Fact]
    public void Tv_search_completed_uses_evaluation_items()
    {
        var items = new[] { Result("a"), Result("b") };

        var completed = Tv().ToSearchCompleted(new EvaluateSeriesCompleted(Guid.NewGuid(), items, 99));

        Assert.Equal(_id, completed.SearchId);
        Assert.Same(items, completed.Items);
        Assert.Equal(2, completed.Total);
    }

    [Fact]
    public void Tv_empty_completion_has_no_items()
    {
        var completed = Tv().Empty();

        Assert.Equal(_id, completed.SearchId);
        Assert.Empty(completed.Items);
        Assert.Equal(0, completed.Total);
    }

    private static SearchResultItem Result(string title) =>
        new(title, "ARD", "T", "https://u", 1, 1, 720, null, 0.0);

    private sealed class FieldComparer : IEqualityComparer<MediathekQueryField>
    {
        public static readonly FieldComparer Instance = new();

        public bool Equals(MediathekQueryField? x, MediathekQueryField? y) =>
            x is not null && y is not null && x.Query == y.Query && x.Fields.SequenceEqual(y.Fields);

        public int GetHashCode(MediathekQueryField obj) => obj.Query.GetHashCode();
    }
}
