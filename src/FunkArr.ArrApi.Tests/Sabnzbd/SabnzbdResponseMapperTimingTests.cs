using FunkArr.ArrApi.Sabnzbd.Services;
using FunkArr.Messages;
using FunkArr.Messages.Download;
using FunkArr.Messages.Shared;

namespace FunkArr.ArrApi.Tests.Sabnzbd;

public sealed class SabnzbdResponseMapperTimingTests
{
    [Theory]
    [InlineData(7200, 3_600_000_000, 2.0, "00:30:00")]
    [InlineData(36000, 0, 1.0, "10:00:00")]
    [InlineData(4000, 275_000_000, 1.0, "01:02:05")]
    [InlineData(10, 20_000_000, 1.0, "00:00:00")]
    [InlineData(0, -10_000_000, 1.0, "00:00:00")]
    [InlineData(100, 0, 0.0, "00:00:00")]
    [InlineData(0, 0, 1.0, "00:00:00")]
    public void FormatTimeLeft_computes_remaining_duration_divided_by_speed(int totalDuration, long timeUs, double speed, string expected)
    {
        var item = Item(DownloadStatus.Processing, 1000, 0, timeUs, speed, totalDuration);

        Assert.Equal(expected, SabnzbdResponseMapper.FormatTimeLeft(item));
    }

    [Theory]
    [InlineData(DownloadStatus.Processing, 5_000_000, "100000")]
    [InlineData(DownloadStatus.Processing, 0, "0")]
    [InlineData(DownloadStatus.Queued, 5_000_000, "0")]
    public void FormatSpeed_is_zero_unless_processing_with_elapsed_time(DownloadStatus status, long timeUs, string expected)
    {
        var item = Item(status, 1_000_000, 500_000, timeUs, 1.0, 60);

        Assert.Equal(expected, SabnzbdResponseMapper.FormatSpeed(item));
    }

    private static QueueItem Item(DownloadStatus status, long totalBytes, long bytes, long timeUs, double speed, int totalDuration) =>
        new(Guid.NewGuid(), "T", status, "ARD", false, totalBytes, new DownloadProgress(bytes, timeUs, speed),
            totalDuration, MediaType.Show, DownloadPriority.Normal, DownloadPhase.VideoDownload, 1);
}
