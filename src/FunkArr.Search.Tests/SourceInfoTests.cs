using FunkArr.Messages;
using FunkArr.Messages.Mediathek;
using FunkArr.Search.Models;

namespace FunkArr.Search.Tests;

public sealed class SourceInfoTests
{
    [Fact]
    public void From_maps_every_field()
    {
        var item = new MediathekItem("ZDF", "Topic", "Titel", "Beschreibung", TestData.Aired2024, 321, 654,
            "low", "std", "hd", "sub", "web");

        var source = SourceInfo.From(item);

        Assert.Equal("ZDF", source.Channel);
        Assert.Equal("Topic", source.Topic);
        Assert.Equal("Titel", source.Title);
        Assert.Equal("Beschreibung", source.Description);
        Assert.Equal(321, source.Duration);
        Assert.Equal(654, source.Size);
        Assert.Equal(DateTimeOffset.FromUnixTimeSeconds(TestData.Aired2024), source.AiredAt);
        Assert.Equal("hd", source.UrlHd);
        Assert.Equal("std", source.Url);
        Assert.Equal("low", source.UrlLow);
        Assert.Equal("sub", source.SubtitleUrl);
        Assert.Equal(MediathekVariant.Standard, source.Variant);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    public void From_has_no_air_date_for_non_positive_timestamp(long timestamp)
    {
        Assert.Null(SourceInfo.From(TestData.Item(timestamp: timestamp)).AiredAt);
    }

    [Fact]
    public void From_has_air_date_for_timestamp_of_one()
    {
        Assert.Equal(DateTimeOffset.FromUnixTimeSeconds(1), SourceInfo.From(TestData.Item(timestamp: 1)).AiredAt);
    }

    [Fact]
    public void From_detects_variant_from_title_and_topic()
    {
        Assert.Equal(MediathekVariant.AudioDescription, SourceInfo.From(TestData.Item("Folge (AD)")).Variant);
        Assert.Equal(MediathekVariant.SignLanguage, SourceInfo.From(TestData.Item("Folge", "Tatort DGS")).Variant);
    }

    [Theory]
    [InlineData("hd", "std", "low", 1080)]
    [InlineData(null, "std", "low", 720)]
    [InlineData(null, null, "low", 480)]
    [InlineData(null, null, null, 0)]
    public void Resolve_quality_prefers_highest_available_url(string? hd, string? url, string? low, int expected)
    {
        var source = SourceInfo.From(TestData.Item(hd: hd, url: url, low: low));

        Assert.Equal(expected, source.ResolveQuality());
    }
}
