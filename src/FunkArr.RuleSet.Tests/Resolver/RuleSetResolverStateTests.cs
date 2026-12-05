using FunkArr.Messages;
using FunkArr.Messages.Enrichment;
using FunkArr.Messages.RuleSet;
using FunkArr.Messages.Shared;
using FunkArr.RuleSet.Resolver;

namespace FunkArr.RuleSet.Tests.Resolver;

public sealed class RuleSetResolverStateTests
{
    private static readonly EnrichmentConfig _enrichment = new(
        true, [EnrichmentMethod.Title], new TitleMatchConfig(0.5f), new AirdateMatchConfig(3),
        new RuntimeMatchConfig(0.2f, RuntimeMode.Filter), new YearMatchConfig(2));

    private static RuleSetResolved Resolved(ResolveRuleSetResponse response) =>
        Assert.IsType<RuleSetResolved>(response);

    [Fact]
    public void Resolve_by_topic_returns_topic_media_name_and_enrichment()
    {
        var state = new RuleSetResolverState();
        state.Apply(new RegisterRuleSet("rs", "Tatort", [], null, "Tatort Media", MediaType.Show, _enrichment));

        var resolved = Resolved(state.Resolve(new ResolveRuleSet("Tatort")));

        Assert.Equal(new RuleSetResolved("rs", "Tatort", "Tatort Media", _enrichment), resolved);
    }

    [Theory]
    [InlineData("tatort")]
    [InlineData("TATORT")]
    [InlineData("krimi")]
    [InlineData("KRIMI")]
    public void Resolve_topic_and_alias_lookup_is_case_insensitive(string query)
    {
        var state = new RuleSetResolverState();
        state.Apply(new RegisterRuleSet("rs", "Tatort", ["Krimi"]));

        var resolved = Resolved(state.Resolve(new ResolveRuleSet(query)));

        Assert.Equal("rs", resolved.RuleSetId);
        Assert.Equal("Tatort", resolved.Topic);
    }

    [Fact]
    public void Resolve_by_alias_returns_canonical_topic()
    {
        var state = new RuleSetResolverState();
        state.Apply(new RegisterRuleSet("rs", "Tatort", ["Krimi"]));

        Assert.Equal("Tatort", Resolved(state.Resolve(new ResolveRuleSet("Krimi"))).Topic);
    }

    [Fact]
    public void Resolve_by_tvdb_id_returns_ruleset()
    {
        var state = new RuleSetResolverState();
        state.Apply(new RegisterRuleSet("rs", "Show", [], new ExternalIds(111, "tt222", 333), "Name", null, _enrichment));

        var resolved = Resolved(state.Resolve(new ResolveRuleSet(null, new ExternalIds(111, null, null))));

        Assert.Equal(new RuleSetResolved("rs", "Show", "Name", _enrichment), resolved);
    }

    [Fact]
    public void Resolve_by_imdb_id_returns_ruleset()
    {
        var state = new RuleSetResolverState();
        state.Apply(new RegisterRuleSet("rs", "Show", [], new ExternalIds(111, "tt222", 333)));

        var resolved = Resolved(state.Resolve(new ResolveRuleSet(null, new ExternalIds(null, "tt222", null))));

        Assert.Equal(new RuleSetResolved("rs", "Show"), resolved);
    }

    [Fact]
    public void Resolve_by_tmdb_id_returns_ruleset()
    {
        var state = new RuleSetResolverState();
        state.Apply(new RegisterRuleSet("rs", "Show", [], new ExternalIds(111, "tt222", 333)));

        var resolved = Resolved(state.Resolve(new ResolveRuleSet(null, new ExternalIds(null, null, 333))));

        Assert.Equal(new RuleSetResolved("rs", "Show"), resolved);
    }

    [Fact]
    public void Resolve_prefers_topic_over_ids()
    {
        var state = new RuleSetResolverState();
        state.Apply(new RegisterRuleSet("by-topic", "Topic", []));
        state.Apply(new RegisterRuleSet("by-id", "Other", [], new ExternalIds(1, null, null)));

        var resolved = Resolved(state.Resolve(new ResolveRuleSet("Topic", new ExternalIds(1, null, null))));

        Assert.Equal("by-topic", resolved.RuleSetId);
    }

    [Fact]
    public void Resolve_unknown_topic_falls_back_to_ids_in_tvdb_imdb_tmdb_order()
    {
        var state = new RuleSetResolverState();
        state.Apply(new RegisterRuleSet("tvdb-rs", "A", [], new ExternalIds(1, null, null)));
        state.Apply(new RegisterRuleSet("imdb-rs", "B", [], new ExternalIds(null, "tt2", null)));
        state.Apply(new RegisterRuleSet("tmdb-rs", "C", [], new ExternalIds(null, null, 3)));

        var all = Resolved(state.Resolve(new ResolveRuleSet("nope", new ExternalIds(1, "tt2", 3))));
        var imdbThenTmdb = Resolved(state.Resolve(new ResolveRuleSet("nope", new ExternalIds(99, "tt2", 3))));
        var tmdbOnly = Resolved(state.Resolve(new ResolveRuleSet("nope", new ExternalIds(99, "tt99", 3))));

        Assert.Equal("tvdb-rs", all.RuleSetId);
        Assert.Equal("imdb-rs", imdbThenTmdb.RuleSetId);
        Assert.Equal("tmdb-rs", tmdbOnly.RuleSetId);
    }

    [Fact]
    public void Resolve_id_keys_do_not_collide_between_providers()
    {
        var state = new RuleSetResolverState();
        state.Apply(new RegisterRuleSet("rs", "Show", [], new ExternalIds(5, null, null)));

        var response = state.Resolve(new ResolveRuleSet(null, new ExternalIds(null, null, 5)));

        Assert.IsType<RuleSetFailed>(response);
    }

    [Fact]
    public void Resolve_unknown_returns_not_found_with_query()
    {
        var state = new RuleSetResolverState();

        var failed = Assert.IsType<RuleSetFailed>(state.Resolve(new ResolveRuleSet("Missing")));

        var cause = Assert.IsType<RuleSetNotFoundException>(failed.Cause);
        Assert.Equal("Missing", cause.TopicOrAlias);
    }

    [Fact]
    public void Resolve_null_query_and_no_ids_returns_not_found_with_empty_query()
    {
        var failed = Assert.IsType<RuleSetFailed>(new RuleSetResolverState().Resolve(new ResolveRuleSet(null)));

        Assert.Equal("", Assert.IsType<RuleSetNotFoundException>(failed.Cause).TopicOrAlias);
    }

    [Fact]
    public void Resolve_by_id_without_media_name_returns_null_media_name_and_enrichment()
    {
        var state = new RuleSetResolverState();
        state.Apply(new RegisterRuleSet("rs", "Show", [], new ExternalIds(1, null, null)));

        var resolved = Resolved(state.Resolve(new ResolveRuleSet(null, new ExternalIds(1, null, null))));

        Assert.Null(resolved.MediaName);
        Assert.Null(resolved.Enrichment);
    }

    [Fact]
    public void Register_stores_media_name_type_and_enrichment_per_ruleset()
    {
        var state = new RuleSetResolverState();

        state.Apply(new RegisterRuleSet("rs", "Show", [], null, "Name", MediaType.Movie, _enrichment));

        Assert.Equal("Name", state.MediaNameByRuleSetId["rs"]);
        Assert.Equal(MediaType.Movie, state.MediaTypeByRuleSetId["rs"]);
        Assert.Same(_enrichment, state.EnrichmentConfigByRuleSetId["rs"]);
        Assert.Equal("Show", state.TopicByRuleSetId["rs"]);
    }

    [Fact]
    public void Re_register_without_optional_data_removes_previous_media_name_type_and_enrichment()
    {
        var state = new RuleSetResolverState();
        state.Apply(new RegisterRuleSet("rs", "Show", [], null, "Name", MediaType.Movie, _enrichment));

        state.Apply(new RegisterRuleSet("rs", "Show", []));

        Assert.DoesNotContain("rs", state.MediaNameByRuleSetId.Keys);
        Assert.DoesNotContain("rs", state.MediaTypeByRuleSetId.Keys);
        Assert.DoesNotContain("rs", state.EnrichmentConfigByRuleSetId.Keys);
    }

    [Fact]
    public void Re_register_replaces_topic_aliases_and_ids()
    {
        var state = new RuleSetResolverState();
        state.Apply(new RegisterRuleSet("rs", "Old", ["OldAlias"], new ExternalIds(1, "tt1", 1)));

        state.Apply(new RegisterRuleSet("rs", "New", ["NewAlias"], new ExternalIds(2, "tt2", 2)));

        Assert.Equal(["New", "NewAlias"], state.LookupIndex.Keys.Order());
        Assert.Equal(
            ["imdb:tt2", "tmdb:2", "tvdb:2"],
            state.IdIndex.Keys.Order());
        Assert.Equal("New", Resolved(state.Resolve(new ResolveRuleSet("NewAlias"))).Topic);
        Assert.IsType<RuleSetFailed>(state.Resolve(new ResolveRuleSet("Old")));
    }

    [Fact]
    public void Re_register_without_ids_removes_previous_ids()
    {
        var state = new RuleSetResolverState();
        state.Apply(new RegisterRuleSet("rs", "Show", [], new ExternalIds(1, "tt1", 1)));

        state.Apply(new RegisterRuleSet("rs", "Show", []));

        Assert.Empty(state.IdIndex);
    }

    [Fact]
    public void Register_two_rulesets_keeps_them_independent()
    {
        var state = new RuleSetResolverState();
        state.Apply(new RegisterRuleSet("a", "Alpha", ["a1"], new ExternalIds(1, null, null)));
        state.Apply(new RegisterRuleSet("b", "Beta", ["b1"], new ExternalIds(2, null, null)));

        state.Apply(new RegisterRuleSet("a", "Alpha", ["a2"], new ExternalIds(1, null, null)));

        Assert.Equal("b", Resolved(state.Resolve(new ResolveRuleSet("b1"))).RuleSetId);
        Assert.Equal("b", Resolved(state.Resolve(new ResolveRuleSet(null, new ExternalIds(2, null, null)))).RuleSetId);
        Assert.IsType<RuleSetFailed>(state.Resolve(new ResolveRuleSet("a1")));
        Assert.Equal("a", Resolved(state.Resolve(new ResolveRuleSet("a2"))).RuleSetId);
    }

    [Fact]
    public void Deregister_removes_every_trace_of_the_ruleset()
    {
        var state = new RuleSetResolverState();
        state.Apply(new RegisterRuleSet("rs", "Show", ["Alias"], new ExternalIds(1, "tt1", 1), "Name", MediaType.Show, _enrichment));
        state.Apply(new RegisterRuleSet("keep", "Keep", ["KeepAlias"], new ExternalIds(9, null, null)));

        state.Apply(new DeregisterRuleSet("rs"));

        Assert.Equal(["Keep", "KeepAlias"], state.LookupIndex.Keys.Order());
        Assert.Equal(["tvdb:9"], state.IdIndex.Keys);
        Assert.Equal(["keep"], state.EntriesByRuleSetId.Keys);
        Assert.Equal(["keep"], state.TopicByRuleSetId.Keys);
        Assert.Empty(state.MediaNameByRuleSetId);
        Assert.Empty(state.MediaTypeByRuleSetId);
        Assert.Empty(state.EnrichmentConfigByRuleSetId);
        Assert.IsType<RuleSetFailed>(state.Resolve(new ResolveRuleSet("Show")));
    }

    [Fact]
    public void Deregister_unknown_ruleset_changes_nothing()
    {
        var state = new RuleSetResolverState();
        state.Apply(new RegisterRuleSet("rs", "Show", ["Alias"], new ExternalIds(1, null, null)));

        state.Apply(new DeregisterRuleSet("other"));

        Assert.Equal(["Alias", "Show"], state.LookupIndex.Keys.Order());
        Assert.Equal(["tvdb:1"], state.IdIndex.Keys);
    }

    [Fact]
    public void QueryAll_returns_every_field_of_every_entry()
    {
        var state = new RuleSetResolverState();
        state.Apply(new RegisterRuleSet("a", "Alpha", ["a1", "a2"], new ExternalIds(10, "tt20", 30), "Alpha Media", MediaType.Show));
        state.Apply(new RegisterRuleSet("b", "Beta", [], null, null, null));

        var entries = state.QueryAll().Entries.OrderBy(e => e.RuleSetId, StringComparer.Ordinal).ToArray();

        Assert.Equal(2, entries.Length);
        Assert.Equal("a", entries[0].RuleSetId);
        Assert.Equal("Alpha", entries[0].Topic);
        Assert.Equal(["a1", "a2"], entries[0].Aliases.Order());
        Assert.Equal(new ExternalIds(10, "tt20", 30), entries[0].Ids);
        Assert.Equal("Alpha Media", entries[0].MediaName);
        Assert.Equal(MediaType.Show, entries[0].MediaType);
        Assert.Equal("b", entries[1].RuleSetId);
        Assert.Equal("Beta", entries[1].Topic);
        Assert.Empty(entries[1].Aliases);
        Assert.Equal(new ExternalIds(null, null, null), entries[1].Ids);
        Assert.Null(entries[1].MediaName);
        Assert.Null(entries[1].MediaType);
    }

    [Fact]
    public void QueryAll_excludes_topic_from_aliases_case_insensitively()
    {
        var state = new RuleSetResolverState();
        state.Apply(new RegisterRuleSet("a", "Alpha", ["ALPHA", "other"]));

        var entry = Assert.Single(state.QueryAll().Entries);

        Assert.Equal(["other"], entry.Aliases);
    }

    [Fact]
    public void QueryAll_does_not_mix_ids_of_different_rulesets()
    {
        var state = new RuleSetResolverState();
        state.Apply(new RegisterRuleSet("a", "Alpha", [], new ExternalIds(1, null, null)));
        state.Apply(new RegisterRuleSet("b", "Beta", [], new ExternalIds(null, "tt2", 3)));

        var entries = state.QueryAll().Entries.ToDictionary(e => e.RuleSetId);

        Assert.Equal(new ExternalIds(1, null, null), entries["a"].Ids);
        Assert.Equal(new ExternalIds(null, "tt2", 3), entries["b"].Ids);
    }

    [Fact]
    public void QueryAll_on_empty_state_returns_no_entries() =>
        Assert.Empty(new RuleSetResolverState().QueryAll().Entries);

    [Fact]
    public void FromSnapshot_restores_ids_media_and_aliases()
    {
        var state = new RuleSetResolverState();
        state.Apply(new RegisterRuleSet("a", "Alpha", ["a1"], new ExternalIds(10, "tt20", 30), "Alpha Media", MediaType.Movie));

        var restored = RuleSetResolverState.FromSnapshot(state.GetSnapshot());

        var entry = Assert.Single(restored.QueryAll().Entries);
        Assert.Equal("a", entry.RuleSetId);
        Assert.Equal("Alpha", entry.Topic);
        Assert.Equal(["a1"], entry.Aliases);
        Assert.Equal(new ExternalIds(10, "tt20", 30), entry.Ids);
        Assert.Equal("Alpha Media", entry.MediaName);
        Assert.Equal(MediaType.Movie, entry.MediaType);
        Assert.Equal("a", Resolved(restored.Resolve(new ResolveRuleSet(null, new ExternalIds(null, "tt20", null)))).RuleSetId);
    }
}
