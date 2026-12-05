using FunkArr.Messages;
using FunkArr.Messages.Enrichment;
using FunkArr.RuleSet.DiskModel;

namespace FunkArr.RuleSet.Tests;

public sealed class RuleSetMergerMergeTests
{
    private static DiskRuleSet Merge(DiskRuleSet community, DiskRuleSet local)
    {
        var result = RuleSetMerger.Resolve(community, local);
        Assert.NotNull(result);
        return result;
    }

    // --- top-level members ---

    [Fact]
    public void Merge_uses_community_topic_and_not_local_topic()
    {
        var result = Merge(new DiskRuleSet { Topic = "Community" }, new DiskRuleSet { Topic = "Local" });

        Assert.Equal("Community", result.Topic);
    }

    [Fact]
    public void Merge_confidence_local_wins_over_community()
    {
        var result = Merge(new DiskRuleSet { Confidence = 0.4f }, new DiskRuleSet { Confidence = 0.9f });

        Assert.Equal(0.9f, result.Confidence);
    }

    [Fact]
    public void Merge_confidence_falls_back_to_community_when_local_missing()
    {
        var result = Merge(new DiskRuleSet { Confidence = 0.4f }, new DiskRuleSet());

        Assert.Equal(0.4f, result.Confidence);
    }

    [Fact]
    public void Merge_confidence_uses_local_when_community_missing()
    {
        var result = Merge(new DiskRuleSet(), new DiskRuleSet { Confidence = 0.9f });

        Assert.Equal(0.9f, result.Confidence);
    }

    [Fact]
    public void Merge_confidence_null_when_both_missing()
    {
        var result = Merge(new DiskRuleSet(), new DiskRuleSet());

        Assert.Null(result.Confidence);
    }

    [Fact]
    public void Merge_result_is_not_standalone_and_has_no_disable_list()
    {
        var result = Merge(
            new DiskRuleSet { Topic = "T" },
            new DiskRuleSet { Topic = "T", Disable = ["x"] });

        Assert.False(result.Standalone);
        Assert.Null(result.Disable);
    }

    // --- rules ---

    [Fact]
    public void Merge_rules_community_null_uses_local_rules()
    {
        var result = Merge(
            new DiskRuleSet { Rules = null },
            new DiskRuleSet { Rules = [new DiskRule { Id = "l1", Priority = 1 }] });

        Assert.NotNull(result.Rules);
        Assert.Equal(["l1"], result.Rules.Select(r => r.Id));
    }

    [Fact]
    public void Merge_rules_local_null_keeps_community_rules()
    {
        var result = Merge(
            new DiskRuleSet { Rules = [new DiskRule { Id = "c1", Priority = 1 }] },
            new DiskRuleSet { Rules = null });

        Assert.NotNull(result.Rules);
        Assert.Equal(["c1"], result.Rules.Select(r => r.Id));
    }

    [Fact]
    public void Merge_rules_are_sorted_by_priority_ascending()
    {
        var result = Merge(
            new DiskRuleSet
            {
                Rules =
                [
                    new DiskRule { Id = "c-high", Priority = 30 },
                    new DiskRule { Id = "c-low", Priority = 10 }
                ]
            },
            new DiskRuleSet
            {
                Rules =
                [
                    new DiskRule { Id = "l-mid", Priority = 20 },
                    new DiskRule { Id = "l-first", Priority = 5 }
                ]
            });

        Assert.NotNull(result.Rules);
        Assert.Equal(["l-first", "c-low", "l-mid", "c-high"], result.Rules.Select(r => r.Id));
    }

    [Fact]
    public void Merge_replaced_rule_appears_exactly_once_with_local_content()
    {
        var result = Merge(
            new DiskRuleSet
            {
                Rules =
                [
                    new DiskRule { Id = "shared", Priority = 1, Strategy = "itemTitleExact" },
                    new DiskRule { Id = "other", Priority = 2 }
                ]
            },
            new DiskRuleSet
            {
                Rules = [new DiskRule { Id = "shared", Priority = 3, Strategy = "itemTitleIncludes" }]
            });

        Assert.NotNull(result.Rules);
        Assert.Equal(["other", "shared"], result.Rules.Select(r => r.Id));
        Assert.Equal("itemTitleIncludes", result.Rules[1].Strategy);
        Assert.Equal(3, result.Rules[1].Priority);
    }

    [Fact]
    public void Merge_disable_removes_community_rule_even_when_local_has_same_id()
    {
        var result = Merge(
            new DiskRuleSet { Rules = [new DiskRule { Id = "gone", Priority = 1 }, new DiskRule { Id = "kept", Priority = 2 }] },
            new DiskRuleSet { Disable = ["gone"], Rules = [new DiskRule { Id = "gone", Priority = 3 }] });

        Assert.NotNull(result.Rules);
        Assert.Equal(["kept", "gone"], result.Rules.Select(r => r.Id));
        Assert.Equal(3, result.Rules[1].Priority);
    }

    [Fact]
    public void Merge_disable_is_case_sensitive()
    {
        var result = Merge(
            new DiskRuleSet { Rules = [new DiskRule { Id = "Rule", Priority = 1 }] },
            new DiskRuleSet { Disable = ["rule"], Rules = [] });

        Assert.NotNull(result.Rules);
        Assert.Equal(["Rule"], result.Rules.Select(r => r.Id));
    }

    [Fact]
    public void Merge_empty_disable_list_removes_nothing()
    {
        var result = Merge(
            new DiskRuleSet { Rules = [new DiskRule { Id = "a", Priority = 1 }] },
            new DiskRuleSet { Disable = [], Rules = [] });

        Assert.NotNull(result.Rules);
        Assert.Equal(["a"], result.Rules.Select(r => r.Id));
    }

    // --- aliases ---

    [Fact]
    public void Merge_aliases_are_unioned_without_duplicates()
    {
        var result = Merge(
            new DiskRuleSet { Aliases = ["A", "B"] },
            new DiskRuleSet { Aliases = ["B", "C"] });

        Assert.Equal(["A", "B", "C"], result.Aliases);
    }

    [Fact]
    public void Merge_aliases_are_case_sensitive()
    {
        var result = Merge(
            new DiskRuleSet { Aliases = ["a"] },
            new DiskRuleSet { Aliases = ["A"] });

        Assert.Equal(["a", "A"], result.Aliases);
    }

    [Fact]
    public void Merge_aliases_community_only()
    {
        var result = Merge(new DiskRuleSet { Aliases = ["A"] }, new DiskRuleSet { Aliases = null });

        Assert.Equal(["A"], result.Aliases);
    }

    [Fact]
    public void Merge_aliases_local_only()
    {
        var result = Merge(new DiskRuleSet { Aliases = null }, new DiskRuleSet { Aliases = ["L"] });

        Assert.Equal(["L"], result.Aliases);
    }

    [Fact]
    public void Merge_aliases_community_non_empty_local_empty()
    {
        var result = Merge(new DiskRuleSet { Aliases = ["A"] }, new DiskRuleSet { Aliases = [] });

        Assert.Equal(["A"], result.Aliases);
    }

    [Fact]
    public void Merge_aliases_community_empty_local_non_empty()
    {
        var result = Merge(new DiskRuleSet { Aliases = [] }, new DiskRuleSet { Aliases = ["L"] });

        Assert.Equal(["L"], result.Aliases);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, true)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public void Merge_aliases_null_when_both_sides_null_or_empty(bool communityEmpty, bool localEmpty)
    {
        var result = Merge(
            new DiskRuleSet { Aliases = communityEmpty ? [] : null },
            new DiskRuleSet { Aliases = localEmpty ? [] : null });

        Assert.Null(result.Aliases);
    }

    // --- media ---

    [Fact]
    public void Merge_media_community_only_is_kept()
    {
        var media = new DiskMedia { Name = "N", Type = MediaType.Movie, TvdbId = 1, ImdbId = "tt1", TmdbId = 2 };

        var result = Merge(new DiskRuleSet { Media = media }, new DiskRuleSet { Media = null });

        Assert.Same(media, result.Media);
    }

    [Fact]
    public void Merge_media_local_only_is_kept()
    {
        var media = new DiskMedia { Name = "N", Type = MediaType.Movie, TvdbId = 1, ImdbId = "tt1", TmdbId = 2 };

        var result = Merge(new DiskRuleSet { Media = null }, new DiskRuleSet { Media = media });

        Assert.Same(media, result.Media);
    }

    [Fact]
    public void Merge_media_null_when_both_null()
    {
        var result = Merge(new DiskRuleSet { Media = null }, new DiskRuleSet { Media = null });

        Assert.Null(result.Media);
    }

    [Fact]
    public void Merge_media_local_values_win_for_every_field()
    {
        var result = Merge(
            new DiskRuleSet
            {
                Media = new DiskMedia { Name = "C", Type = MediaType.Show, TvdbId = 1, ImdbId = "ttC", TmdbId = 2 }
            },
            new DiskRuleSet
            {
                Media = new DiskMedia { Name = "L", Type = MediaType.Movie, TvdbId = 10, ImdbId = "ttL", TmdbId = 20 }
            });

        Assert.NotNull(result.Media);
        Assert.Equal("L", result.Media.Name);
        Assert.Equal(MediaType.Movie, result.Media.Type);
        Assert.Equal(10, result.Media.TvdbId);
        Assert.Equal("ttL", result.Media.ImdbId);
        Assert.Equal(20, result.Media.TmdbId);
    }

    [Fact]
    public void Merge_media_falls_back_to_community_for_every_missing_local_field()
    {
        var result = Merge(
            new DiskRuleSet
            {
                Media = new DiskMedia { Name = "C", Type = MediaType.Movie, TvdbId = 1, ImdbId = "ttC", TmdbId = 2 }
            },
            new DiskRuleSet { Media = new DiskMedia() });

        Assert.NotNull(result.Media);
        Assert.Equal("C", result.Media.Name);
        Assert.Equal(MediaType.Movie, result.Media.Type);
        Assert.Equal(1, result.Media.TvdbId);
        Assert.Equal("ttC", result.Media.ImdbId);
        Assert.Equal(2, result.Media.TmdbId);
    }

    [Fact]
    public void Merge_media_uses_local_fields_when_community_fields_missing()
    {
        var result = Merge(
            new DiskRuleSet { Media = new DiskMedia() },
            new DiskRuleSet
            {
                Media = new DiskMedia { Name = "L", Type = MediaType.Show, TvdbId = 10, ImdbId = "ttL", TmdbId = 20 }
            });

        Assert.NotNull(result.Media);
        Assert.Equal("L", result.Media.Name);
        Assert.Equal(MediaType.Show, result.Media.Type);
        Assert.Equal(10, result.Media.TvdbId);
        Assert.Equal("ttL", result.Media.ImdbId);
        Assert.Equal(20, result.Media.TmdbId);
    }

    // --- enrichment ---

    [Fact]
    public void Merge_enrichment_community_only_is_kept()
    {
        var enrichment = new DiskEnrichment { Enabled = false };

        var result = Merge(new DiskRuleSet { Enrichment = enrichment }, new DiskRuleSet { Enrichment = null });

        Assert.Same(enrichment, result.Enrichment);
    }

    [Fact]
    public void Merge_enrichment_local_only_is_kept()
    {
        var enrichment = new DiskEnrichment { Enabled = false };

        var result = Merge(new DiskRuleSet { Enrichment = null }, new DiskRuleSet { Enrichment = enrichment });

        Assert.Same(enrichment, result.Enrichment);
    }

    [Fact]
    public void Merge_enrichment_null_when_both_null()
    {
        var result = Merge(new DiskRuleSet { Enrichment = null }, new DiskRuleSet { Enrichment = null });

        Assert.Null(result.Enrichment);
    }

    private static DiskEnrichment FullEnrichment(
        bool enabled, EnrichmentMethod method, float titleThreshold, int airTol, float airAff, float rtTol,
        RuntimeMode mode, int yearTol) => new()
        {
            Enabled = enabled,
            Methods = [method],
            Title = new DiskTitleMatch { Threshold = titleThreshold },
            Airdate = new DiskAirdateMatch { Tolerance = airTol, MinTitleAffinity = airAff },
            Runtime = new DiskRuntimeMatch { Tolerance = rtTol, Mode = mode },
            Year = new DiskYearMatch { Tolerance = yearTol }
        };

    [Fact]
    public void Merge_enrichment_local_values_win_for_every_field()
    {
        var result = Merge(
            new DiskRuleSet { Enrichment = FullEnrichment(true, EnrichmentMethod.Title, 0.1f, 1, 0.2f, 0.3f, RuntimeMode.Filter, 4) },
            new DiskRuleSet { Enrichment = FullEnrichment(false, EnrichmentMethod.Airdate, 0.5f, 6, 0.7f, 0.8f, RuntimeMode.Tiebreaker, 9) });

        var e = result.Enrichment;
        Assert.NotNull(e);
        Assert.False(e.Enabled);
        Assert.Equal([EnrichmentMethod.Airdate], e.Methods);
        Assert.Equal(0.5f, e.Title?.Threshold);
        Assert.Equal(6, e.Airdate?.Tolerance);
        Assert.Equal(0.7f, e.Airdate?.MinTitleAffinity);
        Assert.Equal(0.8f, e.Runtime?.Tolerance);
        Assert.Equal(RuntimeMode.Tiebreaker, e.Runtime?.Mode);
        Assert.Equal(9, e.Year?.Tolerance);
    }

    [Fact]
    public void Merge_enrichment_local_empty_sub_sections_fall_back_to_community_values()
    {
        var result = Merge(
            new DiskRuleSet { Enrichment = FullEnrichment(true, EnrichmentMethod.Title, 0.1f, 1, 0.2f, 0.3f, RuntimeMode.Filter, 4) },
            new DiskRuleSet
            {
                Enrichment = new DiskEnrichment
                {
                    Title = new DiskTitleMatch(),
                    Airdate = new DiskAirdateMatch(),
                    Runtime = new DiskRuntimeMatch(),
                    Year = new DiskYearMatch()
                }
            });

        var e = result.Enrichment;
        Assert.NotNull(e);
        Assert.True(e.Enabled);
        Assert.Equal([EnrichmentMethod.Title], e.Methods);
        Assert.Equal(0.1f, e.Title?.Threshold);
        Assert.Equal(1, e.Airdate?.Tolerance);
        Assert.Equal(0.2f, e.Airdate?.MinTitleAffinity);
        Assert.Equal(0.3f, e.Runtime?.Tolerance);
        Assert.Equal(RuntimeMode.Filter, e.Runtime?.Mode);
        Assert.Equal(4, e.Year?.Tolerance);
    }

    [Fact]
    public void Merge_enrichment_local_null_sub_sections_keep_community_sections()
    {
        var community = FullEnrichment(true, EnrichmentMethod.Title, 0.1f, 1, 0.2f, 0.3f, RuntimeMode.Filter, 4);

        var result = Merge(
            new DiskRuleSet { Enrichment = community },
            new DiskRuleSet { Enrichment = new DiskEnrichment() });

        var e = result.Enrichment;
        Assert.NotNull(e);
        Assert.Same(community.Title, e.Title);
        Assert.Same(community.Airdate, e.Airdate);
        Assert.Same(community.Runtime, e.Runtime);
        Assert.Same(community.Year, e.Year);
        Assert.Equal(true, e.Enabled);
        Assert.Same(community.Methods, e.Methods);
    }

    [Fact]
    public void Merge_enrichment_local_sub_sections_over_missing_community_sections()
    {
        var result = Merge(
            new DiskRuleSet { Enrichment = new DiskEnrichment() },
            new DiskRuleSet { Enrichment = FullEnrichment(false, EnrichmentMethod.Airdate, 0.5f, 6, 0.7f, 0.8f, RuntimeMode.Tiebreaker, 9) });

        var e = result.Enrichment;
        Assert.NotNull(e);
        Assert.Equal(0.5f, e.Title?.Threshold);
        Assert.Equal(6, e.Airdate?.Tolerance);
        Assert.Equal(0.7f, e.Airdate?.MinTitleAffinity);
        Assert.Equal(0.8f, e.Runtime?.Tolerance);
        Assert.Equal(RuntimeMode.Tiebreaker, e.Runtime?.Mode);
        Assert.Equal(9, e.Year?.Tolerance);
    }

    [Fact]
    public void Merge_enrichment_partial_local_airdate_keeps_community_other_field()
    {
        var result = Merge(
            new DiskRuleSet { Enrichment = FullEnrichment(true, EnrichmentMethod.Title, 0.1f, 1, 0.2f, 0.3f, RuntimeMode.Filter, 4) },
            new DiskRuleSet { Enrichment = new DiskEnrichment { Airdate = new DiskAirdateMatch { Tolerance = 5 } } });

        Assert.Equal(5, result.Enrichment?.Airdate?.Tolerance);
        Assert.Equal(0.2f, result.Enrichment?.Airdate?.MinTitleAffinity);
    }

    [Fact]
    public void Merge_enrichment_partial_local_runtime_keeps_community_other_field()
    {
        var result = Merge(
            new DiskRuleSet { Enrichment = FullEnrichment(true, EnrichmentMethod.Title, 0.1f, 1, 0.2f, 0.3f, RuntimeMode.Filter, 4) },
            new DiskRuleSet { Enrichment = new DiskEnrichment { Runtime = new DiskRuntimeMatch { Mode = RuntimeMode.Tiebreaker } } });

        Assert.Equal(0.3f, result.Enrichment?.Runtime?.Tolerance);
        Assert.Equal(RuntimeMode.Tiebreaker, result.Enrichment?.Runtime?.Mode);
    }
}
