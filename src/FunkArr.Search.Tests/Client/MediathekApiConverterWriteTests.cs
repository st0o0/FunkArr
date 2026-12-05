using System.Text;
using System.Text.Json;
using FunkArr.Search.Client;

namespace FunkArr.Search.Tests.Client;

public sealed class MediathekApiConverterWriteTests
{
    [Fact]
    public void Empty_string_converter_write_emits_json_null_for_null()
    {
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream))
        {
            new EmptyStringToNullConverter().Write(writer, null, new JsonSerializerOptions());
        }

        Assert.Equal("null", Encoding.UTF8.GetString(stream.ToArray()));
    }
}
