using System.Text.Json;

namespace FunkArr.RuleSet.Tests;

public sealed class RuleSetValidatorBranchTests
{
    private readonly RuleSetValidator _validator = new();

    private static string Doc(string rules, string extraRoot = "") => $$"""
        {
          "topic": "Show",
          "media": { "name": "Show", "type": "show" },
          {{extraRoot}}
          "rules": {{rules}}
        }
        """;

    private static string[] Describe(IReadOnlyList<FunkArr.Messages.RuleSet.RuleSetValidationError> errors) =>
        [.. errors.Select(e => $"{e.Field}|{e.Message}")];

    [Fact]
    public void Validate_invalid_json_returns_single_root_error()
    {
        var errors = _validator.Validate("{ not json");

        var error = Assert.Single(errors);
        Assert.Equal("(root)", error.Field);
        Assert.StartsWith("Invalid JSON: ", error.Message);
    }

    [Theory]
    [InlineData("[]")]
    [InlineData("\"text\"")]
    [InlineData("42")]
    [InlineData("null")]
    public void Validate_non_object_root_returns_single_root_error(string json)
    {
        var errors = _validator.Validate(json);

        var error = Assert.Single(errors);
        Assert.Equal("(root)", error.Field);
        Assert.Equal("Ruleset must be a JSON object", error.Message);
    }

    [Fact]
    public void Validate_empty_topic_reports_minLength_message()
    {
        var errors = _validator.Validate("""{"topic":"","media":{"name":"M","type":"show"},"rules":[]}""");

        var error = Assert.Single(errors);
        Assert.Equal("topic", error.Field);
        Assert.Equal("Value must not be empty", error.Message);
    }

    [Theory]
    [InlineData("1.5")]
    [InlineData("-0.5")]
    public void Validate_confidence_out_of_range_reports_range_message(string value)
    {
        var errors = _validator.Validate(Doc("[]", $"\"confidence\": {value},"));

        var error = Assert.Single(errors);
        Assert.Equal("confidence", error.Field);
        Assert.StartsWith("Value out of range: ", error.Message);
    }

    [Fact]
    public void Validate_confidence_at_bounds_is_valid()
    {
        Assert.Empty(_validator.Validate(Doc("[]", "\"confidence\": 0,")));
        Assert.Empty(_validator.Validate(Doc("[]", "\"confidence\": 1,")));
    }

    [Fact]
    public void Validate_disable_entry_with_invalid_id_reports_pattern_message()
    {
        var errors = _validator.Validate(Doc("[]", "\"disable\": [\"ok-id\", \"Bad\"],"));

        var error = Assert.Single(errors);
        Assert.Equal("disable[1]", error.Field);
        Assert.StartsWith("Value does not match required pattern: ", error.Message);
    }

    [Fact]
    public void Validate_unknown_root_property_with_numeric_name_is_reported_under_that_name()
    {
        var errors = _validator.Validate(Doc("[]", "\"0\": 1,"));

        Assert.Contains(errors, e => e.Field == "0" && e.Message == "All values fail against the false schema");
    }

    [Fact]
    public void Validate_non_string_alias_reports_indexed_field()
    {
        var errors = _validator.Validate(Doc("[]", "\"aliases\": [\"fine\", 5],"));

        var error = Assert.Single(errors);
        Assert.Equal("aliases[1]", error.Field);
        Assert.StartsWith("Wrong type: ", error.Message);
    }

    [Fact]
    public void Validate_negative_capture_group_reports_range_message_with_rule_id()
    {
        var errors = _validator.Validate(Doc("""[{"id":"my-rule","strategy":"itemTitleExact","captureGroup":-1}]"""));

        var error = Assert.Single(errors);
        Assert.Equal("rules[my-rule].captureGroup", error.Field);
        Assert.StartsWith("Value out of range: ", error.Message);
    }

    [Fact]
    public void Validate_invalid_filter_node_reports_a_leaf_error_under_the_indexed_filter_path()
    {
        var errors = _validator.Validate(Doc(
            """[{"id":"my-rule","strategy":"itemTitleExact","filters":{"all":[{"field":"bogus","op":"eq","value":"x"}]}}]"""));

        Assert.NotEmpty(errors);
        Assert.All(errors, e => Assert.StartsWith("rules[my-rule].filters.all[0]", e.Field));
    }

    [Fact]
    public void Validate_rule_without_id_is_addressed_by_index()
    {
        var errors = _validator.Validate(Doc("""[{"strategy":"itemTitleExact"}]"""));

        var error = Assert.Single(errors);
        Assert.Equal("rules[0]", error.Field);
        Assert.Equal("Required property missing: Required properties [\"id\"] are not present", error.Message);
    }

    [Fact]
    public void Validate_rule_with_non_string_id_does_not_throw_and_is_addressed_by_index()
    {
        var errors = _validator.Validate(Doc("""[{"id":5,"strategy":"itemTitleExact"}]"""));

        Assert.Contains(errors, e => e.Field == "rules[0].id");
    }

    [Fact]
    public void Validate_rule_with_empty_id_is_addressed_by_index()
    {
        var errors = _validator.Validate(Doc(
            """[{"id":"","strategy":"itemTitleExact","seasonRegex":"[bad"}]"""));

        Assert.Contains(errors, e => e.Field == "rules[0].seasonRegex" && e.Message.StartsWith("Invalid regex pattern: "));
    }

    [Fact]
    public void Validate_regex_errors_use_positional_index_of_the_failing_rule()
    {
        var errors = _validator.Validate(Doc("""
            [
              {"id":"first-rule","strategy":"itemTitleExact","seasonRegex":"fine"},
              {"id":"","strategy":"itemTitleExact","episodeRegex":"(bad"}
            ]
            """));

        Assert.Contains(errors, e => e.Field == "rules[1].episodeRegex");
        Assert.DoesNotContain(errors, e => e.Field.StartsWith("rules[first-rule]"));
    }

    [Fact]
    public void Validate_title_rule_regex_errors_use_positional_index_of_the_failing_title_rule()
    {
        var errors = _validator.Validate(Doc("""
            [
              {"id":"title-rule","strategy":"itemTitleExact","titleRules":[
                {"type":"regex","pattern":"ok"},
                {"type":"static","value":"v"},
                {"type":"regex","pattern":"(bad"}
              ]}
            ]
            """));

        var error = Assert.Single(errors);
        Assert.Equal("rules[title-rule].titleRules[2].pattern", error.Field);
        Assert.StartsWith("Invalid regex pattern: ", error.Message);
    }

    [Fact]
    public void Validate_static_title_rule_pattern_is_not_checked_as_regex()
    {
        var errors = _validator.Validate(Doc("""
            [{"id":"title-rule","strategy":"itemTitleExact","titleRules":[{"type":"static","pattern":"(bad"}]}]
            """));

        Assert.Empty(errors);
    }

    [Fact]
    public void Validate_title_rule_without_type_pattern_is_not_checked_as_regex()
    {
        var errors = _validator.Validate(Doc("""
            [{"id":"title-rule","strategy":"itemTitleExact","titleRules":[{"pattern":"(bad"}]}]
            """));

        var error = Assert.Single(errors);
        Assert.Equal("rules[title-rule].titleRules[0]", error.Field);
        Assert.Equal("Required property missing: Required properties [\"type\"] are not present", error.Message);
    }

    [Theory]
    [InlineData("1", true)]
    [InlineData("0", false)]
    [InlineData("2", false)]
    [InlineData("1.5", false)]
    public void Validate_numeric_title_rule_type_one_is_treated_as_regex(string type, bool expectRegexError)
    {
        var errors = _validator.Validate(Doc($$"""
            [{"id":"title-rule","strategy":"itemTitleExact","titleRules":[{"type":{{type}},"pattern":"(bad"}]}]
            """));

        Assert.Equal(expectRegexError, errors.Any(e => e.Field == "rules[title-rule].titleRules[0].pattern"));
    }

    [Fact]
    public void Validate_string_title_rule_type_other_than_regex_is_not_checked()
    {
        var errors = _validator.Validate(Doc("""
            [{"id":"title-rule","strategy":"itemTitleExact","titleRules":[{"type":"REGEX","pattern":"(bad"}]}]
            """));

        Assert.DoesNotContain(errors, e => e.Field.EndsWith(".pattern"));
    }

    [Fact]
    public void Validate_empty_regex_strings_are_accepted()
    {
        var errors = _validator.Validate(Doc("""
            [{"id":"my-rule","strategy":"seasonAndEpisodeNumber","seasonRegex":"","episodeRegex":""}]
            """));

        Assert.Empty(errors);
    }

    [Fact]
    public void Validate_non_string_regex_does_not_throw_and_only_reports_schema_error()
    {
        var errors = _validator.Validate(Doc("""
            [{"id":"my-rule","strategy":"seasonAndEpisodeNumber","seasonRegex":5}]
            """));

        var error = Assert.Single(errors);
        Assert.Equal("rules[my-rule].seasonRegex", error.Field);
        Assert.StartsWith("Wrong type: ", error.Message);
    }

    [Fact]
    public void Validate_non_array_rules_does_not_throw_and_reports_type_error()
    {
        var errors = _validator.Validate("""{"topic":"T","media":{"name":"M","type":"show"},"rules":"oops"}""");

        var error = Assert.Single(errors);
        Assert.Equal("rules", error.Field);
        Assert.StartsWith("Wrong type: ", error.Message);
    }

    [Fact]
    public void Validate_non_array_title_rules_does_not_throw_and_reports_type_error()
    {
        var errors = _validator.Validate(Doc("""
            [{"id":"my-rule","strategy":"itemTitleExact","titleRules":"oops"}]
            """));

        var error = Assert.Single(errors);
        Assert.Equal("rules[my-rule].titleRules", error.Field);
        Assert.StartsWith("Wrong type: ", error.Message);
    }

    [Fact]
    public void Validate_missing_rules_does_not_throw_and_reports_required_error()
    {
        var errors = _validator.Validate("""{"topic":"T","media":{"name":"M","type":"show"}}""");

        var error = Assert.Single(errors);
        Assert.Equal("(root)", error.Field);
        Assert.Equal("Required property missing: Required properties [\"rules\"] are not present", error.Message);
    }

    [Fact]
    public void EvaluateSchema_valid_document_returns_no_errors()
    {
        using var doc = JsonDocument.Parse("""{"topic":"T","media":{"name":"M","type":"show"},"rules":[]}""");

        Assert.Empty(RuleSetValidator.EvaluateSchema(doc.RootElement));
    }

    [Fact]
    public void EvaluateSchema_default_filter_removes_wrapper_errors_that_the_unfiltered_result_contains()
    {
        using var doc = JsonDocument.Parse(
            """{"topic":"T","media":{"name":"M","type":"show"},"rules":[{"id":"my-rule","strategy":"nope"}]}""");

        var filtered = RuleSetValidator.EvaluateSchema(doc.RootElement);
        var unfiltered = RuleSetValidator.EvaluateSchema(doc.RootElement, (_, _, _) => false);

        Assert.True(unfiltered.Count > filtered.Count);
        var leaf = Assert.Single(filtered);
        Assert.Equal("rules[my-rule].strategy", leaf.Field);
        Assert.Contains(unfiltered, e => e.Field == "rules[my-rule]");
        Assert.Contains(unfiltered, e => e.Field == "rules");
    }

    [Fact]
    public void EvaluateSchema_falls_back_to_unfiltered_errors_when_everything_is_a_wrapper()
    {
        using var doc = JsonDocument.Parse("""{"topic":"T","media":{"name":"M","type":"show"},"rules":"oops"}""");

        var allWrappers = RuleSetValidator.EvaluateSchema(doc.RootElement, (_, _, _) => true);
        var none = RuleSetValidator.EvaluateSchema(doc.RootElement, (_, _, _) => false);

        Assert.NotEmpty(allWrappers);
        Assert.Equal(Describe(none), Describe(allWrappers));
    }

    [Fact]
    public void EvaluateSchema_wrapper_filter_receives_each_error_keyword()
    {
        using var doc = JsonDocument.Parse(
            """{"topic":"T","media":{"name":"M","type":"show"},"rules":[{"id":"my-rule","strategy":"nope"}]}""");
        var keywords = new List<string>();

        _ = RuleSetValidator.EvaluateSchema(doc.RootElement, (_, keyword, _) =>
        {
            keywords.Add(keyword);
            return false;
        });

        Assert.Contains("enum", keywords);
        Assert.Contains("properties", keywords);
        Assert.Contains("items", keywords);
    }
}
