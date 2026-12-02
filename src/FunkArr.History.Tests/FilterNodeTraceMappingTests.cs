using FunkArr.Messages.Scoring;
using FunkArr.Messages.Scoring.History;
using FunkArr.Persistence.Events.ScoringHistory;

namespace FunkArr.History.Tests;

public sealed class FilterNodeTraceMappingTests
{
    [Fact]
    public void ToPersistence_writes_exactly_the_enum_ToString_text_for_every_field_and_op()
    {
        foreach (var field in Enum.GetValues<FilterField>())
        {
            foreach (var op in Enum.GetValues<FilterOp>())
            {
                var persisted = new FilterNodeTrace(field, op, "v", "a", true, false, null).ToPersistence();

                Assert.Equal(field.ToString(), persisted.Field);
                Assert.Equal(op.ToString(), persisted.Op);
            }
        }
    }

    [Theory]
    [InlineData("Unknown", FilterField.Unknown)]
    [InlineData("Title", FilterField.Title)]
    [InlineData("Topic", FilterField.Topic)]
    [InlineData("Channel", FilterField.Channel)]
    [InlineData("Description", FilterField.Description)]
    [InlineData("Duration", FilterField.Duration)]
    [InlineData("Timestamp", FilterField.Timestamp)]
    [InlineData("title", FilterField.Title)]
    public void ToDomain_reads_the_stored_field_text(string stored, FilterField expected)
    {
        var persisted = new PersistedFilterNodeTrace(stored, "Eq", "v", "a", true, false, null);

        Assert.Equal(expected, persisted.ToDomain().Field);
    }

    [Theory]
    [InlineData("Unknown", FilterOp.Unknown)]
    [InlineData("Eq", FilterOp.Eq)]
    [InlineData("Contains", FilterOp.Contains)]
    [InlineData("NotContains", FilterOp.NotContains)]
    [InlineData("GreaterThan", FilterOp.GreaterThan)]
    [InlineData("LessThan", FilterOp.LessThan)]
    [InlineData("Regex", FilterOp.Regex)]
    [InlineData("contains", FilterOp.Contains)]
    public void ToDomain_reads_the_stored_op_text(string stored, FilterOp expected)
    {
        var persisted = new PersistedFilterNodeTrace("Title", stored, "v", "a", true, false, null);

        Assert.Equal(expected, persisted.ToDomain().Op);
    }

    [Fact]
    public void ToDomain_reads_group_nodes_without_field_and_op_as_null()
    {
        var persisted = new PersistedFilterNodeTrace(null, null, null, null, true, false, null);

        var restored = persisted.ToDomain();

        Assert.Null(restored.Field);
        Assert.Null(restored.Op);
    }

    [Fact]
    public void ToDomain_reads_unrecognised_text_as_null()
    {
        var persisted = new PersistedFilterNodeTrace("nonsense", "equals", "v", "a", true, false, null);

        var restored = persisted.ToDomain();

        Assert.Null(restored.Field);
        Assert.Null(restored.Op);
    }
}
