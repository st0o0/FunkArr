using FunkArr.Messages.Mediathek;

namespace FunkArr.Search.Tests;

internal static class TestData
{
    public const long Aired2024 = 1719244800; // 2024-06-24T16:00:00Z

    public static MediathekItem Item(
        string title = "Folge 1",
        string topic = "Tatort",
        long timestamp = Aired2024,
        int duration = 5400,
        long size = 0,
        string? hd = null,
        string? url = "https://v.mp4",
        string? low = null,
        string? description = null,
        string? subtitle = null) =>
        new("ARD", topic, title, description, timestamp, duration, size, low, url, hd, subtitle, null);
}
