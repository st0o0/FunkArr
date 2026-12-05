using FunkArr.Messages;
using FunkArr.Messages.Enrichment;
using FunkArr.Messages.Scoring;

namespace FunkArr.RuleSet.Tests;

public sealed class RuleSetEnumMappingParseTests
{
    [Theory]
    [InlineData("title", FilterField.Title)]
    [InlineData("topic", FilterField.Topic)]
    [InlineData("channel", FilterField.Channel)]
    [InlineData("description", FilterField.Description)]
    [InlineData("duration", FilterField.Duration)]
    [InlineData("timestamp", FilterField.Timestamp)]
    public void TryParseFilterField_maps_every_member(string input, FilterField expected)
    {
        Assert.True(RuleSetEnumMapping.TryParseFilterField(input, out var result));
        Assert.Equal(expected, result);
    }

    [Theory]
    [InlineData("")]
    [InlineData("unknown")]
    [InlineData("Title")]
    [InlineData(" title")]
    public void TryParseFilterField_rejects_invalid_and_leaves_default(string input)
    {
        Assert.False(RuleSetEnumMapping.TryParseFilterField(input, out var result));
        Assert.Equal(FilterField.Unknown, result);
    }

    [Theory]
    [InlineData("eq", FilterOp.Eq)]
    [InlineData("contains", FilterOp.Contains)]
    [InlineData("notContains", FilterOp.NotContains)]
    [InlineData("greaterThan", FilterOp.GreaterThan)]
    [InlineData("lessThan", FilterOp.LessThan)]
    [InlineData("regex", FilterOp.Regex)]
    public void TryParseFilterOp_maps_every_member(string input, FilterOp expected)
    {
        Assert.True(RuleSetEnumMapping.TryParseFilterOp(input, out var result));
        Assert.Equal(expected, result);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("unknown")]
    [InlineData("Eq")]
    public void TryParseFilterOp_rejects_invalid_and_leaves_default(string? input)
    {
        Assert.False(RuleSetEnumMapping.TryParseFilterOp(input, out var result));
        Assert.Equal(FilterOp.Unknown, result);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("unknown")]
    [InlineData("Static")]
    public void TryParseTitlePartType_rejects_invalid_and_leaves_default(string? input)
    {
        Assert.False(RuleSetEnumMapping.TryParseTitlePartType(input, out var result));
        Assert.Equal(TitlePartType.Unknown, result);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("Show")]
    [InlineData("tv")]
    public void TryParseMediaType_rejects_invalid_and_leaves_default(string? input)
    {
        Assert.False(RuleSetEnumMapping.TryParseMediaType(input, out var result));
        Assert.Equal(MediaType.Unknown, result);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("unknown")]
    [InlineData("TitleExact")]
    public void TryParseStrategy_rejects_invalid_and_leaves_default(string? input)
    {
        Assert.False(RuleSetEnumMapping.TryParseStrategy(input, out var result));
        Assert.Equal(IdentificationStrategy.Unknown, result);
    }

    [Fact]
    public void ToDiskValue_throws_for_undefined_enum_values()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => ((IdentificationStrategy)99).ToDiskValue());
        Assert.Throws<ArgumentOutOfRangeException>(() => ((FilterField)99).ToDiskValue());
        Assert.Throws<ArgumentOutOfRangeException>(() => ((FilterOp)99).ToDiskValue());
        Assert.Throws<ArgumentOutOfRangeException>(() => ((TitlePartType)99).ToDiskValue());
        Assert.Throws<ArgumentOutOfRangeException>(() => ((EnrichmentMethod)99).ToDiskValue());
        Assert.Throws<ArgumentOutOfRangeException>(() => ((RuntimeMode)99).ToDiskValue());
        Assert.Throws<ArgumentOutOfRangeException>(() => ((MediaType)99).ToDiskValue());
    }

    [Fact]
    public void ToDiskValue_throws_for_unknown_members()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => IdentificationStrategy.Unknown.ToDiskValue());
        Assert.Throws<ArgumentOutOfRangeException>(() => FilterField.Unknown.ToDiskValue());
        Assert.Throws<ArgumentOutOfRangeException>(() => FilterOp.Unknown.ToDiskValue());
        Assert.Throws<ArgumentOutOfRangeException>(() => TitlePartType.Unknown.ToDiskValue());
        Assert.Throws<ArgumentOutOfRangeException>(() => EnrichmentMethod.Unknown.ToDiskValue());
        Assert.Throws<ArgumentOutOfRangeException>(() => RuntimeMode.Unknown.ToDiskValue());
        Assert.Throws<ArgumentOutOfRangeException>(() => MediaType.Unknown.ToDiskValue());
    }
}
