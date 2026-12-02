using System.IO.Compression;
using System.Net.Http.Json;
using Akka.Actor;
using Akka.Event;
using FunkArr.Core.Actors;
using FunkArr.Core.Configuration;
using FunkArr.Core.Data;
using FunkArr.RuleSet.Manager;
using Microsoft.Extensions.Options;
using Terp.Akka;
using Terp.Diagnostics;

namespace FunkArr.RuleSet.Updater;

public sealed class RuleSetUpdater : ReceiveActor, IWithTimers
{
    private sealed record CheckForUpdates;

    private static readonly TimeSpan _refreshInterval = TimeSpan.FromMinutes(30);

    private readonly IHttpClientFactory _httpClientFactory;
    private readonly IDataFiles _dataFiles;
    private readonly DataPaths _dataPaths;
    private readonly IOptionsMonitor<RuleSetUpdaterOptions> _optionsMonitor;
    private readonly ILoggingAdapter _log = Context.GetLogger();
    private readonly CancellationTokenSource _cts = new();

    public ITimerScheduler Timers { get; set; } = null!;

    public RuleSetUpdater(
        IHttpClientFactory httpClientFactory,
        IDataFiles dataFiles,
        DataPaths dataPaths,
        IOptionsMonitor<RuleSetUpdaterOptions> optionsMonitor)
    {
        _httpClientFactory = httpClientFactory;
        _dataFiles = dataFiles;
        _dataPaths = dataPaths;
        _optionsMonitor = optionsMonitor;

        ReceiveAsync<CheckForUpdates>(_ => HandleCheckForUpdates(_cts.Token));
    }

    protected override void PreStart()
    {
        if (!_optionsMonitor.CurrentValue.RefreshEnabled)
        {
            _log.Info("Community ruleset refresh is disabled");
            return;
        }

        Self.Tell(new CheckForUpdates());
    }

    protected override void PostStop()
    {
        _cts.Cancel();
        _cts.Dispose();
        base.PostStop();
    }

    private async Task HandleCheckForUpdates(CancellationToken ct)
    {
        Telemetry.UpdateChecks.Up();

        try
        {
            await DoCheckForUpdates(ct);
        }
        catch (Exception ex)
        {
            Telemetry.UpdateErrors.Up();
            _log.Warning(ex, "Failed to check for community ruleset updates");
        }

        ScheduleNext();
    }

    private void ScheduleNext()
        => Timers.StartSingleTimer("refresh", new CheckForUpdates(), _refreshInterval);

    private async Task DoCheckForUpdates(CancellationToken ct)
    {
        var rulesetsDir = _dataPaths.CommunityRuleSets;
        var versionFile = _dataPaths.RuleSetVersion;

        var localVersion = _dataFiles.Exists(versionFile)
            ? _dataFiles.ReadText(versionFile).Trim()
            : null;

        var release = await FindRelease(ct);
        if (release is null)
        {
            return;
        }

        if (localVersion is not null && localVersion == release.Value.Version)
        {
            _log.Debug("Community rulesets already at version {Version}", localVersion);
            return;
        }

        if (release.Value.AssetUrl is null)
        {
            _log.Warning("Release {Tag} has no rulesets.zip asset", release.Value.Tag);
            return;
        }

        _log.Info("Updating community rulesets from {OldVersion} to {NewVersion}",
            localVersion ?? "(none)", release.Value.Version);

        using var downloadClient = _httpClientFactory.CreateClient("GitHub");
        var zipBytes = await downloadClient.GetByteArrayAsync(release.Value.AssetUrl, ct);

        var tempDir = Path.Join(_dataPaths.Temp, $"rulesets-{Guid.NewGuid():N}");

        try
        {
            _dataFiles.CreateDirectory(tempDir);

            using var stream = new MemoryStream(zipBytes);
            await using var archive = new ZipArchive(stream, ZipArchiveMode.Read);
            await archive.ExtractToDirectoryAsync(tempDir, ct);

            var extractedRulesets = Path.Join(tempDir, "rulesets");
            var sourceDir = _dataFiles.Exists(extractedRulesets) ? extractedRulesets : tempDir;
            _dataFiles.ReplaceDirectory(sourceDir, rulesetsDir);
            _dataFiles.WriteText(versionFile, release.Value.Version);

            _log.Info("Community rulesets updated to version {Version}", release.Value.Version);
            Telemetry.UpdatesApplied.Up();

            var manager = await Context.GetActorAsync<IRuleSetManager>();
            manager.Tell(new RuleSetManager.ScanRuleSets());
        }
        catch (Exception ex)
        {
            Telemetry.UpdateErrors.Up();
            _log.Error(ex, "Failed to extract community rulesets");
        }
        finally
        {
            _dataFiles.Remove(tempDir);
        }
    }

    private async Task<ReleaseInfo?> FindRelease(CancellationToken ct)
    {
        var opts = _optionsMonitor.CurrentValue;
        var url = $"repos/{opts.Repository}/releases";

        using var client = _httpClientFactory.CreateClient("GitHub");
        using var response = await client.GetAsync(url, ct);
        if (!response.IsSuccessStatusCode)
        {
            _log.Warning("GitHub API returned {StatusCode} for {Url}", (int)response.StatusCode, url);
            return null;
        }

        var releases = await response.Content.ReadFromJsonAsync<GitHubRelease[]>(ct);
        if (releases is null)
        {
            return null;
        }

        var match = releases.FirstOrDefault(r =>
            r.TagName is not null &&
            r.TagName.StartsWith("rulesets-v", StringComparison.Ordinal) &&
            (opts.Version == "latest" || r.TagName["rulesets-v".Length..] == opts.Version));

        if (match?.TagName is null)
        {
            if (opts.Version != "latest")
            {
                _log.Warning("Pinned version {Version} not found in releases", opts.Version);
            }

            return null;
        }

        var version = match.TagName["rulesets-v".Length..];
        var assetUrl = match.Assets?
            .FirstOrDefault(a => a.Name == "rulesets.zip")
            ?.BrowserDownloadUrl;

        return new ReleaseInfo(match.TagName, version, assetUrl);
    }

    private readonly record struct ReleaseInfo(string Tag, string Version, string? AssetUrl);
}
