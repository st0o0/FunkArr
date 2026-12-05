using FunkArr.Search.Models;

namespace FunkArr.Search.Tests;

public sealed class ReleaseDisplayTests
{
    [Theory]
    [InlineData("Tatort: Folge", "Tatort", "Folge")]
    [InlineData("Tatort - Folge", "Tatort", "Folge")]
    [InlineData("Tatort Folge", "Tatort", "Folge")]
    [InlineData("tatort: Folge", "TATORT", "Folge")]
    [InlineData("Tatort:   Folge  ", "Tatort", "Folge")]
    public void Strips_media_name_prefix(string title, string mediaName, string expected)
    {
        var display = ReleaseDisplay.From(title, mediaName);

        Assert.Equal(mediaName, display.MediaName);
        Assert.Equal(expected, display.EpisodeTitle);
    }

    [Fact]
    public void Does_not_strip_prefix_without_separator()
    {
        Assert.Equal("TatortFolge", ReleaseDisplay.From("TatortFolge", "Tatort").EpisodeTitle);
    }

    [Fact]
    public void Keeps_title_when_stripping_prefix_leaves_nothing()
    {
        Assert.Equal("Tatort:", ReleaseDisplay.From("Tatort: ", "Tatort").EpisodeTitle);
    }

    [Fact]
    public void Strips_only_first_matching_prefix_separator()
    {
        Assert.Equal("Tatort - Folge", ReleaseDisplay.From("Tatort: Tatort - Folge", "Tatort").EpisodeTitle);
    }

    [Theory]
    [InlineData("Folge - Tatort", "Folge")]
    [InlineData("Folge – Tatort", "Folge")]
    [InlineData("Folge - TATORT", "Folge")]
    [InlineData("Folge  - Tatort", "Folge")]
    public void Strips_media_name_suffix(string title, string expected)
    {
        Assert.Equal(expected, ReleaseDisplay.From(title, "Tatort").EpisodeTitle);
    }

    [Fact]
    public void Does_not_strip_suffix_without_separator()
    {
        Assert.Equal("Folge Tatort", ReleaseDisplay.From("Folge Tatort", "Tatort").EpisodeTitle);
    }

    [Fact]
    public void Strips_prefix_and_suffix_together()
    {
        Assert.Equal("Folge", ReleaseDisplay.From("Tatort: Folge - Tatort", "Tatort").EpisodeTitle);
    }

    [Fact]
    public void Strips_only_first_matching_suffix_separator()
    {
        Assert.Equal("Folge – Tatort", ReleaseDisplay.From("Folge – Tatort - Tatort", "Tatort").EpisodeTitle);
    }

    [Fact]
    public void Keeps_title_when_stripping_suffix_leaves_nothing()
    {
        Assert.Equal("- Tatort", ReleaseDisplay.From(" - Tatort", "Tatort").EpisodeTitle);
    }

    [Theory]
    [InlineData("Folge S01E02", "Folge")]
    [InlineData("Folge (S01/E02)", "Folge")]
    [InlineData("Folge ( S1 / E2 )", "Folge")]
    [InlineData("Folge s12e34", "Folge")]
    [InlineData("S2024E9999 Folge", "Folge")]
    [InlineData("Folge S01E02 Teil 2", "FolgeTeil 2")]
    public void Removes_season_episode_marker(string title, string expected)
    {
        Assert.Equal(expected, ReleaseDisplay.From(title, "Serie").EpisodeTitle);
    }

    [Fact]
    public void Does_not_remove_season_episode_marker_with_five_digits()
    {
        Assert.Equal("Folge S12345E1", ReleaseDisplay.From("Folge S12345E1", "Serie").EpisodeTitle);
    }

    [Fact]
    public void Returns_title_unchanged_when_media_name_empty()
    {
        var display = ReleaseDisplay.From("  Folge S01E02 ", "");

        Assert.Equal("", display.MediaName);
        Assert.Equal("  Folge S01E02 ", display.EpisodeTitle);
    }

    [Fact]
    public void Returns_empty_title_unchanged()
    {
        Assert.Equal("", ReleaseDisplay.From("", "Tatort").EpisodeTitle);
    }
}
