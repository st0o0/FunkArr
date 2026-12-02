using System.Diagnostics;
using System.Net.Http.Json;
using System.Text.Json.Serialization;
using FunkArr.Core.Configuration;
using FunkArr.Core.Json;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Terp.Diagnostics;

namespace FunkArr.Enrichment.Tmdb;

public sealed class TmdbClient(HttpClient httpClient, IOptionsMonitor<TmdbOptions> options, IMemoryCache cache, ILogger<TmdbClient> log)
{
    private static readonly TimeSpan _movieTtl = TimeSpan.FromDays(7);

    public bool IsConfigured => !string.IsNullOrEmpty(options.CurrentValue.ApiKey);

    public async Task<TmdbMovieData?> GetMovieDataAsync(int tmdbId, CancellationToken ct)
    {
        var cacheKey = $"tmdb:movie:{tmdbId}";
        if (cache.TryGetValue(cacheKey, out TmdbMovieData? cached))
        {
            log.LogDebug("TMDB cache hit for movie {TmdbId}", tmdbId);
            Telemetry.Requests.Up(new KeyValuePair<string, object?>("api", "tmdb"), new KeyValuePair<string, object?>("status", "hit"));
            return cached;
        }

        log.LogDebug("TMDB cache miss for movie {TmdbId}, fetching", tmdbId);
        Telemetry.Requests.Up(new KeyValuePair<string, object?>("api", "tmdb"), new KeyValuePair<string, object?>("status", "miss"));
        var sw = Stopwatch.StartNew();
        var movie = await FetchMovieAsync(tmdbId, ct);
        if (movie is null)
        {
            Telemetry.Duration.Record(sw.Elapsed.TotalSeconds, new KeyValuePair<string, object?>("api", "tmdb"));
            return null;
        }

        var altTitles = await FetchAlternativeTitlesAsync(tmdbId, ct);
        Telemetry.Duration.Record(sw.Elapsed.TotalSeconds, new KeyValuePair<string, object?>("api", "tmdb"));
        var data = new TmdbMovieData(movie, altTitles);
        cache.Set(cacheKey, data, new MemoryCacheEntryOptions { AbsoluteExpirationRelativeToNow = _movieTtl, Size = 1 });
        return data;
    }

    public async Task<TmdbMovieData?> FindByImdbIdAsync(string imdbId, CancellationToken ct)
    {
        var url = QueryHelpers.AddQueryString($"find/{imdbId}", new Dictionary<string, string?>
        {
            ["api_key"] = ApiKey(),
            ["external_source"] = "imdb_id"
        });
        var result = await FetchAsync<TmdbFindResponse>(url, ct);
        var movie = result?.MovieResults is { Length: > 0 } ? result.MovieResults[0] : null;

        if (movie is null)
        {
            return null;
        }

        var cacheKey = $"tmdb:movie:{movie.Id}";
        if (cache.TryGetValue(cacheKey, out TmdbMovieData? cached))
        {
            return cached;
        }

        var altTitles = await FetchAlternativeTitlesAsync(movie.Id, ct);
        var data = new TmdbMovieData(movie, altTitles);
        cache.Set(cacheKey, data, new MemoryCacheEntryOptions { AbsoluteExpirationRelativeToNow = _movieTtl, Size = 1 });
        return data;
    }

    private async Task<TmdbMovie?> FetchMovieAsync(int tmdbId, CancellationToken ct)
    {
        var url = QueryHelpers.AddQueryString($"movie/{tmdbId}", "api_key", ApiKey());
        return await FetchAsync<TmdbMovie>(url, ct);
    }

    private async Task<string[]> FetchAlternativeTitlesAsync(int tmdbId, CancellationToken ct)
    {
        var url = QueryHelpers.AddQueryString($"movie/{tmdbId}/alternative_titles", "api_key", ApiKey());
        var result = await FetchAsync<TmdbAlternativeTitlesResponse>(url, ct);
        return result?.Titles?.Select(t => t.Title).Where(t => t is not null).Cast<string>().ToArray() ?? [];
    }

    private string ApiKey()
    {
        var key = options.CurrentValue.ApiKey;
        if (string.IsNullOrEmpty(key))
        {
            throw new InvalidOperationException("TMDB API key is not configured");
        }

        return key;
    }

    private async Task<T?> FetchAsync<T>(string url, CancellationToken ct) where T : class
    {
        var response = await httpClient.GetAsync(url, ct);
        if (!response.IsSuccessStatusCode)
        {
            var urlPath = url.Split('?')[0];
            var statusCode = (int)response.StatusCode;

            if (statusCode == 404)
            {
                log.LogDebug("TMDB not found: {StatusCode} for {UrlPath}", statusCode, urlPath);
                return null;
            }

            if (statusCode == 429 || statusCode >= 500)
            {
                log.LogWarning("TMDB transient error: {StatusCode} for {UrlPath}", statusCode, urlPath);
                response.EnsureSuccessStatusCode();
            }

            log.LogWarning("TMDB request failed: {StatusCode} for {UrlPath}", statusCode, urlPath);
            return null;
        }

        return await response.Content.ReadFromJsonAsync<T>(JsonDefaults.ExternalApi, ct);
    }
}

public sealed record TmdbMovie(
    [property: JsonPropertyName("id")] int Id,
    [property: JsonPropertyName("title")] string? Title,
    [property: JsonPropertyName("original_title")] string? OriginalTitle,
    [property: JsonPropertyName("release_date")] string? ReleaseDate,
    [property: JsonPropertyName("runtime")] int? Runtime,
    [property: JsonPropertyName("imdb_id")] string? ImdbId);

public sealed record TmdbMovieData(TmdbMovie Movie, string[] AltTitles);

file sealed class TmdbFindResponse
{
    [JsonPropertyName("movie_results")]
    public TmdbMovie[]? MovieResults { get; set; }
}

file sealed class TmdbAlternativeTitlesResponse
{
    [JsonPropertyName("titles")]
    public TmdbAlternativeTitle[]? Titles { get; set; }
}

file sealed class TmdbAlternativeTitle
{
    [JsonPropertyName("title")]
    public string? Title { get; set; }
}
