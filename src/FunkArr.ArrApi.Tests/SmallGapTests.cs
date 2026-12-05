using System.Text;
using FunkArr.ArrApi.Newznab.Models;
using FunkArr.ArrApi.Newznab.Services;
using FunkArr.Messages;
using FunkArr.Messages.Feed;
using FunkArr.Messages.Search;
using FunkArr.Messages.Shared;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Time.Testing;

namespace FunkArr.ArrApi.Tests;

public sealed class SmallGapTests
{
    private static readonly DateTimeOffset _aired = new(2020, 5, 4, 10, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData(1999, null)]
    [InlineData(2000, 2000)]
    [InlineData(2999, 2000)]
    [InlineData(3000, null)]
    [InlineData(4999, null)]
    [InlineData(5000, 5000)]
    [InlineData(5999, 5000)]
    [InlineData(6000, null)]
    public void FromCat_maps_category_ranges_with_exclusive_upper_bounds(int cat, int? expectedParent)
    {
        Assert.Equal(expectedParent, NewznabCategory.FromCat(cat)?.ParentId);
    }

    [Fact]
    public void Attributes_use_metadata_season_and_episode()
    {
        var item = Item(meta: new MatchMetadata(null, "3", "7", null, null), aired: _aired);

        var attrs = new NewznabAttributeBuilder().BuildAttributes(item, NewznabCategory.Tv);

        Assert.Multiple(
            () => Assert.Equal("3", Assert.Single(attrs, a => a.Name == "season").Value),
            () => Assert.Equal("7", Assert.Single(attrs, a => a.Name == "episode").Value));
    }

    [Fact]
    public void Attributes_fall_back_to_the_air_year_as_season()
    {
        var attrs = new NewznabAttributeBuilder().BuildAttributes(Item(aired: _aired), NewznabCategory.Tv);

        Assert.Multiple(
            () => Assert.Equal("2020", Assert.Single(attrs, a => a.Name == "season").Value),
            () => Assert.DoesNotContain(attrs, a => a.Name == "episode"));
    }

    [Fact]
    public void Feed_entry_of_a_movie_is_listed_in_the_movie_category()
    {
        var builder = new RssItemBuilder(new NewznabAttributeBuilder(), TimeProvider.System);
        var entry = new FeedEntry("id", _aired, MediaType.Movie, "Film", "ARD", "Film", "https://example.com/v.mp4",
            60, 1000, 720, null, 0.5, null, null, null, null);

        var rss = builder.ToFeedRss([entry], 1, 0, "http://localhost", "key");

        Assert.Equal("Movies > HD", Assert.Single(rss.Channel.Items).Category);
    }

    [Fact]
    public void Item_publication_date_is_the_air_date_when_known()
    {
        var builder = new RssItemBuilder(new NewznabAttributeBuilder(), new FakeTimeProvider(new DateTimeOffset(2030, 1, 1, 0, 0, 0, TimeSpan.Zero)));

        var item = builder.ToItem(Item(aired: _aired), NewznabCategory.Tv, "http://localhost", "key");

        Assert.Equal("Mon, 04 May 2020 10:00:00 GMT", item.PubDate);
    }

    [Fact]
    public void Empty_subtitle_url_is_omitted_from_the_nzb_id()
    {
        var builder = new RssItemBuilder(new NewznabAttributeBuilder(), TimeProvider.System);

        var item = builder.ToItem(Item() with { SubtitleUrl = "" }, NewznabCategory.Tv, "http://localhost", "key");

        var json = Encoding.UTF8.GetString(Convert.FromBase64String(item.Guid.Value));
        Assert.DoesNotContain("subtitleUrl", json);
    }

    [Fact]
    public void Do_not_store_marker_is_true()
    {
        var context = new DefaultHttpContext();

        NewznabFeedCache.DoNotStore(context);

        Assert.Equal(true, context.Items[NewznabFeedCache.DoNotStoreKey]);
    }

    [Theory]
    [InlineData("!!!not-base64")]
    [InlineData("bm90IGpzb24=")]
    public void Decode_rejects_malformed_ids(string id)
    {
        Assert.Null(NzbPayload.Decode(id));
    }

    [Fact]
    public void Decode_rejects_numeric_category()
    {
        var json = """{"title":"t","url":"https://example.com/v","channel":"c","duration":1,"size":1,"category":1}""";

        Assert.Null(NzbPayload.Decode(Convert.ToBase64String(Encoding.UTF8.GetBytes(json))));
    }

    [Theory]
    [InlineData("apikey=secret", "apikey=[REDACTED]")]
    [InlineData("apikey=secret&t=x", "apikey=[REDACTED]&t=x")]
    public void Redactor_handles_apikey_at_the_start(string input, string expected)
    {
        Assert.Equal(expected, QueryStringRedactor.RedactApiKey(input));
    }

    private static SearchResultItem Item(MatchMetadata? meta = null, DateTimeOffset? aired = null) =>
        new("Title", "ARD", "Topic", "https://example.com/v.mp4", 60, 1000, 720, aired, 0.5, null, meta);
}
