using System.Reflection;
using System.Text.Json;
using Json.Schema;

namespace FunkArr.RuleSet.Tests;

/// <summary>
/// Pins the wrapper-error decision of the validator on hand-shaped evaluation results. Through the
/// public API every applicator error of the ruleset schema has an erroring descendant, so the
/// negative branches are only reachable with results that were adjusted after evaluation.
/// </summary>
public sealed class RuleSetValidatorWrapperErrorTests
{
    private static readonly MethodInfo IsWrapperErrorMethod =
        typeof(RuleSetValidator).GetMethod("IsWrapperError", BindingFlags.NonPublic | BindingFlags.Static)
        ?? throw new InvalidOperationException("RuleSetValidator.IsWrapperError not found");

    private static bool IsWrapperError(EvaluationResults node, string keyword, params EvaluationResults[] all) =>
        (bool)IsWrapperErrorMethod.Invoke(null, [node, keyword, all])!;

    private static (EvaluationResults Root, EvaluationResults Failing, EvaluationResults Passing) Evaluate()
    {
        var schema = JsonSchema.FromText(
            """{"properties":{"a":{"type":"string"},"b":{"type":"string"}}}""");
        using var instance = JsonDocument.Parse("""{"a":1,"b":"x"}""");
        var result = schema.Evaluate(instance.RootElement, new EvaluationOptions { OutputFormat = OutputFormat.List });
        var details = result.Details!;
        return (
            details.Single(d => d.EvaluationPath.ToString() == ""),
            details.Single(d => d.EvaluationPath.ToString() == "/properties/a"),
            details.Single(d => d.EvaluationPath.ToString() == "/properties/b"));
    }

    [Fact]
    public void Applicator_error_with_failing_erroring_descendant_is_a_wrapper()
    {
        var (root, failing, _) = Evaluate();

        Assert.False(failing.IsValid);
        Assert.NotEmpty(failing.Errors!);
        Assert.True(IsWrapperError(root, "properties", root, failing));
    }

    [Fact]
    public void Applicator_error_with_only_valid_descendants_is_not_a_wrapper()
    {
        var (root, _, passing) = Evaluate();

        Assert.True(passing.IsValid);
        Assert.False(IsWrapperError(root, "properties", root, passing));
    }

    [Fact]
    public void Failing_descendant_without_errors_does_not_make_a_wrapper()
    {
        var (root, failing, _) = Evaluate();
        failing.Errors = null;

        Assert.False(IsWrapperError(root, "properties", root, failing));
    }

    [Fact]
    public void Failing_descendant_with_empty_errors_does_not_make_a_wrapper()
    {
        var (root, failing, _) = Evaluate();
        failing.Errors = [];

        Assert.False(IsWrapperError(root, "properties", root, failing));
    }

    [Fact]
    public void Failing_descendant_under_another_keyword_does_not_make_a_wrapper()
    {
        var (root, failing, _) = Evaluate();

        Assert.False(IsWrapperError(root, "items", root, failing));
    }

    [Fact]
    public void Node_alone_is_not_its_own_wrapper_evidence()
    {
        var (root, _, _) = Evaluate();

        Assert.False(IsWrapperError(root, "properties", root));
    }

    [Fact]
    public void Non_applicator_keyword_is_never_a_wrapper()
    {
        var (root, failing, _) = Evaluate();

        Assert.False(IsWrapperError(root, "type", root, failing));
    }
}
