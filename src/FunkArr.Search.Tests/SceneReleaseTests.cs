using FunkArr.Messages;
using FunkArr.Messages.Enrichment;
using FunkArr.Search.Models;

namespace FunkArr.Search.Tests;

public sealed class SceneReleaseTests
{
    private static SourceInfo Source(
        string title = "Titel", string topic = "Topic", MediathekVariant variant = MediathekVariant.Standard,
        DateTimeOffset? aired = null, int duration = 100, long size = 0,
        string? hd = null, string? url = "https://sd", string? low = null, string? subtitle = null) =>
        new("ARD", topic, title, null, duration, size, aired, hd, url, low, subtitle, variant);

    private static EnrichedItem Item(
        SourceInfo? source = null, MediaIdentity? identity = null, MatchInfo? match = null,
        ReleaseDisplay? display = null, double score = 0.5) =>
        new(0, source ?? Source(), score, true, true, identity ?? new ShowIdentity(null, null, null, null), match, display);

    private static readonly DateTimeOffset _aired = new(2024, 3, 9, 20, 15, 0, TimeSpan.Zero);

    [Theory]
    [InlineData("1", "2", "S01E02")]
    [InlineData("10", "11", "S10E11")]
    [InlineData("123", "456", "S123E456")]
    public void Show_identifier_pads_season_and_episode_to_two_digits(string season, string episode, string expected)
    {
        var item = Item(identity: new ShowIdentity(null, null, season, episode));

        Assert.Equal(expected, SceneRelease.ForShow(item, "Serie").Identifier);
    }

    [Fact]
    public void Show_identifier_defaults_to_season_one_without_season()
    {
        var item = Item(identity: new ShowIdentity(null, null, null, "5"));

        Assert.Equal("S01E05", SceneRelease.ForShow(item, "Serie").Identifier);
    }

    [Fact]
    public void Show_identifier_uses_air_date_without_episode()
    {
        var item = Item(Source(aired: _aired), new ShowIdentity(null, null, "3", null));

        Assert.Equal("2024-03-09", SceneRelease.ForShow(item, "Serie").Identifier);
    }

    [Fact]
    public void Show_identifier_is_null_without_episode_and_air_date()
    {
        var item = Item(identity: new ShowIdentity(null, null, null, null));

        Assert.Null(SceneRelease.ForShow(item, "Serie").Identifier);
    }

    [Fact]
    public void Show_identifier_falls_back_to_air_date_for_movie_identity()
    {
        var item = Item(Source(aired: _aired), new MovieIdentity(null, null, 1999));

        Assert.Equal("2024-03-09", SceneRelease.ForShow(item, "Serie").Identifier);
    }

    [Fact]
    public void Show_uses_prepared_display()
    {
        var item = Item(display: new ReleaseDisplay("Anzeige", "Folge"));

        var release = SceneRelease.ForShow(item, "Ignored");

        Assert.Equal("Anzeige", release.MediaName);
        Assert.Equal("Folge", release.EpisodeTitle);
        Assert.Same(item, release.Item);
    }

    [Fact]
    public void Show_derives_display_from_media_name_when_display_missing()
    {
        var item = Item(Source("Serie - Folge", "Topic"));

        var release = SceneRelease.ForShow(item, "Serie");

        Assert.Equal("Serie", release.MediaName);
        Assert.Equal("Folge", release.EpisodeTitle);
    }

    [Fact]
    public void Show_derives_display_from_topic_when_media_name_missing()
    {
        var item = Item(Source("Topic - Folge", "Topic"));

        var release = SceneRelease.ForShow(item, null);

        Assert.Equal("Topic", release.MediaName);
        Assert.Equal("Folge", release.EpisodeTitle);
    }

    [Fact]
    public void Movie_identifier_is_identity_year()
    {
        var item = Item(Source(aired: _aired), new MovieIdentity(null, null, 1999));

        Assert.Equal("1999", SceneRelease.ForMovie(item, "Film").Identifier);
    }

    [Fact]
    public void Movie_identifier_falls_back_to_air_year()
    {
        var item = Item(Source(aired: _aired), new MovieIdentity(null, null, null));

        Assert.Equal("2024", SceneRelease.ForMovie(item, "Film").Identifier);
    }

    [Fact]
    public void Movie_identifier_is_null_without_any_year()
    {
        var item = Item(identity: new MovieIdentity(null, null, null));

        Assert.Null(SceneRelease.ForMovie(item, "Film").Identifier);
    }

    [Fact]
    public void Movie_identifier_uses_air_year_for_show_identity()
    {
        var item = Item(Source(aired: _aired), new ShowIdentity(null, null, "1", "1"));

        Assert.Equal("2024", SceneRelease.ForMovie(item, "Film").Identifier);
    }

    [Fact]
    public void Movie_episode_title_is_blank_when_equal_to_media_name_ignoring_case()
    {
        var item = Item(display: new ReleaseDisplay("Der Film", "der film"), identity: new MovieIdentity(null, null, null));

        Assert.Equal("", SceneRelease.ForMovie(item, null).EpisodeTitle);
    }

    [Fact]
    public void Movie_episode_title_is_kept_when_different_from_media_name()
    {
        var item = Item(display: new ReleaseDisplay("Der Film", "Director's Cut"), identity: new MovieIdentity(null, null, null));

        Assert.Equal("Director's Cut", SceneRelease.ForMovie(item, null).EpisodeTitle);
    }

    [Theory]
    [InlineData(1080, "1080p")]
    [InlineData(720, "720p")]
    [InlineData(480, "480p")]
    [InlineData(270, "270p")]
    [InlineData(360, "360p")]
    public void Format_title_maps_quality(int quality, string expected)
    {
        var release = new SceneRelease("Serie", "S01E01", "Folge", Item());

        Assert.Equal($"Serie.S01E01.Folge.GERMAN.{expected}.WEB.h264-FunkArr", release.FormatTitle(quality));
    }

    [Fact]
    public void Format_title_omits_identifier_when_null()
    {
        var release = new SceneRelease("Serie", null, "Folge", Item());

        Assert.Equal("Serie.Folge.GERMAN.720p.WEB.h264-FunkArr", release.FormatTitle(720));
    }

    [Theory]
    [InlineData(MediathekVariant.Standard, "GERMAN")]
    [InlineData(MediathekVariant.Unknown, "GERMAN")]
    [InlineData(MediathekVariant.AudioDescription, "AD.GERMAN")]
    [InlineData(MediathekVariant.SignLanguage, "DGS.GERMAN")]
    [InlineData(MediathekVariant.PlainLanguage, "EinfacheSprache.GERMAN")]
    [InlineData(MediathekVariant.OriginalVersion, "OV")]
    public void Format_title_inserts_variant_tokens(MediathekVariant variant, string tokens)
    {
        var release = new SceneRelease("Serie", "S01E01", "Folge", Item(Source(variant: variant)));

        Assert.Equal($"Serie.S01E01.Folge.{tokens}.720p.WEB.h264-FunkArr", release.FormatTitle(720));
    }

    [Fact]
    public void Format_title_replaces_spaces_with_dots_and_collapses_repeats()
    {
        var release = new SceneRelease("Die  große Serie", "S01E01", "Teil 1  und 2", Item());

        Assert.Equal("Die.große.Serie.S01E01.Teil.1.und.2.GERMAN.720p.WEB.h264-FunkArr", release.FormatTitle(720));
    }

    [Fact]
    public void Format_title_strips_invalid_characters()
    {
        const string invalid = "/:;\"'@#?$%^*+=!<>,()&|·–—…„“”‘’[]{}~\\";
        var release = new SceneRelease("A" + invalid + "B", null, "C" + invalid + "D", Item());

        Assert.Equal("AB.CD.GERMAN.720p.WEB.h264-FunkArr", release.FormatTitle(720));
    }

    [Fact]
    public void Format_title_keeps_dots_hyphens_and_digits()
    {
        var release = new SceneRelease("Dr. Who-9", "S01E01", "Teil.2", Item());

        Assert.Equal("Dr.Who-9.S01E01.Teil.2.GERMAN.720p.WEB.h264-FunkArr", release.FormatTitle(720));
    }

    [Fact]
    public void Format_title_trims_leading_dots_from_media_name()
    {
        var release = new SceneRelease(" Serie", "S01E01", "Folge", Item());

        Assert.Equal("Serie.S01E01.Folge.GERMAN.720p.WEB.h264-FunkArr", release.FormatTitle(720));
    }

    [Fact]
    public void Format_title_collapses_dot_run_created_by_empty_episode_title()
    {
        var release = new SceneRelease("Film", "2024", "", Item());

        Assert.Equal("Film.2024.GERMAN.720p.WEB.h264-FunkArr", release.FormatTitle(720));
    }

    [Fact]
    public void Format_title_with_empty_media_name_has_no_leading_dot()
    {
        var release = new SceneRelease("", null, "", Item());

        Assert.Equal("GERMAN.720p.WEB.h264-FunkArr", release.FormatTitle(720));
    }

    [Fact]
    public void Expand_creates_one_result_per_available_quality_in_descending_order()
    {
        var source = Source("T", "Topic", aired: _aired, duration: 10, hd: "https://hd", url: "https://sd",
            low: "https://low", subtitle: "https://sub");
        var item = Item(source, new MovieIdentity(null, null, 2000), score: 0.7);
        var release = SceneRelease.ForMovie(item, "Film");

        var results = release.Expand();

        Assert.Equal(["https://hd", "https://sd", "https://low"], results.Select(r => r.Url));
        Assert.Equal([1080, 720, 480], results.Select(r => r.Quality));
        Assert.Equal([8_330_000L, 4_200_000L, 1_000_000L], results.Select(r => r.Size));
        Assert.All(results, r => Assert.Multiple(
            () => Assert.Equal("ARD", r.Channel),
            () => Assert.Equal("Topic", r.Topic),
            () => Assert.Equal(10, r.Duration),
            () => Assert.Equal(_aired, r.AiredAt),
            () => Assert.Equal(0.7, r.Score),
            () => Assert.Equal("https://sub", r.SubtitleUrl)));
        Assert.Equal("Film.2000.T.GERMAN.1080p.WEB.h264-FunkArr", results[0].Title);
        Assert.Equal("Film.2000.T.GERMAN.480p.WEB.h264-FunkArr", results[2].Title);
    }

    [Fact]
    public void Expand_prefers_known_source_size_over_estimate()
    {
        var item = Item(Source(duration: 10, size: 123, hd: "https://hd", url: "https://sd"));

        var results = SceneRelease.ForShow(item, "S").Expand();

        Assert.Equal([123L, 123L], results.Select(r => r.Size));
    }

    [Fact]
    public void Expand_estimates_size_when_source_size_is_zero()
    {
        var item = Item(Source(duration: 10, size: 0, url: "https://sd"));

        Assert.Equal(4_200_000L, Assert.Single(SceneRelease.ForShow(item, "S").Expand()).Size);
    }

    [Fact]
    public void Expand_is_empty_without_any_url()
    {
        var item = Item(Source(url: null));

        Assert.Empty(SceneRelease.ForShow(item, "S").Expand());
    }

    [Fact]
    public void Expand_builds_show_metadata()
    {
        var item = Item(identity: new ShowIdentity("tt1", 55, "2", "3"), match: new MatchInfo(0.8f, MatchMethod.AirdateMatch));

        var metadata = Assert.Single(SceneRelease.ForShow(item, "S").Expand()).Metadata;

        Assert.NotNull(metadata);
        Assert.Equal(55, metadata.Ids!.TvdbId);
        Assert.Equal("tt1", metadata.Ids.ImdbId);
        Assert.Null(metadata.Ids.TmdbId);
        Assert.Equal("2", metadata.Season);
        Assert.Equal("3", metadata.Episode);
        Assert.Equal(0.8f, metadata.MatchConfidence);
        Assert.Equal(MatchMethod.AirdateMatch, metadata.MatchMethod);
    }

    [Fact]
    public void Expand_builds_movie_metadata()
    {
        var item = Item(identity: new MovieIdentity("tt2", 77, 1999), match: new MatchInfo(1f, MatchMethod.YearMatch));

        var metadata = Assert.Single(SceneRelease.ForMovie(item, "M").Expand()).Metadata;

        Assert.NotNull(metadata);
        Assert.Null(metadata.Ids!.TvdbId);
        Assert.Equal("tt2", metadata.Ids.ImdbId);
        Assert.Equal(77, metadata.Ids.TmdbId);
        Assert.Null(metadata.Season);
        Assert.Null(metadata.Episode);
        Assert.Equal(1f, metadata.MatchConfidence);
        Assert.Equal(MatchMethod.YearMatch, metadata.MatchMethod);
    }

    [Fact]
    public void Expand_builds_metadata_without_match()
    {
        var item = Item(identity: new ShowIdentity("tt1", 1, null, null));

        var metadata = Assert.Single(SceneRelease.ForShow(item, "S").Expand()).Metadata;

        Assert.NotNull(metadata);
        Assert.Null(metadata.MatchConfidence);
        Assert.Null(metadata.MatchMethod);
    }

    [Fact]
    public void Expand_builds_metadata_for_unknown_identity_kind()
    {
        var item = Item(identity: new OtherIdentity("tt3"));

        var metadata = Assert.Single(SceneRelease.ForShow(item, "S").Expand()).Metadata;

        Assert.NotNull(metadata);
        Assert.Null(metadata.Ids!.TvdbId);
        Assert.Equal("tt3", metadata.Ids.ImdbId);
        Assert.Null(metadata.Ids.TmdbId);
        Assert.Null(metadata.Season);
        Assert.Null(metadata.Episode);
    }

    private sealed record OtherIdentity(string? ImdbId) : MediaIdentity(ImdbId);
}
