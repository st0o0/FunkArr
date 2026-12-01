using System.Text.Json;

namespace FunkArr.Core.Json;

public static class JsonDefaults
{
    public static readonly JsonSerializerOptions Api = new(JsonSerializerDefaults.Web);

    public static readonly JsonSerializerOptions ExternalApi = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };
}
