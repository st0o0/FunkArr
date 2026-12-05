using System.Reflection;
using System.Text.RegularExpressions;

namespace FunkArr.Search.Tests;

public sealed class VariantDetectorTimeoutTests
{
    private static readonly MethodInfo MatchesMethod =
        typeof(VariantDetector).GetMethod("Matches", BindingFlags.NonPublic | BindingFlags.Static)
        ?? throw new InvalidOperationException("VariantDetector.Matches not found");

    private static bool Matches(Regex pattern, string? value) => (bool)MatchesMethod.Invoke(null, [pattern, value])!;

    [Fact]
    public void Matches_treats_a_regex_timeout_as_no_match()
    {
        // Catastrophic backtracking: the trailing "!" forces exponential work, so the 1 ms limit always fires.
        var pattern = new Regex("^(a+)+$", RegexOptions.None, TimeSpan.FromMilliseconds(1));

        Assert.False(Matches(pattern, new string('a', 64) + "!"));
    }

    [Theory]
    [InlineData("hello AD world", true)]
    [InlineData("hello world", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void Matches_reports_whether_the_pattern_matches_non_empty_values(string? value, bool expected)
    {
        Assert.Equal(expected, Matches(new Regex(@"\bAD\b"), value));
    }
}
