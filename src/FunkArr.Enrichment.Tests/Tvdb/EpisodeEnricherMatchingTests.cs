using FunkArr.Enrichment.Tvdb;
using FunkArr.Messages.Enrichment;
namespace FunkArr.Enrichment.Tests.Tvdb;

public sealed class EpisodeEnricherMatchingTests
{
    private static readonly DateTimeOffset _jan1 = new(2026, 1, 1, 20, 15, 0, TimeSpan.Zero);

    [Fact]
    public void Identical_titles_keep_first_episode_when_runtime_mode_is_tiebreaker()
    {
        TvdbEpisode[] episodes =
        [
            new(1, 1, "Alpha", "2026-01-01", 30),
            new(1, 2, "Alpha", "2026-01-02", 90)
        ];
        var candidates = new[] { new EpisodeCandidate(0, "Alpha", null, null, 5400, null, null) };

        var withoutConfig = Assert.Single(EpisodeEnricher.Resolve(episodes, candidates));
        var withTiebreaker = Assert.Single(EpisodeEnricher.Resolve(episodes, candidates, MakeConfig()));

        Assert.Equal("1", withoutConfig.Episode);
        Assert.Equal(1.0f, withoutConfig.Confidence);
        Assert.Equal("1", withTiebreaker.Episode);
    }

    [Fact]
    public void Runtime_filter_mode_drops_episodes_outside_tolerance()
    {
        TvdbEpisode[] episodes =
        [
            new(1, 1, "Alpha", "2026-01-01", 30),
            new(1, 2, "Alpha", "2026-01-02", 90)
        ];
        var candidates = new[] { new EpisodeCandidate(0, "Alpha", null, null, 5400, null, null) };

        var results = EpisodeEnricher.Resolve(episodes, candidates, MakeConfig(runtimeMode: RuntimeMode.Filter));

        var result = Assert.Single(results);
        Assert.Equal("2", result.Episode);
        Assert.Equal(MatchMethod.TitleMatch, result.Method);
    }

    [Fact]
    public void Runtime_filter_keeps_episode_exactly_at_tolerance_boundary()
    {
        // 100 min = 6000 s, tolerance 0.5 -> allowed diff 3000 s; candidate is 3000 s -> diff exactly 3000.
        // 30 min = 1800 s -> allowed diff 900 s, actual diff 1200 s -> filtered out.
        TvdbEpisode[] episodes =
        [
            new(1, 1, "Alpha", null, 30),
            new(1, 2, "Alpha", null, 100)
        ];
        var candidates = new[] { new EpisodeCandidate(0, "Alpha", null, null, 3000, null, null) };
        var config = MakeConfig(runtimeTolerance: 0.5f, runtimeMode: RuntimeMode.Filter);

        var result = Assert.Single(EpisodeEnricher.Resolve(episodes, candidates, config));

        Assert.Equal("2", result.Episode);
    }

    [Fact]
    public void Runtime_filter_keeps_episodes_without_runtime()
    {
        TvdbEpisode[] episodes =
        [
            new(1, 1, "Alpha", null, 10),
            new(1, 2, "Alpha", null, null)
        ];
        var candidates = new[] { new EpisodeCandidate(0, "Alpha", null, null, 5400, null, null) };

        var result = Assert.Single(
            EpisodeEnricher.Resolve(episodes, candidates, MakeConfig(runtimeMode: RuntimeMode.Filter)));

        Assert.Equal("2", result.Episode);
    }

    [Fact]
    public void Runtime_filter_keeps_episodes_with_zero_runtime()
    {
        TvdbEpisode[] episodes =
        [
            new(1, 1, "Alpha", null, 10),
            new(1, 2, "Alpha", null, 0)
        ];
        var candidates = new[] { new EpisodeCandidate(0, "Alpha", null, null, 5400, null, null) };

        var result = Assert.Single(
            EpisodeEnricher.Resolve(episodes, candidates, MakeConfig(runtimeMode: RuntimeMode.Filter)));

        Assert.Equal("2", result.Episode);
    }

    [Fact]
    public void Runtime_filter_falls_back_to_all_episodes_when_none_fit()
    {
        TvdbEpisode[] episodes =
        [
            new(1, 1, "Alpha", null, 10),
            new(1, 2, "Beta", null, 20)
        ];
        var candidates = new[] { new EpisodeCandidate(0, "Beta", null, null, 5400, null, null) };

        var result = Assert.Single(
            EpisodeEnricher.Resolve(episodes, candidates, MakeConfig(runtimeMode: RuntimeMode.Filter)));

        Assert.Equal("2", result.Episode);
        Assert.Equal("Beta", result.EpisodeName);
    }

    [Fact]
    public void Existing_season_without_episode_does_not_produce_regex_match()
    {
        var candidates = new[]
        {
            new EpisodeCandidate(0, "Unmatchable", null, null, 5400, ExistingSeason: "2026", ExistingEpisode: null)
        };

        var results = EpisodeEnricher.Resolve([new TvdbEpisode(2026, 1, "Nachtschatten", null, 89)], candidates);

        Assert.Empty(results);
    }

    [Fact]
    public void Existing_episode_without_season_does_not_produce_regex_match()
    {
        var candidates = new[]
        {
            new EpisodeCandidate(0, "Unmatchable", null, null, 5400, ExistingSeason: null, ExistingEpisode: "1")
        };

        var results = EpisodeEnricher.Resolve([new TvdbEpisode(2026, 1, "Nachtschatten", null, 89)], candidates);

        Assert.Empty(results);
    }

    [Fact]
    public void Title_similarity_exactly_at_threshold_is_accepted()
    {
        // "abcd" vs "abcf": one substitution out of four characters -> similarity 0.75.
        var candidates = new[] { new EpisodeCandidate(0, "abcd", null, null, 5400, null, null) };

        var result = Assert.Single(EpisodeEnricher.Resolve(
            [new TvdbEpisode(1, 1, "abcf", null, null)], candidates, MakeConfig(titleThreshold: 0.75f)));

        Assert.Equal(0.75f, result.Confidence);
        Assert.Equal(MatchMethod.TitleMatch, result.Method);
    }

    [Fact]
    public void Empty_candidate_title_does_not_match_blank_segments_of_composite_name()
    {
        // Splitting "A -   - B" on " - " yields the blank segment " " which must be skipped.
        TvdbEpisode[] episodes = [new(1, 1, "A -   - B", null, null)];
        var candidates = new[] { new EpisodeCandidate(0, "", null, null, 5400, null, null) };

        var results = EpisodeEnricher.Resolve(episodes, candidates);

        Assert.Empty(results);
    }

    [Fact]
    public void Empty_candidate_title_does_not_match_episodes_without_name()
    {
        TvdbEpisode[] episodes =
        [
            new(1, 1, "", null, null),
            new(1, 2, null, null, null)
        ];
        var candidates = new[] { new EpisodeCandidate(0, "", null, null, 5400, null, null) };

        var results = EpisodeEnricher.Resolve(episodes, candidates);

        Assert.Empty(results);
    }

    [Fact]
    public void BestTitleScore_ignores_episodes_without_name()
    {
        TvdbEpisode[] episodes =
        [
            new(1, 1, "", null, null),
            new(1, 2, null, null, null)
        ];
        var candidate = new EpisodeCandidate(0, "", null, null, 5400, null, null);

        var score = EpisodeEnricher.BestTitleScore(candidate, episodes);

        Assert.Equal(0f, score);
    }

    [Fact]
    public void Title_tie_is_broken_by_runtime_closest_to_candidate_duration()
    {
        TvdbEpisode[] episodes =
        [
            new(1, 1, "abce", null, 30),
            new(1, 2, "abcf", null, 90)
        ];

        var result = Assert.Single(EpisodeEnricher.Resolve(episodes, [TieCandidate()]));

        Assert.Equal("2", result.Episode);
        Assert.Equal("abcf", result.EpisodeName);
        Assert.Equal(0.75f, result.Confidence);
        Assert.Equal(MatchMethod.TitleMatch, result.Method);
    }

    [Fact]
    public void Title_tie_break_skips_episodes_with_null_or_zero_runtime()
    {
        TvdbEpisode[] episodes =
        [
            new(1, 1, "abce", null, null),
            new(1, 2, "abcf", null, 0),
            new(1, 3, "abcg", null, 90)
        ];

        var result = Assert.Single(EpisodeEnricher.Resolve(episodes, [TieCandidate()]));

        Assert.Equal("3", result.Episode);
    }

    [Fact]
    public void Title_tie_keeps_first_episode_when_no_runtime_is_within_tolerance()
    {
        TvdbEpisode[] episodes =
        [
            new(1, 1, "abce", null, 30),
            new(1, 2, "abcf", null, 40)
        ];

        var result = Assert.Single(EpisodeEnricher.Resolve(episodes, [TieCandidate()]));

        Assert.Equal("1", result.Episode);
    }

    [Fact]
    public void Title_tie_break_accepts_runtime_exactly_at_tolerance_boundary()
    {
        // 100 min = 6000 s, tolerance 0.5 -> 3000 s allowed; candidate 3000 s -> diff exactly 3000.
        TvdbEpisode[] episodes =
        [
            new(1, 1, "abce", null, 10),
            new(1, 2, "abcf", null, 100)
        ];
        var candidate = new EpisodeCandidate(0, "abcd", null, null, 3000, null, null);

        var result = Assert.Single(
            EpisodeEnricher.Resolve(episodes, [candidate], MakeConfig(runtimeTolerance: 0.5f)));

        Assert.Equal("2", result.Episode);
    }

    [Fact]
    public void Title_tie_break_prefers_earlier_episode_on_equal_runtime_difference()
    {
        // 80 min and 100 min are both 600 s away from 90 min.
        TvdbEpisode[] episodes =
        [
            new(1, 1, "abcc", null, 10),
            new(1, 2, "abce", null, 80),
            new(1, 3, "abcf", null, 100)
        ];

        var result = Assert.Single(EpisodeEnricher.Resolve(episodes, [TieCandidate()]));

        Assert.Equal("2", result.Episode);
    }

    [Fact]
    public void Title_tie_break_prefers_smaller_runtime_difference_over_earlier_position()
    {
        TvdbEpisode[] episodes =
        [
            new(1, 1, "abcc", null, 10),
            new(1, 2, "abce", null, 100),
            new(1, 3, "abcf", null, 90)
        ];

        var result = Assert.Single(EpisodeEnricher.Resolve(episodes, [TieCandidate()]));

        Assert.Equal("3", result.Episode);
    }

    [Fact]
    public void Exact_title_matches_are_not_runtime_tie_broken()
    {
        TvdbEpisode[] episodes =
        [
            new(1, 1, "Alpha", null, 30),
            new(1, 2, "Alpha", null, 90)
        ];
        var candidate = new EpisodeCandidate(0, "Alpha", null, null, 5400, null, null);

        var result = Assert.Single(EpisodeEnricher.Resolve(episodes, [candidate], MakeConfig()));

        Assert.Equal("1", result.Episode);
    }

    [Fact]
    public void Tie_break_ignores_episodes_without_name_when_collecting_ties()
    {
        TvdbEpisode[] episodes =
        [
            new(1, 1, "abce", null, 30),
            new(1, 2, null, null, 90),
            new(1, 3, "abcf", null, 90)
        ];

        var result = Assert.Single(EpisodeEnricher.Resolve(episodes, [TieCandidate()]));

        Assert.Equal("3", result.Episode);
    }

    [Fact]
    public void Airdate_exactly_at_tolerance_matches_with_minimum_confidence()
    {
        TvdbEpisode[] episodes = [new(1, 1, "Nachtschatten", "2026-01-01", null)];
        var candidate = new EpisodeCandidate(0, "Other", null, _jan1.AddDays(2), 5400, null, null);
        var config = MakeConfig(methods: [EnrichmentMethod.Airdate], airdateTolerance: 2, minTitleAffinity: 0f);

        var result = Assert.Single(EpisodeEnricher.Resolve(episodes, [candidate], config));

        Assert.Equal("Nachtschatten", result.EpisodeName);
        Assert.Equal(0.1f, result.Confidence);
        Assert.Equal(MatchMethod.AirdateMatch, result.Method);
    }

    [Fact]
    public void Airdate_one_day_off_scales_confidence_by_tolerance()
    {
        TvdbEpisode[] episodes = [new(1, 1, "Nachtschatten", "2026-01-01", null)];
        var candidate = new EpisodeCandidate(0, "Other", null, _jan1.AddDays(1), 5400, null, null);
        var config = MakeConfig(methods: [EnrichmentMethod.Airdate], airdateTolerance: 7, minTitleAffinity: 0f);

        var result = Assert.Single(EpisodeEnricher.Resolve(episodes, [candidate], config));

        Assert.Equal(1.0f - 1.0f / 7.0f, result.Confidence, 0.0001f);
    }

    [Fact]
    public void Airdate_with_zero_tolerance_matches_same_day_with_full_confidence()
    {
        TvdbEpisode[] episodes =
        [
            new(1, 1, "Nachtschatten", "2026-01-01", null),
            new(1, 2, "Sashimi Spezial", "2026-01-02", null)
        ];
        var candidate = new EpisodeCandidate(0, "Other", null, _jan1, 5400, null, null);
        var config = MakeConfig(methods: [EnrichmentMethod.Airdate], airdateTolerance: 0, minTitleAffinity: 0f);

        var result = Assert.Single(EpisodeEnricher.Resolve(episodes, [candidate], config));

        Assert.Equal("1", result.Episode);
        Assert.Equal(1.0f, result.Confidence);
    }

    [Fact]
    public void Airdate_with_zero_tolerance_rejects_other_day()
    {
        TvdbEpisode[] episodes = [new(1, 2, "Sashimi Spezial", "2026-01-02", null)];
        var candidate = new EpisodeCandidate(0, "Other", null, _jan1, 5400, null, null);
        var config = MakeConfig(methods: [EnrichmentMethod.Airdate], airdateTolerance: 0, minTitleAffinity: 0f);

        Assert.Empty(EpisodeEnricher.Resolve(episodes, [candidate], config));
    }

    [Fact]
    public void Airdate_picks_closest_episode_regardless_of_position()
    {
        TvdbEpisode[] episodes =
        [
            new(1, 1, "Far", "2026-01-04", null),
            new(1, 2, "Near", "2026-01-02", null)
        ];
        var candidate = new EpisodeCandidate(0, "Other", null, _jan1, 5400, null, null);
        var config = MakeConfig(methods: [EnrichmentMethod.Airdate], minTitleAffinity: 0f);

        var result = Assert.Single(EpisodeEnricher.Resolve(episodes, [candidate], config));

        Assert.Equal("2", result.Episode);
        Assert.Equal("Near", result.EpisodeName);
    }

    [Fact]
    public void Airdate_keeps_first_episode_on_equal_distance()
    {
        TvdbEpisode[] episodes =
        [
            new(1, 1, "First", "2026-01-02", null),
            new(1, 2, "Second", "2026-01-02", null)
        ];
        var candidate = new EpisodeCandidate(0, "Other", null, _jan1, 5400, null, null);
        var config = MakeConfig(methods: [EnrichmentMethod.Airdate], minTitleAffinity: 0f);

        var result = Assert.Single(EpisodeEnricher.Resolve(episodes, [candidate], config));

        Assert.Equal("1", result.Episode);
        Assert.Equal("First", result.EpisodeName);
    }

    [Fact]
    public void Airdate_match_with_unnamed_episode_returns_empty_name()
    {
        TvdbEpisode[] episodes = [new(3, 4, null, "2026-01-01", null)];
        var candidate = new EpisodeCandidate(0, "Other", null, _jan1, 5400, null, null);
        var config = MakeConfig(methods: [EnrichmentMethod.Airdate], minTitleAffinity: 0f);

        var result = Assert.Single(EpisodeEnricher.Resolve(episodes, [candidate], config));

        Assert.Equal("3", result.Season);
        Assert.Equal("4", result.Episode);
        Assert.Equal("", result.EpisodeName);
    }

    [Fact]
    public void Airdate_skips_episodes_with_unparseable_air_date()
    {
        // With a huge tolerance a default(DateOnly) episode would otherwise be "within" range.
        TvdbEpisode[] episodes =
        [
            new(1, 1, "Broken", "2026/01/01", null),
            new(1, 2, "NoDate", null, null)
        ];
        var candidate = new EpisodeCandidate(0, "Other", null, _jan1, 5400, null, null);
        var config = MakeConfig(
            methods: [EnrichmentMethod.Airdate], airdateTolerance: 1_000_000, minTitleAffinity: 0f);

        Assert.Empty(EpisodeEnricher.Resolve(episodes, [candidate], config));
    }

    [Fact]
    public void Airdate_guard_accepts_title_affinity_exactly_at_minimum()
    {
        // "abcd" vs "abcf" -> similarity 0.75, equal to the configured minimum.
        TvdbEpisode[] episodes = [new(1, 1, "abcf", "2026-01-01", null)];
        var candidate = new EpisodeCandidate(0, "abcd", null, _jan1, 5400, null, null);
        var config = MakeConfig(methods: [EnrichmentMethod.Airdate], minTitleAffinity: 0.75f);

        var result = Assert.Single(EpisodeEnricher.Resolve(episodes, [candidate], config));

        Assert.Equal(MatchMethod.AirdateMatch, result.Method);
        Assert.Equal("abcf", result.EpisodeName);
    }

    [Fact]
    public void Airdate_guard_rejects_title_affinity_just_below_minimum()
    {
        TvdbEpisode[] episodes = [new(1, 1, "abcf", "2026-01-01", null)];
        var candidate = new EpisodeCandidate(0, "abcd", null, _jan1, 5400, null, null);
        var config = MakeConfig(methods: [EnrichmentMethod.Airdate], minTitleAffinity: 0.76f);

        Assert.Empty(EpisodeEnricher.Resolve(episodes, [candidate], config));
    }

    private static EpisodeCandidate TieCandidate() =>
        new(0, "abcd", null, null, 5400, null, null);

    private static EnrichmentConfig MakeConfig(
        EnrichmentMethod[]? methods = null,
        float titleThreshold = 0.7f,
        int airdateTolerance = 7,
        float runtimeTolerance = 0.35f,
        RuntimeMode runtimeMode = RuntimeMode.Tiebreaker,
        float minTitleAffinity = 0.3f) =>
        new(true,
            methods ?? [EnrichmentMethod.Title, EnrichmentMethod.Airdate],
            new TitleMatchConfig(titleThreshold),
            new AirdateMatchConfig(airdateTolerance, minTitleAffinity),
            new RuntimeMatchConfig(runtimeTolerance, runtimeMode),
            new YearMatchConfig(1));

    [Fact]
    public void Episode_name_with_trailing_separator_is_compared_as_a_whole()
    {
        // The separator leaves a single segment, which must not be treated as a split title: the whole name
        // "Alpha -" (similarity 5/7 to "Alpha") is used, not the bare segment "Alpha" (similarity 1).
        TvdbEpisode[] episodes = [new(1, 1, "Alpha - ", null, 30)];
        var candidates = new[] { new EpisodeCandidate(0, "Alpha", null, null, 1800, null, null) };

        var result = Assert.Single(EpisodeEnricher.Resolve(episodes, candidates));

        Assert.Equal("1", result.Episode);
        Assert.Equal(1.0f - 2f / 7, result.Confidence);
        Assert.Equal(MatchMethod.TitleMatch, result.Method);
    }
}
