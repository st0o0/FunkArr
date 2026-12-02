using FunkArr.Api.Extensions;
using FunkArr.Api.HealthChecks;
using FunkArr.Api.Infrastructure;
using FunkArr.Api.Models.System;
using FunkArr.Api.Validation;
using FunkArr.Core;
using FunkArr.Core.Configuration;
using FunkArr.Core.Data;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Options;

namespace FunkArr.Api;

public static class SystemApiEndpoints
{
    private const string DefaultApiKey = "funkarr-default-api-key";
    private static readonly TimeSpan _httpTimeout = TimeSpan.FromSeconds(3);
    private static readonly System.Text.Json.JsonSerializerOptions _sseJsonOptions = Core.Json.JsonDefaults.Api;

    public static WebApplication MapSystemApi(this WebApplication app)
    {
        var group = app.MapGroup("/api/system")
            .WithTags("System")
            .AddEndpointFilter<ValidationEndpointFilter>()
            .AddEndpointFilter<EndpointExceptionFilter>();
        group.WithRequestTimeout(TimeSpan.FromSeconds(15));

        group.MapGet("/setup", async (
            IOptionsMonitor<FunkArrOptions> options,
            IOptionsMonitor<TvdbOptions> tvdbOptions,
            IOptionsMonitor<TmdbOptions> tmdbOptions,
            DataPaths dataPaths,
            IDataFiles dataFiles,
            IHttpClientFactory httpClientFactory,
            HttpContext ctx,
            CancellationToken ct) =>
        {
            var opts = options.CurrentValue;
            var selfBaseUrl = $"{ctx.Request.Scheme}://{ctx.Request.Host}";

            var apiKeyCheck = CheckApiKey(opts);
            var mediathekTask = CheckMediathekViewWebAsync(httpClientFactory, ct);
            var dataCheck = CheckDirectory(dataPaths.DataRoot, dataFiles);
            var completeCheck = CheckDirectory(dataPaths.Complete, dataFiles);
            var incompleteCheck = CheckDirectory(dataPaths.Incomplete, dataFiles);
            var indexerTask = CheckSelfEndpoint(httpClientFactory, selfBaseUrl, opts, "/index/api?t=caps&apikey=", ct);
            var downloadApiTask = CheckSelfEndpoint(httpClientFactory, selfBaseUrl, opts, "/download/api?mode=version&apikey=", ct);
            var ffmpegTask = CheckFfmpegAsync(ct);

            await Task.WhenAll(mediathekTask, indexerTask, downloadApiTask, ffmpegTask);

            var checks = new Dictionary<string, CheckResult>
            {
                ["apiKey"] = apiKeyCheck,
                ["mediathekViewWeb"] = await mediathekTask,
                ["dataDirectory"] = dataCheck,
                ["completeDirectory"] = completeCheck,
                ["incompleteDirectory"] = incompleteCheck,
                ["indexerApi"] = await indexerTask,
                ["downloadApi"] = await downloadApiTask,
                ["ffmpeg"] = await ffmpegTask,
                ["tvdbApiKey"] = CheckEnrichmentKey(tvdbOptions.CurrentValue.ApiKey, "Set FunkArr__Tvdb__ApiKey for TV series metadata enrichment"),
                ["tmdbApiKey"] = CheckEnrichmentKey(tmdbOptions.CurrentValue.ApiKey, "Set FunkArr__Tmdb__ApiKey for movie metadata enrichment")
            };

            var port = ctx.Request.Host.Port ?? (ctx.Request.Scheme == "https" ? 443 : 80);
            var connectionInfo = new SetupConnectionInfo(
                BaseUrl: opts.BaseUrl,
                IndexerApiPath: "/index/api",
                DownloadApiPath: "/download/api",
                DefaultPort: port);

            return Results.Ok(new SetupHealthCheck(checks, connectionInfo));
        })
        .WithSummary("Run setup checks")
        .WithDescription("Checks API key, MediathekViewWeb connectivity, data directories, Arr API endpoints, and FFmpeg availability.")
        .Produces<SetupHealthCheck>();

        group.MapGet("/version", (DataPaths dataPaths, IDataFiles dataFiles) =>
        {
            var appVersion = VersionInfo.Version;
            var communityVersion = dataFiles.Exists(dataPaths.RuleSetVersion)
                ? dataFiles.ReadText(dataPaths.RuleSetVersion).Trim()
                : null;
            return Results.Ok(new VersionResponse(appVersion, communityVersion));
        })
        .WithSummary("Get application and ruleset version")
        .WithDescription("Returns the application version and the installed community ruleset version.")
        .Produces<VersionResponse>();

        group.MapGet("/storage", (DataPaths dataPaths) =>
        {
            var complete = GetStorageDirectory(dataPaths.Complete);
            var incomplete = GetStorageDirectory(dataPaths.Incomplete);
            return Results.Ok(new StorageStatusResponse(complete, incomplete));
        })
        .WithSummary("Get storage status")
        .WithDescription("Returns disk space information for the complete and incomplete download directories.")
        .Produces<StorageStatusResponse>();

        group.MapGet("/logs", (RingBufferSink sink) => Results.Ok((object?)sink.GetEntries()))
        .WithSummary("Get recent log entries")
        .Produces<LogEntry[]>();

        group.MapGet("/logs/stream", async (HttpContext ctx, RingBufferSink sink) =>
        {
            ctx.Response.ContentType = "text/event-stream";
            ctx.Response.Headers.CacheControl = "no-cache";
            ctx.Response.Headers.Connection = "keep-alive";

            var ct = ctx.RequestAborted;
            await foreach (var entry in sink.Subscribe(ct))
            {
                var json = System.Text.Json.JsonSerializer.Serialize(entry, _sseJsonOptions);
                await ctx.Response.WriteAsync($"data: {json}\n\n", ct);
                await ctx.Response.Body.FlushAsync(ct);
            }
        })
        .WithSummary("Stream log entries via SSE")
        .ExcludeFromDescription()
        .DisableRequestTimeout();

        group.MapGet("/routes", (IOptionsMonitor<RoutingOptions> routes) =>
        {
            var opts = routes.CurrentValue;
            var definitions = opts.Definitions.Select(d => new RouteDefinitionResponse(d.Name, d.Proxy)).ToArray();
            var channelRoutes = opts.ChannelRoutes.Select(c => new ChannelRouteResponse(c.Pattern, c.Route)).ToArray();
            return Results.Ok(new RoutesResponse(definitions, channelRoutes, opts.Default));
        })
        .WithSummary("Get network route configuration")
        .WithDescription("Returns configured network routes including proxy definitions and channel-to-route mappings.")
        .Produces<RoutesResponse>();

        group.MapGet("/variants", (IOptionsMonitor<VariantOptions> variants) =>
            Results.Ok(variants.CurrentValue.ToApi()))
        .WithSummary("Get broadcast variant policy")
        .WithDescription("Returns for each non-standard broadcast variant (audio description, sign language, plain language, original version) whether it is excluded from or allowed in search results.")
        .Produces<VariantsResponse>();

        return app;
    }

    internal static StorageDirectory GetStorageDirectory(string path)
    {
        try
        {
            var fullPath = Path.GetFullPath(path);
            var driveInfo = new DriveInfo(Path.GetPathRoot(fullPath)!);
            return new StorageDirectory(fullPath, driveInfo.AvailableFreeSpace, driveInfo.TotalSize);
        }
        catch
        {
            return new StorageDirectory(path, 0, 0);
        }
    }

    internal static CheckResult CheckApiKey(FunkArrOptions options)
    {
        var key = options.ApiKey;
        var isDefault = string.Equals(key, DefaultApiKey, StringComparison.Ordinal);
        var masked = key.Length > 3
            ? new string('*', key.Length - 3) + key[^3..]
            : key;

        return isDefault
            ? new CheckResult(CheckStatus.Warn, "API key is still the default, change it for security", Value: key, Masked: masked)
            : new CheckResult(CheckStatus.Ok, Value: key, Masked: masked);
    }

    private static async Task<CheckResult> CheckMediathekViewWebAsync(IHttpClientFactory factory, CancellationToken ct)
    {
        var (reachable, message) = await MediathekViewWebHealthCheck.ProbeAsync(factory, ct);
        return reachable ? CheckResult.Ok() : CheckResult.Fail(message!);
    }

    internal static CheckResult CheckDirectory(string path, IDataFiles dataFiles)
    {
        var (writable, fullPath) = DirectoryHealthCheck.Probe(path, dataFiles);
        return writable
            ? new CheckResult(CheckStatus.Ok, Path: fullPath)
            : new CheckResult(CheckStatus.Fail, $"Directory not writable or does not exist: {fullPath}", Path: fullPath);
    }

    private static async Task<CheckResult> CheckSelfEndpoint(
        IHttpClientFactory factory, string selfBaseUrl, FunkArrOptions options, string pathWithParam, CancellationToken ct)
    {
        try
        {
            using var client = factory.CreateClient();
            client.BaseAddress = new Uri(selfBaseUrl);
            client.Timeout = _httpTimeout;
            var url = $"{pathWithParam}{Uri.EscapeDataString(options.ApiKey)}";
            using var response = await client.GetAsync(url, ct);

            return response.IsSuccessStatusCode
                ? CheckResult.Ok()
                : CheckResult.Fail($"Returned HTTP {(int)response.StatusCode}");
        }
        catch (Exception ex)
        {
            return CheckResult.Fail($"Self-test failed: {ex.Message}");
        }
    }

    internal static CheckResult CheckEnrichmentKey(string apiKey, string hint) =>
        string.IsNullOrWhiteSpace(apiKey)
            ? CheckResult.Warn(hint)
            : CheckResult.Ok();

    internal static async Task<CheckResult> CheckFfmpegAsync(CancellationToken ct)
    {
        var (available, version) = await FfmpegHealthCheck.ProbeAsync(ct);
        return available
            ? new CheckResult(CheckStatus.Ok, Version: version)
            : CheckResult.Warn("FFmpeg not found on PATH, needed for downloads");
    }
}
