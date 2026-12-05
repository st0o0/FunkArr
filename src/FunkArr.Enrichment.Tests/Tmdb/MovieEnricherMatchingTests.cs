using FunkArr.Enrichment.Tmdb;
using FunkArr.Messages.Enrichment;
namespace FunkArr.Enrichment.Tests.Tmdb;

public sealed class MovieEnricherMatchingTests
{
    [Fact]
    public void Original_title_differing_from_title_is_matched()
    {
        var movie = new TmdbMovie(1, "Das Boot", "The Boat", "1981-09-17", 149, "tt0082096");
        var candidates = new[] { new MovieCandidate(0, "The Boat", null, 8940) };

        var item = Assert.Single(MovieEnricher.Resolve(movie, [], candidates));

        Assert.Equal("Das Boot", item.Title);
        Assert.Equal(1.0f, item.Confidence);
    }

    [Fact]
    public void Missing_original_title_is_ignored()
    {
        var movie = new TmdbMovie(1, "Das Boot", null, "1981-09-17", 149, "tt0082096");
        var candidates = new[] { new MovieCandidate(0, "Das Boot", null, 8940) };

        var item = Assert.Single(MovieEnricher.Resolve(movie, [], candidates));

        Assert.Equal(1.0f, item.Confidence);
    }

    [Fact]
    public void Original_title_equal_to_title_does_not_change_result()
    {
        var movie = new TmdbMovie(1, "Das Boot", "Das Boot", "1981-09-17", 149, "tt0082096");
        var candidates = new[] { new MovieCandidate(0, "Das Boot", null, 8940) };

        var item = Assert.Single(MovieEnricher.Resolve(movie, [], candidates));

        Assert.Equal(1.0f, item.Confidence);
    }

    [Fact]
    public void Suffix_stripped_title_with_similarity_exactly_095_gets_prefix_confidence()
    {
        // Stripped candidate differs from the 20-character title by one character -> similarity 0.95.
        var movie = new TmdbMovie(1, "Abcdefghijklmnopqrst", "Abcdefghijklmnopqrst", "2000-01-01", 100, null);
        var candidates = new[] { new MovieCandidate(0, "Abcdefghijklmnopqrsx (2026)", null, 6000) };

        var item = Assert.Single(MovieEnricher.Resolve(movie, [], candidates));

        Assert.Equal(0.95f, item.Confidence);
    }

    [Fact]
    public void Title_similarity_exactly_at_threshold_is_accepted()
    {
        var movie = new TmdbMovie(1, "abcf", "abcf", "2000-01-01", 100, null);
        var candidates = new[] { new MovieCandidate(0, "abcd", null, 6000) };
        var config = new EnrichmentConfig(
            true,
            [EnrichmentMethod.Title],
            new TitleMatchConfig(0.75f),
            new AirdateMatchConfig(7),
            new RuntimeMatchConfig(0.35f, RuntimeMode.Tiebreaker),
            new YearMatchConfig(1));

        var item = Assert.Single(MovieEnricher.Resolve(movie, [], candidates, config));

        Assert.Equal(0.75f, item.Confidence);
    }

    [Fact]
    public void Release_date_with_only_a_year_is_parsed()
    {
        var movie = new TmdbMovie(1, "Das Boot", "Das Boot", "1981", 149, null);
        var candidates = new[] { new MovieCandidate(0, "Das Boot", null, 8940) };

        var item = Assert.Single(MovieEnricher.Resolve(movie, [], candidates));

        Assert.Equal(1981, item.Year);
    }
}
