namespace FunkArr.Enrichment.Tests;

public sealed class LevenshteinDistanceEdgeCaseTests
{
    // Empty/empty and empty/text are covered by LevenshteinDistanceTests; only the trimming case is added here.
    [Fact]
    public void Two_blank_strings_are_identical_after_trimming()
    {
        Assert.Equal(1.0f, LevenshteinDistance.Similarity("  ", ""));
    }

    [Fact]
    public void Blank_string_against_text_has_no_similarity()
    {
        Assert.Equal(0.0f, LevenshteinDistance.Similarity("  ", "a"));
        Assert.Equal(0.0f, LevenshteinDistance.Similarity("a", "  "));
    }
}
