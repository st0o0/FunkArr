using System.Text.Json;

namespace FunkArr.RuleSet.Tests;

public sealed class RuleSetValidatorTests
{
    private readonly RuleSetValidator _validator = new();

    private const string ValidRuleSetJson = """
        {
          "topic": "Test Show",
          "aliases": [],
          "media": {
            "name": "Test Show",
            "type": "show",
            "imdbId": "tt1234567"
          },
          "confidence": 0.9,
          "rules": [
            {
              "id": "airdate",
              "priority": 0,
              "strategy": "itemTitleEqualsAirdate",
              "filters": {
                "all": [
                  { "field": "duration", "op": "greaterThan", "value": "30" }
                ]
              }
            }
          ]
        }
        """;

    [Fact]
    public void Validate_valid_ruleset_returns_no_errors()
    {
        var errors = _validator.Validate(ValidRuleSetJson);

        Assert.Empty(errors);
    }

    [Fact]
    public void Validate_missing_topic_returns_error()
    {
        const string json = """
                            {
                              "media": { "name": "Test", "type": "show" },
                              "rules": []
                            }
                            """;

        var errors = _validator.Validate(json);

        var error = Assert.Single(errors);
        Assert.Equal("(root)", error.Field);
        Assert.Equal("Required property missing: Required properties [\"topic\"] are not present", error.Message);
    }

    [Fact]
    public void Validate_missing_media_returns_error()
    {
        const string json = """
                            {
                              "topic": "Test Show",
                              "rules": []
                            }
                            """;

        var errors = _validator.Validate(json);

        var error = Assert.Single(errors);
        Assert.Equal("(root)", error.Field);
        Assert.Equal("Required property missing: Required properties [\"media\"] are not present", error.Message);
    }

    [Fact]
    public void Validate_confidence_as_string_returns_error()
    {
        const string json = """
                            {
                              "topic": "Test Show",
                              "media": { "name": "Test", "type": "show" },
                              "confidence": "high",
                              "rules": []
                            }
                            """;

        var errors = _validator.Validate(json);

        var error = Assert.Single(errors, e => e.Field == "confidence");
        Assert.Equal("Wrong type: Value is \"string\" but should be \"number\"", error.Message);
    }

    [Fact]
    public void Validate_invalid_strategy_returns_error()
    {
        const string json = """
                            {
                              "topic": "Test Show",
                              "media": { "name": "Test", "type": "show" },
                              "rules": [
                                {
                                  "id": "bad-rule",
                                  "priority": 0,
                                  "strategy": "nonExistentStrategy"
                                }
                              ]
                            }
                            """;

        var errors = _validator.Validate(json);

        var error = Assert.Single(errors, e => e.Field == "rules[bad-rule].strategy");
        Assert.Equal("Invalid value. Value should match one of the values specified by the enum", error.Message);
    }

    [Fact]
    public void Validate_invalid_regex_in_title_rules_returns_error()
    {
        const string json = """
                            {
                              "topic": "Test Show",
                              "media": { "name": "Test", "type": "show" },
                              "rules": [
                                {
                                  "id": "title-rule",
                                  "priority": 0,
                                  "strategy": "itemTitleExact",
                                  "titleRules": [
                                    { "type": "regex", "field": "title", "pattern": "(unclosed" }
                                  ]
                                }
                              ]
                            }
                            """;

        var errors = _validator.Validate(json);

        var error = Assert.Single(errors);
        Assert.Equal("rules[title-rule].titleRules[0].pattern", error.Field);
        Assert.Equal("Invalid regex pattern: Invalid pattern '(unclosed' at offset 9. Not enough )'s.", error.Message);
    }

    [Fact]
    public void Validate_invalid_regex_in_season_regex_returns_error()
    {
        const string json = """
                            {
                              "topic": "Test Show",
                              "media": { "name": "Test", "type": "show" },
                              "rules": [
                                {
                                  "id": "season-rule",
                                  "priority": 0,
                                  "strategy": "seasonAndEpisodeNumber",
                                  "seasonRegex": "[invalid",
                                  "episodeRegex": "E(\\d+)"
                                }
                              ]
                            }
                            """;

        var errors = _validator.Validate(json);

        var error = Assert.Single(errors);
        Assert.Equal("rules[season-rule].seasonRegex", error.Field);
        Assert.Equal("Invalid regex pattern: Invalid pattern '[invalid' at offset 8. Unterminated [] set.", error.Message);
    }

    [Fact]
    public void Validate_multiple_errors_returned_at_once()
    {
        const string json = """
                            {
                              "confidence": "not-a-number",
                              "rules": [
                                {
                                  "id": "bad-rule",
                                  "strategy": "invalidStrategy"
                                }
                              ]
                            }
                            """;

        var errors = _validator.Validate(json);

        Assert.Equal(
            [
                ("(root)", "Required property missing: Required properties [\"topic\",\"media\"] are not present"),
                ("confidence", "Wrong type: Value is \"string\" but should be \"number\""),
                ("rules[bad-rule].strategy", "Invalid value. Value should match one of the values specified by the enum")
            ],
            [.. errors.Select(e => (e.Field, e.Message))]);
    }

    [Fact]
    public void Validate_unknown_root_property_returns_only_the_unknown_property_error()
    {
        const string json = """
                            {
                              "topic": "Test Show",
                              "media": { "name": "Test", "type": "show" },
                              "bogus": 1,
                              "rules": []
                            }
                            """;

        var errors = _validator.Validate(json);

        var error = Assert.Single(errors);
        Assert.Equal("bogus", error.Field);
        Assert.Equal("All values fail against the false schema", error.Message);
    }

    [Fact]
    public void Validate_unknown_rule_property_returns_only_the_unknown_property_error()
    {
        const string json = """
                            {
                              "topic": "Test Show",
                              "media": { "name": "Test", "type": "show" },
                              "rules": [
                                { "id": "some-rule", "strategy": "itemTitleExact", "bogus": true }
                              ]
                            }
                            """;

        var errors = _validator.Validate(json);

        var error = Assert.Single(errors);
        Assert.Equal("rules[some-rule].bogus", error.Field);
        Assert.Equal("All values fail against the false schema", error.Message);
    }

    [Fact]
    public void Validate_missing_required_property_in_rule_returns_only_that_error()
    {
        const string json = """
                            {
                              "topic": "Test Show",
                              "media": { "name": "Test", "type": "show" },
                              "rules": [
                                { "id": "no-strategy" }
                              ]
                            }
                            """;

        var errors = _validator.Validate(json);

        var error = Assert.Single(errors);
        Assert.Equal("rules[no-strategy]", error.Field);
        Assert.Equal("Required property missing: Required properties [\"strategy\"] are not present", error.Message);
    }

    [Fact]
    public void Validate_independent_errors_in_two_rules_return_exactly_both_leaf_errors()
    {
        const string json = """
                            {
                              "topic": "Test Show",
                              "media": { "name": "Test", "type": "show" },
                              "rules": [
                                { "id": "first-rule", "strategy": "nonExistentStrategy" },
                                { "id": "second-rule", "strategy": "itemTitleExact", "confidence": "high" }
                              ]
                            }
                            """;

        var errors = _validator.Validate(json);

        Assert.Equal(
            [
                ("rules[second-rule].confidence", "Wrong type: Value is \"string\" but should be \"number\""),
                ("rules[first-rule].strategy", "Invalid value. Value should match one of the values specified by the enum")
            ],
            [.. errors.Select(e => (e.Field, e.Message))]);
    }

    [Fact]
    public void EvaluateSchema_falls_back_to_unfiltered_errors_when_filter_would_remove_everything()
    {
        using var doc = JsonDocument.Parse("""{ "confidence": "high" }""");

        var errors = RuleSetValidator.EvaluateSchema(doc.RootElement, (_, _, _) => true);

        Assert.Equal(
            [
                ("(root)", "Required property missing: Required properties [\"topic\",\"media\",\"rules\"] are not present"),
                ("(root)", "Some properties did not match the required schema: [\"confidence\"]"),
                ("confidence", "Wrong type: Value is \"string\" but should be \"number\"")
            ],
            [.. errors.Select(e => (e.Field, e.Message))]);
    }

    [Fact]
    public void EvaluateSchema_returns_no_errors_for_valid_document()
    {
        using var doc = JsonDocument.Parse(ValidRuleSetJson);

        Assert.Empty(RuleSetValidator.EvaluateSchema(doc.RootElement));
    }

    [Fact]
    public void Validate_invalid_json_returns_error()
    {
        var errors = _validator.Validate("not json at all");

        var item = Assert.Single(errors);
        Assert.Equal("(root)", item.Field);
        Assert.Contains("Invalid JSON", item.Message);
    }

    [Fact]
    public void Validate_json_array_instead_of_object_returns_error()
    {
        var errors = _validator.Validate("[]");

        var item = Assert.Single(errors);
        Assert.Equal("(root)", item.Field);
        Assert.Equal("Ruleset must be a JSON object", item.Message);
    }
}
