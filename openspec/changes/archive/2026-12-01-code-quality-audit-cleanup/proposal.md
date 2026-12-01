## Why

A full dotnet-skills audit (coding standards, type design, performance, DI, concurrency,
serialization, nullable, project structure) identified 18 findings across the codebase.
12 are low-risk mechanical improvements worth applying now; the remaining 6 are either
too large (JSON source generators), too risky (record struct for Akka messages), or too
broad (ThrowIfNull everywhere) for a single change.

## What Changes

- Add `<LangVersion>latest</LangVersion>` to `Directory.Build.props` for explicit C# 14 opt-in
- Centralize duplicate `JsonSerializerOptions` instances into a shared `JsonDefaults` class in Core (~8 redundant instances eliminated)
- Convert `VariantDetector` regex patterns from `new Regex()` to `[GeneratedRegex]` partial methods
- Deduplicate identical `NormalizeUmlauts` logic from `ScoringEngine` and `LevenshteinDistance` into a shared method in Core
- Add `StringComparison.Ordinal` to `StartsWith`/`EndsWith` calls in `RuleSetResolverState` and `MovieEnricher`
- Remove 7 private `TestOptionsMonitor<T>` copies across test projects, use the shared version from `FunkArr.Tests.Shared`
- Add `ConcurrentDictionary<string, Regex>` cache for dynamic regex patterns in `ScoringEngine`, convert 2 static date-extraction patterns to `[GeneratedRegex]`
- Change `IOptions<T>` to `IOptionsMonitor<T>` in `ApiKeyActionFilter`, `NewznabSearchService`, `SabnzbdQueueService`
- Change `HashSet<char>` to `FrozenSet<char>` for static `_explicitInvalidChars` in `DataPaths`
- Change `SubtitleMuxed` from public to private setter in `DownloadWorkerState`
- Deduplicate converter registrations in `DiskJsonOptions`

## Capabilities

### New Capabilities

_None — this change modifies implementation details only, no new behavior._

### Modified Capabilities

_None — no spec-level behavior changes. All modifications are internal code quality
improvements that preserve existing behavior._

## Impact

- **Build config**: `Directory.Build.props` gains `LangVersion`
- **FunkArr.Core**: New `JsonDefaults` static class, new `StringNormalization` static class
- **FunkArr.Search**: `VariantDetector` becomes `partial` for `[GeneratedRegex]`
- **FunkArr.Scoring**: `ScoringEngine` becomes `partial`, gains regex cache
- **FunkArr.Enrichment**: `LevenshteinDistance` delegates to shared umlaut normalization
- **FunkArr.RuleSet**: `RuleSetResolverState` and `DiskJsonOptions` minor edits
- **FunkArr.ArrApi**: `IOptions<T>` → `IOptionsMonitor<T>` in 3 files
- **FunkArr.Download**: `DownloadWorkerState.SubtitleMuxed` accessor change
- **Test projects**: 7 private helper classes removed, shared version used
- **No API changes, no behavior changes, no persistence format changes**
