using System.Text.Json;
using FunkArr.Messages.Mediathek;
using FunkArr.Search.Client;

namespace FunkArr.Search.Tests.Client;

public sealed class MediathekQueryBuilderFromMessageTests
{
    private static JsonElement Build(QueryMediathek query)
    {
        using var doc = JsonDocument.Parse(MediathekQueryBuilder.FromMessage(query).Build());
        return doc.RootElement.Clone();
    }

    [Fact]
    public void Missing_sort_by_and_order_default_to_timestamp_descending()
    {
        var root = Build(new QueryMediathek([], null, null, false, 0, 15, null, null));

        Assert.Equal("timestamp", root.GetProperty("sortBy").GetString());
        Assert.Equal("desc", root.GetProperty("sortOrder").GetString());
    }

    [Fact]
    public void Explicit_sort_by_and_order_are_passed_through()
    {
        var root = Build(new QueryMediathek([], "duration", "asc", false, 0, 15, null, null));

        Assert.Equal("duration", root.GetProperty("sortBy").GetString());
        Assert.Equal("asc", root.GetProperty("sortOrder").GetString());
    }

    [Fact]
    public void Maps_paging_future_duration_range_and_query_fields()
    {
        var root = Build(new QueryMediathek(
            [new MediathekQueryField(["topic", "title"], "Tatort"), new MediathekQueryField(["channel"], "ARD")],
            null, null, true, 30, 50, 300, 7200));

        Assert.True(root.GetProperty("future").GetBoolean());
        Assert.Equal(30, root.GetProperty("offset").GetInt32());
        Assert.Equal(50, root.GetProperty("size").GetInt32());
        Assert.Equal(300, root.GetProperty("duration_min").GetInt32());
        Assert.Equal(7200, root.GetProperty("duration_max").GetInt32());
        var queries = root.GetProperty("queries");
        Assert.Equal(2, queries.GetArrayLength());
        Assert.Equal(["topic", "title"], queries[0].GetProperty("fields").EnumerateArray().Select(f => f.GetString()));
        Assert.Equal("Tatort", queries[0].GetProperty("query").GetString());
        Assert.Equal("ARD", queries[1].GetProperty("query").GetString());
    }
}
