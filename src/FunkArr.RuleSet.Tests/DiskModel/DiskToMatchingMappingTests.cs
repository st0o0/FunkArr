using System.Text.Json;
using FunkArr.Messages;
using FunkArr.Messages.Enrichment;
using FunkArr.Messages.Scoring;
using FunkArr.Messages.Shared;
using FunkArr.RuleSet.DiskModel;

namespace FunkArr.RuleSet.Tests.DiskModel;

public sealed class DiskToMatchingMappingTests
{
    private static T[] NN<T>(T[]? array)
    {
        Assert.NotNull(array);
        return array;
    }

    private static JsonElement Json(string json) => JsonDocument.Parse(json).RootElement.Clone();

    private static JsonElement Cond(string field, string op, string? value = "v") =>
        value is null
            ? Json($$"""{"field":"{{field}}","op":"{{op}}"}""")
            : Json($$"""{"field":"{{field}}","op":"{{op}}","value":"{{value}}"}""");

    private static DiskRuleSet WithRule(DiskRule rule, float? confidence = null) =>
        new() { Topic = "T", Confidence = confidence, Rules = [rule] };

    private static MatchingRule SingleRule(DiskRule rule)
    {
        var config = WithRule(rule).ToMatchingConfig("id");
        Assert.NotNull(config);
        return Assert.Single(config.Rules);
    }

    // --- ToMatchingConfig ---

    [Fact]
    public void ToMatchingConfig_null_rules_returns_null() =>
        Assert.Null(new DiskRuleSet { Rules = null }.ToMatchingConfig("id"));

    [Fact]
    public void ToMatchingConfig_empty_rules_returns_null() =>
        Assert.Null(new DiskRuleSet { Rules = [] }.ToMatchingConfig("id"));

    [Fact]
    public void ToMatchingConfig_carries_ruleset_id_and_confidence()
    {
        var config = WithRule(new DiskRule { Id = "r", Strategy = "itemTitleEqualsAirdate" }, 0.6f).ToMatchingConfig("my-id");

        Assert.NotNull(config);
        Assert.Equal("my-id", config.RuleSetId);
        Assert.Equal(0.6f, config.DefaultConfidence);
    }

    [Fact]
    public void ToMatchingConfig_missing_confidence_defaults_to_zero()
    {
        var config = WithRule(new DiskRule { Id = "r", Strategy = "itemTitleEqualsAirdate" }).ToMatchingConfig("id");

        Assert.NotNull(config);
        Assert.Equal(0f, config.DefaultConfidence);
    }

    [Fact]
    public void ToMatchingConfig_skips_rules_with_missing_or_unknown_strategy()
    {
        var disk = new DiskRuleSet
        {
            Rules =
            [
                new DiskRule { Id = "none", Strategy = null },
                new DiskRule { Id = "bogus", Strategy = "bogus" },
                new DiskRule { Id = "ok", Priority = 4, Confidence = 0.5f, Strategy = "itemTitleEqualsAirdate" }
            ]
        };

        var config = disk.ToMatchingConfig("id");

        Assert.NotNull(config);
        var rule = Assert.Single(config.Rules);
        Assert.Equal("ok", rule.Id);
        Assert.Equal(4, rule.Priority);
        Assert.Equal(0.5f, rule.Confidence);
    }

    [Fact]
    public void ToMatchingConfig_all_rules_skipped_yields_empty_rule_array()
    {
        var config = WithRule(new DiskRule { Id = "bogus", Strategy = "bogus" }).ToMatchingConfig("id");

        Assert.NotNull(config);
        Assert.Empty(config.Rules);
    }

    [Fact]
    public void ToMatchingConfig_preserves_rule_order()
    {
        var disk = new DiskRuleSet
        {
            Rules =
            [
                new DiskRule { Id = "b", Strategy = "itemTitleEqualsAirdate" },
                new DiskRule { Id = "a", Strategy = "itemTitleEqualsAirdate" }
            ]
        };

        var config = disk.ToMatchingConfig("id");

        Assert.NotNull(config);
        Assert.Equal(["b", "a"], config.Rules.Select(r => r.Id));
    }

    [Fact]
    public void ToMatchingConfig_season_and_episode_spec_uses_both_patterns_and_capture_group()
    {
        var rule = SingleRule(new DiskRule
        {
            Id = "r",
            Strategy = "seasonAndEpisodeNumber",
            SeasonRegex = "S(\\d+)",
            EpisodeRegex = "E(\\d+)",
            CaptureGroup = 2,
            TitleRules = [new DiskTitleRule { Type = TitlePartType.Static, Value = "x" }]
        });

        Assert.Equal(IdentificationStrategy.SeasonAndEpisodeNumber, rule.Identification.Strategy);
        Assert.Equal("S(\\d+)", rule.Identification.SeasonPattern);
        Assert.Equal("E(\\d+)", rule.Identification.EpisodePattern);
        Assert.Equal(2, rule.Identification.CaptureGroup);
        Assert.Null(rule.Identification.TitleParts);
    }

    [Fact]
    public void ToMatchingConfig_absolute_episode_spec_ignores_season_pattern()
    {
        var rule = SingleRule(new DiskRule
        {
            Id = "r",
            Strategy = "byAbsoluteEpisodeNumber",
            SeasonRegex = "S(\\d+)",
            EpisodeRegex = "E(\\d+)",
            CaptureGroup = 3
        });

        Assert.Equal(IdentificationStrategy.AbsoluteEpisodeNumber, rule.Identification.Strategy);
        Assert.Null(rule.Identification.SeasonPattern);
        Assert.Equal("E(\\d+)", rule.Identification.EpisodePattern);
        Assert.Equal(3, rule.Identification.CaptureGroup);
        Assert.Null(rule.Identification.TitleParts);
    }

    [Theory]
    [InlineData("itemTitleExact", IdentificationStrategy.TitleExact)]
    [InlineData("itemTitleIncludes", IdentificationStrategy.TitleIncludes)]
    public void ToMatchingConfig_title_spec_carries_only_title_parts(string strategy, IdentificationStrategy expected)
    {
        var rule = SingleRule(new DiskRule
        {
            Id = "r",
            Strategy = strategy,
            SeasonRegex = "s",
            EpisodeRegex = "e",
            CaptureGroup = 9,
            TitleRules =
            [
                new DiskTitleRule
                {
                    Type = TitlePartType.Regex,
                    Field = FilterField.Description,
                    Pattern = "p(.)",
                    CaptureGroup = 1,
                    Value = "val"
                }
            ]
        });

        Assert.Equal(expected, rule.Identification.Strategy);
        Assert.Null(rule.Identification.SeasonPattern);
        Assert.Null(rule.Identification.EpisodePattern);
        Assert.Null(rule.Identification.CaptureGroup);
        Assert.NotNull(rule.Identification.TitleParts);
        var part = Assert.Single(rule.Identification.TitleParts);
        Assert.Equal(new TitlePart(TitlePartType.Regex, "val", "p(.)", FilterField.Description, 1), part);
    }

    [Fact]
    public void ToMatchingConfig_airdate_spec_has_only_strategy()
    {
        var rule = SingleRule(new DiskRule
        {
            Id = "r",
            Strategy = "itemTitleEqualsAirdate",
            SeasonRegex = "s",
            EpisodeRegex = "e",
            CaptureGroup = 9,
            TitleRules = [new DiskTitleRule { Type = TitlePartType.Static, Value = "x" }]
        });

        Assert.Equal(new IdentificationSpec(IdentificationStrategy.AirdateExtraction), rule.Identification);
    }

    [Fact]
    public void ToMatchingConfig_title_rules_without_type_are_dropped()
    {
        var rule = SingleRule(new DiskRule
        {
            Id = "r",
            Strategy = "itemTitleExact",
            TitleRules =
            [
                new DiskTitleRule { Type = null, Value = "dropped" },
                new DiskTitleRule { Type = TitlePartType.Static, Value = "kept" }
            ]
        });

        Assert.NotNull(rule.Identification.TitleParts);
        var part = Assert.Single(rule.Identification.TitleParts);
        Assert.Equal("kept", part.Value);
    }

    [Fact]
    public void ToMatchingConfig_title_rules_all_without_type_become_null()
    {
        var rule = SingleRule(new DiskRule
        {
            Id = "r",
            Strategy = "itemTitleExact",
            TitleRules = [new DiskTitleRule { Type = null, Value = "dropped" }]
        });

        Assert.Null(rule.Identification.TitleParts);
    }

    [Fact]
    public void ToMatchingConfig_empty_title_rules_become_null()
    {
        var rule = SingleRule(new DiskRule { Id = "r", Strategy = "itemTitleExact", TitleRules = [] });

        Assert.Null(rule.Identification.TitleParts);
    }

    [Fact]
    public void ToMatchingConfig_rule_without_filters_has_null_filters()
    {
        var rule = SingleRule(new DiskRule { Id = "r", Strategy = "itemTitleEqualsAirdate", Filters = null });

        Assert.Null(rule.Filters);
    }

    [Fact]
    public void ToMatchingConfig_empty_filter_group_yields_filter_spec_without_nodes()
    {
        var rule = SingleRule(new DiskRule
        {
            Id = "r",
            Strategy = "itemTitleEqualsAirdate",
            Filters = new DiskFilterGroup()
        });

        Assert.Equal(new FilterSpec(), rule.Filters);
    }

    [Fact]
    public void ToMatchingConfig_maps_all_any_not_conditions()
    {
        var rule = SingleRule(new DiskRule
        {
            Id = "r",
            Strategy = "itemTitleEqualsAirdate",
            Filters = new DiskFilterGroup
            {
                All = [Cond("duration", "greaterThan", "30")],
                Any = [Cond("title", "contains", "a"), Cond("topic", "eq", "b")],
                Not = [Cond("channel", "regex", "c")]
            }
        });

        Assert.NotNull(rule.Filters);
        Assert.Equal(
            [new FilterNode.ConditionNode(new FilterCondition(FilterField.Duration, FilterOp.GreaterThan, "30"))],
            NN(rule.Filters.All));
        Assert.Equal(
            [
                new FilterNode.ConditionNode(new FilterCondition(FilterField.Title, FilterOp.Contains, "a")),
                new FilterNode.ConditionNode(new FilterCondition(FilterField.Topic, FilterOp.Eq, "b"))
            ],
            NN(rule.Filters.Any));
        Assert.Equal(
            [new FilterNode.ConditionNode(new FilterCondition(FilterField.Channel, FilterOp.Regex, "c"))],
            NN(rule.Filters.Not));
    }

    [Fact]
    public void ToMatchingConfig_only_populated_filter_sections_are_set()
    {
        var rule = SingleRule(new DiskRule
        {
            Id = "r",
            Strategy = "itemTitleEqualsAirdate",
            Filters = new DiskFilterGroup { Any = [Cond("title", "eq", "x")], All = [], Not = null }
        });

        Assert.NotNull(rule.Filters);
        Assert.Null(rule.Filters.All);
        Assert.Null(rule.Filters.Not);
        Assert.NotNull(NN(rule.Filters.Any));
        Assert.Single(NN(rule.Filters.Any));
    }

    [Fact]
    public void ToMatchingConfig_condition_without_value_gets_empty_string()
    {
        var rule = SingleRule(new DiskRule
        {
            Id = "r",
            Strategy = "itemTitleEqualsAirdate",
            Filters = new DiskFilterGroup { All = [Cond("title", "eq", null)] }
        });

        Assert.NotNull(rule.Filters?.All);
        var node = Assert.IsType<FilterNode.ConditionNode>(Assert.Single(rule.Filters.All));
        Assert.Equal(new FilterCondition(FilterField.Title, FilterOp.Eq, ""), node.Condition);
    }

    [Theory]
    [InlineData("""{"op":"eq","value":"x"}""")]
    [InlineData("""{"field":"title","value":"x"}""")]
    [InlineData("""{"value":"x"}""")]
    public void ToMatchingConfig_conditions_missing_field_or_op_are_dropped(string invalid)
    {
        var rule = SingleRule(new DiskRule
        {
            Id = "r",
            Strategy = "itemTitleEqualsAirdate",
            Filters = new DiskFilterGroup { All = [Json(invalid), Cond("title", "eq", "kept")] }
        });

        Assert.NotNull(rule.Filters?.All);
        var node = Assert.IsType<FilterNode.ConditionNode>(Assert.Single(rule.Filters.All));
        Assert.Equal("kept", node.Condition.Value);
    }

    [Fact]
    public void ToMatchingConfig_section_with_only_invalid_conditions_becomes_null()
    {
        var rule = SingleRule(new DiskRule
        {
            Id = "r",
            Strategy = "itemTitleEqualsAirdate",
            Filters = new DiskFilterGroup { All = [Json("""{"op":"eq"}""")] }
        });

        Assert.NotNull(rule.Filters);
        Assert.Null(rule.Filters.All);
    }

    [Theory]
    [InlineData("all")]
    [InlineData("any")]
    [InlineData("not")]
    public void ToMatchingConfig_nested_group_node_is_mapped_for_each_keyword(string keyword)
    {
        var nested = Json($$"""{"{{keyword}}":[{"field":"title","op":"eq","value":"n"}]}""");
        var rule = SingleRule(new DiskRule
        {
            Id = "r",
            Strategy = "itemTitleEqualsAirdate",
            Filters = new DiskFilterGroup { All = [nested] }
        });

        Assert.NotNull(rule.Filters?.All);
        var group = Assert.IsType<FilterNode.GroupNode>(Assert.Single(rule.Filters.All));
        var expectedNode = new FilterNode.ConditionNode(new FilterCondition(FilterField.Title, FilterOp.Eq, "n"));
        var actual = keyword switch
        {
            "all" => group.Group.All,
            "any" => group.Group.Any,
            _ => group.Group.Not
        };
        Assert.Equal([expectedNode], NN(actual));
    }

    [Fact]
    public void ToMatchingConfig_deeply_nested_groups_are_mapped_recursively()
    {
        var nested = Json("""{"any":[{"all":[{"field":"topic","op":"contains","value":"deep"}]}]}""");
        var rule = SingleRule(new DiskRule
        {
            Id = "r",
            Strategy = "itemTitleEqualsAirdate",
            Filters = new DiskFilterGroup { Not = [nested] }
        });

        Assert.NotNull(rule.Filters?.Not);
        var outer = Assert.IsType<FilterNode.GroupNode>(Assert.Single(rule.Filters.Not));
        Assert.NotNull(outer.Group.Any);
        var inner = Assert.IsType<FilterNode.GroupNode>(Assert.Single(outer.Group.Any));
        Assert.NotNull(inner.Group.All);
        var leaf = Assert.IsType<FilterNode.ConditionNode>(Assert.Single(inner.Group.All));
        Assert.Equal(new FilterCondition(FilterField.Topic, FilterOp.Contains, "deep"), leaf.Condition);
    }

    // --- ToIdentity ---

    [Fact]
    public void ToIdentity_maps_all_fields()
    {
        var disk = new DiskRuleSet
        {
            Topic = "Show",
            Aliases = ["a", "b"],
            Media = new DiskMedia { Name = "Name", Type = MediaType.Movie, TvdbId = 1, ImdbId = "tt2", TmdbId = 3 },
            Enrichment = new DiskEnrichment { Enabled = false }
        };

        var identity = disk.ToIdentity();

        Assert.NotNull(identity);
        Assert.Equal("Show", identity.Value.Topic);
        Assert.Equal(["a", "b"], identity.Value.Aliases);
        Assert.Equal(new ExternalIds(1, "tt2", 3), identity.Value.Ids);
        Assert.Equal("Name", identity.Value.MediaName);
        Assert.Equal(MediaType.Movie, identity.Value.MediaType);
        Assert.False(identity.Value.Enrichment.Enabled);
    }

    [Fact]
    public void ToIdentity_without_aliases_and_media_uses_empty_defaults()
    {
        var identity = new DiskRuleSet { Topic = "Show", Aliases = null, Media = null }.ToIdentity();

        Assert.NotNull(identity);
        Assert.Empty(identity.Value.Aliases);
        Assert.Equal(new ExternalIds(null, null, null), identity.Value.Ids);
        Assert.Null(identity.Value.MediaName);
        Assert.Null(identity.Value.MediaType);
        Assert.True(identity.Value.Enrichment.Enabled);
    }

    // --- ToEnrichmentConfig ---

    [Fact]
    public void ToEnrichmentConfig_null_returns_documented_defaults()
    {
        DiskEnrichment? raw = null;

        var config = raw.ToEnrichmentConfig();

        Assert.True(config.Enabled);
        Assert.Equal([EnrichmentMethod.Title, EnrichmentMethod.Airdate], config.Methods);
        Assert.Equal(0.7f, config.Title.Threshold);
        Assert.Equal(7, config.Airdate.Tolerance);
        Assert.Equal(0.3f, config.Airdate.MinTitleAffinity);
        Assert.Equal(0.35f, config.Runtime.Tolerance);
        Assert.Equal(RuntimeMode.Tiebreaker, config.Runtime.Mode);
        Assert.Equal(1, config.Year.Tolerance);
    }

    [Fact]
    public void ToEnrichmentConfig_empty_sections_return_defaults()
    {
        var raw = new DiskEnrichment
        {
            Title = new DiskTitleMatch(),
            Airdate = new DiskAirdateMatch(),
            Runtime = new DiskRuntimeMatch(),
            Year = new DiskYearMatch()
        };

        var config = raw.ToEnrichmentConfig();

        Assert.True(config.Enabled);
        Assert.Equal([EnrichmentMethod.Title, EnrichmentMethod.Airdate], config.Methods);
        Assert.Equal(0.7f, config.Title.Threshold);
        Assert.Equal(7, config.Airdate.Tolerance);
        Assert.Equal(0.3f, config.Airdate.MinTitleAffinity);
        Assert.Equal(0.35f, config.Runtime.Tolerance);
        Assert.Equal(RuntimeMode.Tiebreaker, config.Runtime.Mode);
        Assert.Equal(1, config.Year.Tolerance);
    }

    [Fact]
    public void ToEnrichmentConfig_explicit_values_override_every_default()
    {
        var raw = new DiskEnrichment
        {
            Enabled = false,
            Methods = [EnrichmentMethod.Airdate],
            Title = new DiskTitleMatch { Threshold = 0.5f },
            Airdate = new DiskAirdateMatch { Tolerance = 3, MinTitleAffinity = 0.8f },
            Runtime = new DiskRuntimeMatch { Tolerance = 0.1f, Mode = RuntimeMode.Filter },
            Year = new DiskYearMatch { Tolerance = 4 }
        };

        var config = raw.ToEnrichmentConfig();

        Assert.False(config.Enabled);
        Assert.Equal([EnrichmentMethod.Airdate], config.Methods);
        Assert.Equal(0.5f, config.Title.Threshold);
        Assert.Equal(3, config.Airdate.Tolerance);
        Assert.Equal(0.8f, config.Airdate.MinTitleAffinity);
        Assert.Equal(0.1f, config.Runtime.Tolerance);
        Assert.Equal(RuntimeMode.Filter, config.Runtime.Mode);
        Assert.Equal(4, config.Year.Tolerance);
    }

    // --- ToDetailRules ---

    [Fact]
    public void ToDetailRules_null_rules_returns_empty_array() =>
        Assert.Empty(new DiskRuleSet { Rules = null }.ToDetailRules());

    [Fact]
    public void ToDetailRules_empty_rules_returns_empty_array() =>
        Assert.Empty(new DiskRuleSet { Rules = [] }.ToDetailRules());

    [Fact]
    public void ToDetailRules_maps_all_rule_fields()
    {
        var disk = new DiskRuleSet
        {
            Rules =
            [
                new DiskRule
                {
                    Id = "r1",
                    Priority = 7,
                    Confidence = 0.4f,
                    Strategy = "seasonAndEpisodeNumber",
                    SeasonRegex = "S",
                    EpisodeRegex = "E",
                    CaptureGroup = 2,
                    Filters = new DiskFilterGroup { All = [Cond("title", "eq", "x")] },
                    TitleRules =
                    [
                        new DiskTitleRule
                        {
                            Type = TitlePartType.Regex,
                            Field = FilterField.Channel,
                            Pattern = "p",
                            CaptureGroup = 5,
                            Value = "v"
                        }
                    ]
                }
            ]
        };

        var rules = disk.ToDetailRules();

        var rule = Assert.Single(rules);
        Assert.Equal("r1", rule.Id);
        Assert.Equal(7, rule.Priority);
        Assert.Equal(0.4f, rule.Confidence);
        Assert.Equal(IdentificationStrategy.SeasonAndEpisodeNumber, rule.Strategy);
        Assert.Equal("S", rule.SeasonRegex);
        Assert.Equal("E", rule.EpisodeRegex);
        Assert.Equal(2, rule.CaptureGroup);
        Assert.NotNull(rule.Filters);
        Assert.Equal([new FilterConditionOutput(FilterField.Title, FilterOp.Eq, "x")], NN(rule.Filters.All));
        Assert.Null(rule.Filters.Any);
        Assert.Null(rule.Filters.Not);
        Assert.NotNull(rule.TitleRules);
        Assert.Equal(
            [new TitleRuleOutput(TitlePartType.Regex, FilterField.Channel, "p", 5, "v")],
            rule.TitleRules);
    }

    [Fact]
    public void ToDetailRules_keeps_rules_with_unknown_strategy_as_unknown()
    {
        var disk = new DiskRuleSet { Rules = [new DiskRule { Id = "r", Strategy = "bogus" }, new DiskRule { Id = "n" }] };

        var rules = disk.ToDetailRules();

        Assert.Equal(2, rules.Length);
        Assert.All(rules, r => Assert.Equal(IdentificationStrategy.Unknown, r.Strategy));
    }

    [Fact]
    public void ToDetailRules_title_rule_without_type_defaults_to_static()
    {
        var disk = new DiskRuleSet
        {
            Rules = [new DiskRule { Id = "r", TitleRules = [new DiskTitleRule { Type = null, Value = "v" }] }]
        };

        var rule = Assert.Single(disk.ToDetailRules());

        Assert.NotNull(rule.TitleRules);
        var title = Assert.Single(rule.TitleRules);
        Assert.Equal(TitlePartType.Static, title.Type);
        Assert.Equal("v", title.Value);
    }

    [Fact]
    public void ToDetailRules_without_title_rules_and_filters_has_nulls()
    {
        var rule = Assert.Single(new DiskRuleSet { Rules = [new DiskRule { Id = "r" }] }.ToDetailRules());

        Assert.Null(rule.TitleRules);
        Assert.Null(rule.Filters);
    }

    [Fact]
    public void ToDetailRules_filter_group_without_any_conditions_is_null()
    {
        var disk = new DiskRuleSet
        {
            Rules = [new DiskRule { Id = "r", Filters = new DiskFilterGroup { All = [], Any = null, Not = [Json("{}")] } }]
        };

        var rule = Assert.Single(disk.ToDetailRules());

        Assert.Null(rule.Filters);
    }

    [Fact]
    public void ToDetailRules_filter_group_with_only_all_keeps_it()
    {
        var rule = Assert.Single(DetailWith(new DiskFilterGroup { All = [Cond("title", "eq", "a")] }));

        Assert.NotNull(rule.Filters);
        Assert.Equal([new FilterConditionOutput(FilterField.Title, FilterOp.Eq, "a")], NN(rule.Filters.All));
        Assert.Null(rule.Filters.Any);
        Assert.Null(rule.Filters.Not);
    }

    [Fact]
    public void ToDetailRules_filter_group_with_only_any_keeps_it()
    {
        var rule = Assert.Single(DetailWith(new DiskFilterGroup { Any = [Cond("topic", "contains", "b")] }));

        Assert.NotNull(rule.Filters);
        Assert.Null(rule.Filters.All);
        Assert.Equal([new FilterConditionOutput(FilterField.Topic, FilterOp.Contains, "b")], NN(rule.Filters.Any));
        Assert.Null(rule.Filters.Not);
    }

    [Fact]
    public void ToDetailRules_filter_group_with_only_not_keeps_it()
    {
        var rule = Assert.Single(DetailWith(new DiskFilterGroup { Not = [Cond("channel", "regex", "c")] }));

        Assert.NotNull(rule.Filters);
        Assert.Null(rule.Filters.All);
        Assert.Null(rule.Filters.Any);
        Assert.Equal([new FilterConditionOutput(FilterField.Channel, FilterOp.Regex, "c")], NN(rule.Filters.Not));
    }

    [Fact]
    public void ToDetailRules_drops_invalid_conditions_and_defaults_missing_value()
    {
        var rule = Assert.Single(DetailWith(new DiskFilterGroup
        {
            All =
            [
                Json("""{"field":"title"}"""),
                Json("""{"op":"eq"}"""),
                Cond("duration", "lessThan", null)
            ]
        }));

        Assert.NotNull(rule.Filters);
        Assert.Equal([new FilterConditionOutput(FilterField.Duration, FilterOp.LessThan, "")], NN(rule.Filters.All));
    }

    private static RuleSetDetailRuleAlias[] DetailWith(DiskFilterGroup group) =>
        new DiskRuleSet { Rules = [new DiskRule { Id = "r", Filters = group }] }
            .ToDetailRules()
            .Select(r => new RuleSetDetailRuleAlias(r.Filters))
            .ToArray();

    private sealed record RuleSetDetailRuleAlias(FilterGroupOutput? Filters);
}
