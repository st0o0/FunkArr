using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using FunkArr.Messages;
using FunkArr.Messages.Enrichment;
using FunkArr.Messages.Scoring;

namespace FunkArr.RuleSet.DiskModel;

public static class DiskJsonOptions
{
    public static readonly JsonSerializerOptions Default = CreateOptions();

    public static readonly JsonSerializerOptions WriteFormatted = CreateOptions(options =>
    {
        options.WriteIndented = true;
        options.Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping;
    });

    private static JsonSerializerOptions CreateOptions(Action<JsonSerializerOptions>? configure = null)
    {
        var options = new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
        };

        AddDiskEnumConverters(options);
        configure?.Invoke(options);
        return options;
    }

    private static void AddDiskEnumConverters(JsonSerializerOptions options)
    {
        options.Converters.Add(new JsonStringEnumConverter<MediaType>(JsonNamingPolicy.CamelCase));
        options.Converters.Add(new JsonStringEnumConverter<FilterField>(JsonNamingPolicy.CamelCase));
        options.Converters.Add(new JsonStringEnumConverter<FilterOp>(JsonNamingPolicy.CamelCase));
        options.Converters.Add(new JsonStringEnumConverter<TitlePartType>(JsonNamingPolicy.CamelCase));
        options.Converters.Add(new JsonStringEnumConverter<EnrichmentMethod>(JsonNamingPolicy.CamelCase));
        options.Converters.Add(new JsonStringEnumConverter<RuntimeMode>(JsonNamingPolicy.CamelCase));
    }
}
