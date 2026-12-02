using System.IO.Abstractions;
using FunkArr.Api.Models.System;
using FunkArr.Core.Configuration;
using FunkArr.Core.Data;
using Microsoft.Extensions.Logging.Abstractions;

namespace FunkArr.Api.Tests;

public sealed class SetupHealthCheckTests
{
    [Fact]
    public void ApiKey_check_returns_ok_for_custom_key()
    {
        var options = new FunkArrOptions { ApiKey = "my-secret-key" };

        var result = SystemApiEndpoints.CheckApiKey(options);

        Assert.Equal(CheckStatus.Ok, result.Status);
        Assert.Equal("my-secret-key", result.Value);
        Assert.Equal("**********key", result.Masked);
    }

    [Fact]
    public void ApiKey_check_returns_warn_for_default_key()
    {
        var options = new FunkArrOptions();

        var result = SystemApiEndpoints.CheckApiKey(options);

        Assert.Equal(CheckStatus.Warn, result.Status);
        Assert.Contains("default", result.Message);
        Assert.Equal("funkarr-default-api-key", result.Value);
    }

    [Fact]
    public void ApiKey_mask_shows_last_three_characters()
    {
        var options = new FunkArrOptions { ApiKey = "abcdef" };

        var result = SystemApiEndpoints.CheckApiKey(options);

        Assert.Equal("***def", result.Masked);
    }

    [Fact]
    public void ApiKey_mask_handles_short_key()
    {
        var options = new FunkArrOptions { ApiKey = "ab" };

        var result = SystemApiEndpoints.CheckApiKey(options);

        Assert.Equal("ab", result.Masked);
    }

    [Fact]
    public void Directory_check_returns_ok_for_writable_directory()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), $"funkarr-test-{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);
        var dataFiles = new DataFiles(new FileSystem(), NullLogger<DataFiles>.Instance);

        try
        {
            var result = SystemApiEndpoints.CheckDirectory(tempDir, dataFiles);

            Assert.Equal(CheckStatus.Ok, result.Status);
            Assert.Equal(Path.GetFullPath(tempDir), result.Path);
        }
        finally
        {
            Directory.Delete(tempDir, true);
        }
    }

    [Fact]
    public void Directory_check_returns_fail_for_nonexistent_directory()
    {
        var dataFiles = new DataFiles(new FileSystem(), NullLogger<DataFiles>.Instance);

        var result = SystemApiEndpoints.CheckDirectory("/nonexistent/path/that/does/not/exist", dataFiles);

        Assert.Equal(CheckStatus.Fail, result.Status);
    }

    [Fact]
    public async Task Ffmpeg_check_returns_result()
    {
        var result = await SystemApiEndpoints.CheckFfmpegAsync(TestContext.Current.CancellationToken);

        Assert.True(result.Status is CheckStatus.Ok or CheckStatus.Warn);
    }

    [Fact]
    public void Storage_directory_returns_data_for_existing_path()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), $"funkarr-storage-{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);

        try
        {
            var result = SystemApiEndpoints.GetStorageDirectory(tempDir);

            Assert.Equal(Path.GetFullPath(tempDir), result.Path);
            Assert.True(result.TotalBytes > 0);
            Assert.True(result.AvailableBytes > 0);
        }
        finally
        {
            Directory.Delete(tempDir, true);
        }
    }

    [Fact]
    public void EnrichmentKey_check_returns_ok_for_configured_key()
    {
        var result = SystemApiEndpoints.CheckEnrichmentKey("my-tvdb-key", "hint");

        Assert.Equal(CheckStatus.Ok, result.Status);
    }

    [Fact]
    public void EnrichmentKey_check_returns_warn_for_empty_key()
    {
        var result = SystemApiEndpoints.CheckEnrichmentKey("", "Set FunkArr__Tvdb__ApiKey for TV series metadata enrichment");

        Assert.Equal(CheckStatus.Warn, result.Status);
        Assert.Contains("FunkArr__Tvdb__ApiKey", result.Message);
    }

    [Fact]
    public void EnrichmentKey_check_returns_warn_for_whitespace_key()
    {
        var result = SystemApiEndpoints.CheckEnrichmentKey("   ", "Set FunkArr__Tmdb__ApiKey for movie metadata enrichment");

        Assert.Equal(CheckStatus.Warn, result.Status);
        Assert.Contains("FunkArr__Tmdb__ApiKey", result.Message);
    }

    [Fact]
    public void Storage_directory_returns_result_for_any_path()
    {
        const string invalidPath = "\0invalid-path";

        var result = SystemApiEndpoints.GetStorageDirectory(invalidPath);

        Assert.Equal(invalidPath, result.Path);
        Assert.Equal(0, result.AvailableBytes);
        Assert.Equal(0, result.TotalBytes);
    }
}
