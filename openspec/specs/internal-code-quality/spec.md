# internal-code-quality Specification

## Purpose
Defines internal code-quality rules such as centralized JSON serializer options, regex source generation, ordinal string comparisons, shared test helpers and consistent IOptionsMonitor usage.

## Requirements

### Requirement: Centralized JSON serializer options
Duplicate `JsonSerializerOptions` instances with identical configuration SHALL be
replaced by shared static instances in `FunkArr.Core`. Domain-specific options with
unique converters or naming policies SHALL remain local to their owning project.

#### Scenario: API endpoint uses shared options
- **WHEN** an API endpoint serializes JSON with standard web defaults
- **THEN** it SHALL use `JsonDefaults.Api` from FunkArr.Core

#### Scenario: External API client uses shared options
- **WHEN** an HTTP client serializes/deserializes for an external API using CamelCase
- **THEN** it SHALL use `JsonDefaults.ExternalApi` from FunkArr.Core

#### Scenario: Specialized options remain local
- **WHEN** a component needs unique converters or naming policy (e.g., SnakeCaseLower, enum string converters)
- **THEN** it SHALL define its own local `JsonSerializerOptions` instance

### Requirement: Static regex patterns use source generation
Static regex patterns known at compile time SHALL use `[GeneratedRegex]` attributes
instead of `new Regex()` or static `Regex.Match()`/`Regex.IsMatch()`.

#### Scenario: VariantDetector patterns
- **WHEN** `VariantDetector` matches media variant patterns against titles
- **THEN** all 4 patterns SHALL be `[GeneratedRegex]` partial methods with `CultureInvariant` and timeout

#### Scenario: ScoringEngine date extraction
- **WHEN** `ScoringEngine` extracts German date patterns from text
- **THEN** the 2 static date patterns SHALL be `[GeneratedRegex]` partial methods

### Requirement: Dynamic regex patterns are cached
User-configured regex patterns evaluated at runtime SHALL be cached in a
`ConcurrentDictionary<string, Regex>` to avoid repeated compilation.

#### Scenario: Scoring evaluates same pattern multiple times
- **WHEN** `ScoringEngine` evaluates the same user-configured regex pattern across multiple candidates
- **THEN** the compiled `Regex` instance SHALL be reused from cache

### Requirement: Shared umlaut normalization
Umlaut normalization logic (ä→ae, ö→oe, ü→ue, ß→ss and uppercase variants) SHALL
exist in exactly one location in `FunkArr.Core`. All callers SHALL reference the
shared implementation.

#### Scenario: Scoring normalizes title
- **WHEN** `ScoringEngine.NormalizeUmlauts` is called
- **THEN** it SHALL delegate to the shared `StringNormalization.NormalizeUmlauts` in Core

#### Scenario: Enrichment normalizes for Levenshtein
- **WHEN** `LevenshteinDistance.Normalize` is called
- **THEN** it SHALL delegate to the shared method (plus its own `.Trim()`)

### Requirement: String comparisons use ordinal where culture is irrelevant
String prefix/suffix checks on known ASCII-only prefixes (e.g., `"tvdb:"`, `"imdb:"`)
SHALL use `StringComparison.Ordinal`.

#### Scenario: RuleSetResolverState ID prefix matching
- **WHEN** `RuleSetResolverState` checks ID prefixes with `StartsWith`
- **THEN** all 3 calls SHALL pass `StringComparison.Ordinal`

### Requirement: No duplicate test infrastructure helpers
When a shared test helper exists in `FunkArr.Tests.Shared`, test projects SHALL NOT
define private copies of the same helper.

#### Scenario: TestOptionsMonitor usage
- **WHEN** a test needs an `IOptionsMonitor<T>` stub
- **THEN** it SHALL use `TestOptionsMonitor<T>` from `FunkArr.Tests.Shared`

### Requirement: Consistent IOptionsMonitor usage
Long-lived and scoped services SHALL use `IOptionsMonitor<T>` for options access,
consistent with the rest of the codebase.

#### Scenario: ArrApi action filters and services
- **WHEN** `ApiKeyActionFilter`, `NewznabSearchService`, or `SabnzbdQueueService` access options
- **THEN** they SHALL use `IOptionsMonitor<T>` with `.CurrentValue`
