using System.IO.Abstractions;
using System.Text.Json.Nodes;
using FunkArr.Core.Configuration;
using FunkArr.Core.Data;
using FunkArr.RuleSet.DiskModel;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace FunkArr.RuleSet.Tests;

public sealed class RuleSetStoreFileTests : IDisposable
{
    private readonly string _tempDir;
    private readonly string _communityDir;
    private readonly string _localDir;
    private readonly RuleSetStore _store;

    public RuleSetStoreFileTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), $"funkarr-test-{Guid.NewGuid():N}");
        var dataPaths = new DataPaths(
            Options.Create(new FunkArrOptions { DataPath = _tempDir }),
            Options.Create(new DownloadOptions()));
        _communityDir = dataPaths.CommunityRuleSets;
        _localDir = dataPaths.LocalRuleSets;
        Directory.CreateDirectory(_tempDir);
        _store = new RuleSetStore(new DataFiles(new FileSystem(), NullLogger<DataFiles>.Instance), dataPaths);
    }

    private const string Json = """{"topic":"T","media":{"name":"T","type":"show"},"rules":[]}""";

    [Fact]
    public void SaveLocal_creates_missing_local_directory_and_writes_file()
    {
        Assert.False(Directory.Exists(_localDir));

        var json = _store.SaveLocal("fresh", new DiskRuleSet { Topic = "Fresh", Rules = [] });

        var path = Path.Combine(_localDir, "fresh.json");
        Assert.True(File.Exists(path));
        Assert.Equal(json, File.ReadAllText(path));
    }

    [Fact]
    public void SaveLocal_writes_indented_camel_case_json_without_null_members()
    {
        var json = _store.SaveLocal("fmt", new DiskRuleSet { Topic = "Fmt", Rules = [] });

        var node = JsonNode.Parse(json)?.AsObject();
        Assert.NotNull(node);
        Assert.Equal("Fmt", node["topic"]?.GetValue<string>());
        Assert.False(node.ContainsKey("aliases"));
        Assert.Contains(Environment.NewLine, json);
    }

    [Fact]
    public void ExistsCommunity_and_ExistsLocal_reflect_files()
    {
        Directory.CreateDirectory(_communityDir);
        File.WriteAllText(Path.Combine(_communityDir, "only-c.json"), Json);

        Assert.True(_store.ExistsCommunity("only-c"));
        Assert.False(_store.ExistsLocal("only-c"));
        Assert.False(_store.ExistsCommunity("missing"));
    }

    [Fact]
    public void ExportMergedJson_returns_null_when_nothing_exists() =>
        Assert.Null(_store.ExportMergedJson("missing"));

    [Fact]
    public void ExportMergedJson_removes_standalone_and_disable_members()
    {
        Directory.CreateDirectory(_communityDir);
        File.WriteAllText(
            Path.Combine(_communityDir, "exp.json"),
            """{"topic":"Exp","standalone":true,"disable":["x"],"media":{"name":"E","type":"show"},"rules":[]}""");

        var exported = _store.ExportMergedJson("exp");

        Assert.NotNull(exported);
        var node = JsonNode.Parse(exported)?.AsObject();
        Assert.NotNull(node);
        Assert.False(node.ContainsKey("standalone"));
        Assert.False(node.ContainsKey("disable"));
        Assert.Equal("Exp", node["topic"]?.GetValue<string>());
        Assert.Equal("show", node["media"]?["type"]?.GetValue<string>());
    }

    [Fact]
    public void ExportMergedJson_applies_local_overlay_on_community()
    {
        Directory.CreateDirectory(_communityDir);
        Directory.CreateDirectory(_localDir);
        File.WriteAllText(
            Path.Combine(_communityDir, "ov.json"),
            """{"topic":"Base","rules":[{"id":"a","priority":2},{"id":"b","priority":1}]}""");
        File.WriteAllText(
            Path.Combine(_localDir, "ov.json"),
            """{"topic":"Ignored","disable":["a"],"rules":[{"id":"c","priority":0}]}""");

        var exported = _store.ExportMergedJson("ov");

        Assert.NotNull(exported);
        var node = JsonNode.Parse(exported)?.AsObject();
        Assert.NotNull(node);
        Assert.Equal("Base", node["topic"]?.GetValue<string>());
        Assert.Equal(["c", "b"], node["rules"]?.AsArray().Select(r => r?["id"]?.GetValue<string>()));
        Assert.False(node.ContainsKey("disable"));
    }

    [Fact]
    public void CheckPaths_reports_nothing_for_missing_ruleset()
    {
        var paths = _store.CheckPaths("missing");

        Assert.Null(paths.CommunityPath);
        Assert.Null(paths.LocalPath);
        Assert.Null(paths.CommunityModified);
        Assert.Null(paths.LocalModified);
    }

    [Fact]
    public void CheckPaths_reports_community_only_with_modified_time()
    {
        Directory.CreateDirectory(_communityDir);
        var path = Path.Combine(_communityDir, "c.json");
        File.WriteAllText(path, Json);
        var stamp = new DateTime(2024, 3, 4, 5, 6, 7, DateTimeKind.Utc);
        File.SetLastWriteTimeUtc(path, stamp);

        var paths = _store.CheckPaths("c");

        Assert.Equal(path, paths.CommunityPath);
        Assert.Equal(stamp, paths.CommunityModified);
        Assert.Null(paths.LocalPath);
        Assert.Null(paths.LocalModified);
    }

    [Fact]
    public void CheckPaths_reports_local_only_with_modified_time()
    {
        Directory.CreateDirectory(_localDir);
        var path = Path.Combine(_localDir, "l.json");
        File.WriteAllText(path, Json);
        var stamp = new DateTime(2023, 1, 2, 3, 4, 5, DateTimeKind.Utc);
        File.SetLastWriteTimeUtc(path, stamp);

        var paths = _store.CheckPaths("l");

        Assert.Null(paths.CommunityPath);
        Assert.Null(paths.CommunityModified);
        Assert.Equal(path, paths.LocalPath);
        Assert.Equal(stamp, paths.LocalModified);
    }

    [Fact]
    public void CheckPaths_reports_both_sides_with_their_own_modified_times()
    {
        Directory.CreateDirectory(_communityDir);
        Directory.CreateDirectory(_localDir);
        var communityPath = Path.Combine(_communityDir, "b.json");
        var localPath = Path.Combine(_localDir, "b.json");
        File.WriteAllText(communityPath, Json);
        File.WriteAllText(localPath, Json);
        var communityStamp = new DateTime(2020, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        var localStamp = new DateTime(2022, 2, 2, 0, 0, 0, DateTimeKind.Utc);
        File.SetLastWriteTimeUtc(communityPath, communityStamp);
        File.SetLastWriteTimeUtc(localPath, localStamp);

        var paths = _store.CheckPaths("b");

        Assert.Equal(communityPath, paths.CommunityPath);
        Assert.Equal(communityStamp, paths.CommunityModified);
        Assert.Equal(localPath, paths.LocalPath);
        Assert.Equal(localStamp, paths.LocalModified);
    }

    [Fact]
    public void Scan_reports_modified_times_for_community_local_and_merged_entries()
    {
        Directory.CreateDirectory(_communityDir);
        Directory.CreateDirectory(_localDir);
        var cOnly = Path.Combine(_communityDir, "c-only.json");
        var both = Path.Combine(_communityDir, "both.json");
        var bothLocal = Path.Combine(_localDir, "both.json");
        var lOnly = Path.Combine(_localDir, "l-only.json");
        foreach (var p in new[] { cOnly, both, bothLocal, lOnly })
        {
            File.WriteAllText(p, Json);
        }

        var t1 = new DateTime(2021, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        var t2 = new DateTime(2021, 2, 1, 0, 0, 0, DateTimeKind.Utc);
        var t3 = new DateTime(2021, 3, 1, 0, 0, 0, DateTimeKind.Utc);
        var t4 = new DateTime(2021, 4, 1, 0, 0, 0, DateTimeKind.Utc);
        File.SetLastWriteTimeUtc(cOnly, t1);
        File.SetLastWriteTimeUtc(both, t2);
        File.SetLastWriteTimeUtc(bothLocal, t3);
        File.SetLastWriteTimeUtc(lOnly, t4);

        var result = _store.Scan();

        Assert.Equal(new RuleSet.Manager.RuleSetPaths(cOnly, null, t1, null), result["c-only"]);
        Assert.Equal(new RuleSet.Manager.RuleSetPaths(both, bothLocal, t2, t3), result["both"]);
        Assert.Equal(new RuleSet.Manager.RuleSetPaths(null, lOnly, null, t4), result["l-only"]);
    }

    [Fact]
    public void Scan_ignores_non_json_files()
    {
        Directory.CreateDirectory(_communityDir);
        File.WriteAllText(Path.Combine(_communityDir, "a.json"), Json);
        File.WriteAllText(Path.Combine(_communityDir, "a.txt"), Json);

        var result = _store.Scan();

        Assert.Equal(["a"], result.Keys);
    }

    public void Dispose()
    {
        try
        {
            Directory.Delete(_tempDir, true);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Trace.WriteLine($"Test cleanup failed: {ex.Message}");
        }
    }
}
