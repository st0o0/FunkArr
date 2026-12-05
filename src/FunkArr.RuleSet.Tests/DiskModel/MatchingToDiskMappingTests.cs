using System.Text.Json;
using FunkArr.Messages;
using FunkArr.Messages.Enrichment;
using FunkArr.Messages.RuleSet;
using FunkArr.Messages.Scoring;
using FunkArr.Messages.Shared;
using FunkArr.RuleSet.DiskModel;

namespace FunkArr.RuleSet.Tests.DiskModel;

public sealed class MatchingToDiskMappingTests
{
    private static RuleSetBody Body(
        RuleSetRuleInput[]? rules = null,
        string[]? aliases = null,
        RuleSetMediaInput? media = null,
        float? confidence = null,
        bool? standalone = null,
        string[]? disable = null,
        EnrichmentConfig? enrichment = null) =>
        new("Topic", aliases, media ?? new RuleSetMediaInput("M", MediaType.Show), confidence,
            rules ?? [], standalone, disable, enrichment);

    [Fact]
    public void ToDiskRuleSet_maps_top_level_fields()
    {
        var disk = Body(
            aliases: ["a", "b"],
            confidence: 0.75f,
            standalone: true,
            disable: ["x", "y"],
            media: new RuleSetMediaInput("Name", MediaType.Movie, new ExternalIds(1, "tt2", 3))).ToDiskRuleSet();

        Assert.Equal("Topic", disk.Topic);
        Assert.Equal(["a", "b"], disk.Aliases);
        Assert.Equal(0.75f, disk.Confidence);
        Assert.True(disk.Standalone);
        Assert.Equal(["x", "y"], disk.Disable);
        Assert.NotNull(disk.Media);
        Assert.Equal("Name", disk.Media.Name);
        Assert.Equal(MediaType.Movie, disk.Media.Type);
        Assert.Equal(1, disk.Media.TvdbId);
        Assert.Equal("tt2", disk.Media.ImdbId);
        Assert.Equal(3, disk.Media.TmdbId);
        Assert.Null(disk.Enrichment);
    }

    [Fact]
    public void ToDiskRuleSet_null_optionals_stay_null_and_standalone_defaults_false()
    {
        var disk = Body().ToDiskRuleSet();

        Assert.Null(disk.Aliases);
        Assert.Null(disk.Confidence);
        Assert.False(disk.Standalone);
        Assert.Null(disk.Disable);
        Assert.NotNull(disk.Media);
        Assert.Null(disk.Media.TvdbId);
        Assert.Null(disk.Media.ImdbId);
        Assert.Null(disk.Media.TmdbId);
        Assert.NotNull(disk.Rules);
        Assert.Empty(disk.Rules);
    }

    [Fact]
    public void ToDiskRuleSet_explicit_standalone_false_stays_false()
    {
        Assert.False(Body(standalone: false).ToDiskRuleSet().Standalone);
    }

    [Fact]
    public void ToDiskRuleSet_maps_every_rule_field_and_keeps_order()
    {
        var disk = Body(rules:
        [
            new RuleSetRuleInput("r1", 5, 0.3f, IdentificationStrategy.SeasonAndEpisodeNumber, "S", "E", 2),
            new RuleSetRuleInput("r2")
        ]).ToDiskRuleSet();

        Assert.NotNull(disk.Rules);
        Assert.Equal(2, disk.Rules.Count);
        var first = disk.Rules[0];
        Assert.Equal("r1", first.Id);
        Assert.Equal(5, first.Priority);
        Assert.Equal(0.3f, first.Confidence);
        Assert.Equal("seasonAndEpisodeNumber", first.Strategy);
        Assert.Equal("S", first.SeasonRegex);
        Assert.Equal("E", first.EpisodeRegex);
        Assert.Equal(2, first.CaptureGroup);
        Assert.Null(first.Filters);
        Assert.Null(first.TitleRules);
        var second = disk.Rules[1];
        Assert.Equal("r2", second.Id);
        Assert.Equal(0, second.Priority);
        Assert.Null(second.Strategy);
        Assert.Null(second.Confidence);
    }

    [Fact]
    public void ToDiskRuleSet_filter_conditions_are_serialized_to_json_with_camel_case_enums()
    {
        var disk = Body(rules:
        [
            new RuleSetRuleInput("r", Filters: new RuleSetFilterGroupInput(
                All: [new RuleSetFilterConditionInput(FilterField.Duration, FilterOp.GreaterThan, "35")],
                Any: [new RuleSetFilterConditionInput(FilterField.Title, FilterOp.NotContains, "AD")],
                Not: [new RuleSetFilterConditionInput(FilterField.Channel, FilterOp.Regex, "^x$")]))
        ]).ToDiskRuleSet();

        var filters = Assert.Single(disk.Rules ?? []).Filters;
        Assert.NotNull(filters);
        Assert.NotNull(filters.All);
        Assert.NotNull(filters.Any);
        Assert.NotNull(filters.Not);
        Assert.Equal("""{"field":"duration","op":"greaterThan","value":"35"}""", Assert.Single(filters.All).GetRawText());
        Assert.Equal("""{"field":"title","op":"notContains","value":"AD"}""", Assert.Single(filters.Any).GetRawText());
        Assert.Equal("""{"field":"channel","op":"regex","value":"^x$"}""", Assert.Single(filters.Not).GetRawText());
    }

    [Fact]
    public void ToDiskRuleSet_filter_group_without_sections_has_null_sections()
    {
        var disk = Body(rules: [new RuleSetRuleInput("r", Filters: new RuleSetFilterGroupInput())]).ToDiskRuleSet();

        var filters = Assert.Single(disk.Rules ?? []).Filters;
        Assert.NotNull(filters);
        Assert.Null(filters.All);
        Assert.Null(filters.Any);
        Assert.Null(filters.Not);
    }

    [Fact]
    public void ToDiskRuleSet_filter_condition_roundtrips_through_disk_filter()
    {
        var disk = Body(rules:
        [
            new RuleSetRuleInput("r", Filters: new RuleSetFilterGroupInput(
                All: [new RuleSetFilterConditionInput(FilterField.Timestamp, FilterOp.LessThan, "9")]))
        ]).ToDiskRuleSet();

        var element = Assert.Single(Assert.Single(disk.Rules ?? []).Filters?.All ?? []);
        var filter = element.Deserialize<DiskFilter>(DiskJsonOptions.Default);

        Assert.NotNull(filter);
        Assert.Equal(FilterField.Timestamp, filter.Field);
        Assert.Equal(FilterOp.LessThan, filter.Op);
        Assert.Equal("9", filter.Value);
    }

    [Fact]
    public void ToDiskRuleSet_maps_every_title_rule_field()
    {
        var disk = Body(rules:
        [
            new RuleSetRuleInput("r", TitleRules:
            [
                new RuleSetTitleRuleInput(TitlePartType.Regex, FilterField.Description, "p", 4, "v"),
                new RuleSetTitleRuleInput(TitlePartType.Static)
            ])
        ]).ToDiskRuleSet();

        var titleRules = Assert.Single(disk.Rules ?? []).TitleRules;
        Assert.NotNull(titleRules);
        Assert.Equal(2, titleRules.Count);
        Assert.Equal(TitlePartType.Regex, titleRules[0].Type);
        Assert.Equal(FilterField.Description, titleRules[0].Field);
        Assert.Equal("p", titleRules[0].Pattern);
        Assert.Equal(4, titleRules[0].CaptureGroup);
        Assert.Equal("v", titleRules[0].Value);
        Assert.Equal(TitlePartType.Static, titleRules[1].Type);
        Assert.Null(titleRules[1].Field);
        Assert.Null(titleRules[1].Pattern);
        Assert.Null(titleRules[1].CaptureGroup);
        Assert.Null(titleRules[1].Value);
    }

    [Fact]
    public void ToDiskRuleSet_maps_every_enrichment_field()
    {
        var disk = Body(enrichment: new EnrichmentConfig(
            false,
            [EnrichmentMethod.Airdate],
            new TitleMatchConfig(0.55f),
            new AirdateMatchConfig(9, 0.45f),
            new RuntimeMatchConfig(0.25f, RuntimeMode.Filter),
            new YearMatchConfig(3))).ToDiskRuleSet();

        var e = disk.Enrichment;
        Assert.NotNull(e);
        Assert.False(e.Enabled);
        Assert.Equal([EnrichmentMethod.Airdate], e.Methods);
        Assert.NotNull(e.Title);
        Assert.Equal(0.55f, e.Title.Threshold);
        Assert.NotNull(e.Airdate);
        Assert.Equal(9, e.Airdate.Tolerance);
        Assert.Equal(0.45f, e.Airdate.MinTitleAffinity);
        Assert.NotNull(e.Runtime);
        Assert.Equal(0.25f, e.Runtime.Tolerance);
        Assert.Equal(RuntimeMode.Filter, e.Runtime.Mode);
        Assert.NotNull(e.Year);
        Assert.Equal(3, e.Year.Tolerance);
    }
}
