## Context

A dotnet-skills audit across 8 categories (coding standards, type design, performance,
DI/config, concurrency, serialization, nullable, project structure) reviewed the entire
FunkArr codebase. The audit found 18 items; this change addresses the 12 that are
mechanical, low-risk, and independently verifiable. The codebase scored very well overall
(concurrency: flawless, type design: near-perfect, coding standards: solid). These are
incremental refinements, not fundamental issues.

## Goals / Non-Goals

**Goals:**
- Eliminate duplicate code (JsonSerializerOptions, NormalizeUmlauts, TestOptionsMonitor)
- Improve regex performance (GeneratedRegex for static patterns, cache for dynamic ones)
- Fix minor inconsistencies (IOptions vs IOptionsMonitor, StringComparison, public setter)
- Use modern .NET APIs where trivially applicable (FrozenSet, GeneratedRegex)

**Non-Goals:**
- JSON source generators (large scope, separate change)
- record struct conversions (Akka serialization risk)
- Broad ArgumentNullException.ThrowIfNull (too pervasive for v0.x)
- CPM version variable consolidation (separate housekeeping)
- Newtonsoft→STJ migration in Verify tests (baseline changes)

## Decisions

### D1: JsonDefaults placement in FunkArr.Core

Place `JsonDefaults` in `FunkArr.Core` (not `FunkArr.Messages` or a new shared project).
Core already references the external API types and is referenced by all domain projects.
Two named options:
- `JsonDefaults.Api` — `new JsonSerializerOptions(JsonSerializerDefaults.Web)` for
  internal API serialization (SSE streams in DownloadsApiEndpoints, SystemApiEndpoints)
- `JsonDefaults.ExternalApi` — `new() { PropertyNamingPolicy = CamelCase }` for TMDB,
  TVDB, and ArrSetupClient

Specialized configs remain local: MediathekClient (needs `EmptyStringToNull` converter),
MediathekQueryBuilder (uses `SnakeCaseLower`), DiskJsonOptions (6 enum converters),
NzbPayload (own config). These are intentionally different and shouldn't be centralized.

**Alternative considered:** One global options instance per project. Rejected because
the options really are different across concerns — forcing them into one loses clarity.

### D2: StringNormalization in FunkArr.Core

Extract `NormalizeUmlauts` to `FunkArr.Core/Text/StringNormalization.cs`. Both
`ScoringEngine` (FunkArr.Scoring) and `LevenshteinDistance` (FunkArr.Enrichment)
reference Core. Keep the existing chained `.Replace()` approach — the strings are
short (title lengths, ~50 chars) and 7 Replace calls on short strings are negligible.
A `Span<char>`-based single-pass rewrite would add complexity for unmeasurable gain.

`LevenshteinDistance.Normalize` additionally calls `.Trim()` — that call stays inline
after the shared `NormalizeUmlauts`.

### D3: ScoringEngine regex strategy — cache + GeneratedRegex hybrid

Dynamic user-configured patterns (from RuleSets) → `ConcurrentDictionary<string, Regex>`
cache. The cache uses `RegexOptions.Compiled` and the existing 100ms timeout. The .NET
internal cache is 15 entries; FunkArr rulesets easily exceed that.

Static date-extraction patterns (German date formats, lines 462 and 485) → `[GeneratedRegex]`
partial methods on `ScoringEngine`. The class becomes `partial`.

**Alternative considered:** Using `Regex.CacheSize` to increase the internal cache.
Rejected because it's a process-global setting and doesn't use `Compiled`.

### D4: VariantDetector GeneratedRegex — keep timeout via matchTimeoutMilliseconds

The 4 regex patterns contain Unicode (ä, ö, ü) and use `IgnoreCase | CultureInvariant`.
`[GeneratedRegex]` supports all of these. The timeout moves to the
`matchTimeoutMilliseconds` parameter of the attribute. The `Value` array pattern
stays — just holding `[GeneratedRegex]` partial method results instead of `new Regex()`.

### D5: SubtitleMuxed — Apply method on state

Change from `public set` to `private set`. The single caller in `DownloadWorker.cs:193`
currently does `_state.SubtitleMuxed = true`. Add an `Apply(PersistedSubtitleMuxed)` or
simple `MarkSubtitleMuxed()` method on the state, keeping it consistent with how all
other state mutations flow through explicit methods.

Check whether a persistence event exists for this — if so, route through Apply. If not,
a simple void method is fine since it's a transient flag not persisted.

### D6: DiskJsonOptions — shared converter array

Extract the 6 `JsonStringEnumConverter<T>` registrations into a `private static` array
(`_diskEnumConverters`). Both `Default` and `WriteFormatted` iterate and add from that
array. This avoids the duplication without changing behavior.

## Risks / Trade-offs

- **[GeneratedRegex Unicode]** Unicode in patterns with `CultureInvariant` is well-supported
  since .NET 7. Existing tests for `VariantDetector` and `ScoringEngine` will confirm.
  → Mitigation: run all Search and Scoring tests after change.

- **[Regex cache unbounded growth]** `ConcurrentDictionary` grows without eviction. In
  practice, ruleset patterns are finite (10s to low 100s) and stable. If rulesets are
  hot-reloaded with many unique patterns, memory could grow.
  → Mitigation: acceptable for v0.x. If needed later, switch to a bounded LRU cache.

- **[IOptions→IOptionsMonitor in ArrApi]** The `ApiKeyActionFilter` base class is `abstract`
  with 2 sealed subclasses. Changing the constructor parameter type is a coordinated edit
  across 3 classes. The `.Value` → `.CurrentValue` change is mechanical.
  → Mitigation: compile + existing ArrApi tests verify.

- **[SubtitleMuxed accessor change]** Must verify no external callers write to this
  property. Grep for `SubtitleMuxed =` to confirm only `DownloadWorker` does it.
  → Mitigation: compiler will catch any missed callers.
