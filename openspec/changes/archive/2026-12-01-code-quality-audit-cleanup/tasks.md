## 1. Build Config

- [x] 1.1 Add `<LangVersion>latest</LangVersion>` to `src/Directory.Build.props` in the first PropertyGroup

## 2. Shared Infrastructure in Core

- [x] 2.1 Create `src/FunkArr.Core/Json/JsonDefaults.cs` with `Api` (JsonSerializerDefaults.Web) and `ExternalApi` (CamelCase) static readonly options
- [x] 2.2 Create `src/FunkArr.Core/Text/StringNormalization.cs` with `NormalizeUmlauts(string)` static method (the 7 Replace chain)

## 3. JsonSerializerOptions Consolidation

- [x] 3.1 Replace `_jsonOptions` in `TmdbClient.cs` with `JsonDefaults.ExternalApi`
- [x] 3.2 Replace `_jsonOptions` in `TvdbClient.cs` with `JsonDefaults.ExternalApi`
- [x] 3.3 Replace `_jsonOptions` in `ArrSetupClient.cs` with `JsonDefaults.ExternalApi` (verify `PropertyNameCaseInsensitive = true` compat — if needed, keep local) — KEPT LOCAL: needs PropertyNameCaseInsensitive
- [x] 3.4 Replace `_jsonOptions` in `DownloadsApiEndpoints.cs` with `JsonDefaults.Api`
- [x] 3.5 Check `SystemApiEndpoints.cs` for duplicate options and replace if applicable — replaced with `JsonDefaults.Api`
- [x] 3.6 Deduplicate converter array in `DiskJsonOptions.cs` — extract shared `JsonConverter[]` array, add from both `Default` and `WriteFormatted`

## 4. VariantDetector GeneratedRegex

- [x] 4.1 Make `VariantDetector` class `partial`
- [x] 4.2 Convert 4 `new Regex(...)` to `[GeneratedRegex(...)]` partial methods with `matchTimeoutMilliseconds: 100`
- [x] 4.3 Update the `_patterns` array to call the new partial methods
- [x] 4.4 Run Search tests to verify: `dotnet run --project src/FunkArr.Search.Tests/FunkArr.Search.Tests.csproj`

## 5. ScoringEngine Regex Improvements

- [x] 5.1 Make `ScoringEngine` class `partial`
- [x] 5.2 Add `ConcurrentDictionary<string, Regex> _regexCache` static field
- [x] 5.3 Add `GetOrCreateRegex(string pattern)` helper returning cached `Regex` with `Compiled` and `_regexTimeout`
- [x] 5.4 Replace `Regex.IsMatch(input, pattern, ...)` in `EvaluateRegex` with cached instance call
- [x] 5.5 Replace `Regex.Match(input, pattern, ...)` in `ExtractCapture` with cached instance call
- [x] 5.6 Convert the 2 static date-extraction patterns (lines 462, 485) to `[GeneratedRegex]` partial methods
- [x] 5.7 Run Scoring tests to verify: `dotnet run --project src/FunkArr.Scoring.Tests/FunkArr.Scoring.Tests.csproj`

## 6. NormalizeUmlauts Deduplication

- [x] 6.1 Replace `ScoringEngine.NormalizeUmlauts` body with call to `StringNormalization.NormalizeUmlauts`
- [x] 6.2 Replace `LevenshteinDistance.Normalize` body with `StringNormalization.NormalizeUmlauts(input).Trim()`
- [x] 6.3 Run Scoring and Enrichment tests to verify

## 7. StringComparison.Ordinal

- [x] 7.1 Add `StringComparison.Ordinal` to 3 `StartsWith` calls in `RuleSetResolverState.cs:197,201,205`
- [x] 7.2 Check `MovieEnricher.cs` for missing `StringComparison` and fix if applicable — N/A: uses Span<char>.EndsWith which is inherently ordinal
- [x] 7.3 Run RuleSet and Enrichment tests to verify

## 8. TestOptionsMonitor Cleanup

- [x] 8.1 Delete private `TestOptionsMonitor<T>` from `TmdbClientErrorTests.cs`
- [x] 8.2 Delete private `TestOptionsMonitor<T>` from `TmdbClientTests.cs`
- [x] 8.3 Delete private `TestOptionsMonitor<T>` from `TvdbClientCacheTests.cs`
- [x] 8.4 Delete private `TestOptionsMonitor<T>` from `TvdbClientTests.cs`
- [x] 8.5 Delete private `TestOptionsMonitor` from `HistoryWorkerRecoveryTests.cs`, replace with shared generic version
- [x] 8.6 Delete private `TestOptionsMonitor` from `HistoryWorkerTests.cs`, replace with shared generic version
- [x] 8.7 Delete private `OptionsMonitorStub<T>` from `RuleSetUpdaterDegradedTests.cs`, replace with shared `TestOptionsMonitor<T>`
- [x] 8.8 Add `using FunkArr.Tests.Shared;` where needed, run all affected test projects

## 9. IOptions to IOptionsMonitor in ArrApi

- [x] 9.1 Change `IOptions<FunkArrOptions>` to `IOptionsMonitor<FunkArrOptions>` in `ApiKeyActionFilter.cs` (base + 2 subclasses), update `.Value` to `.CurrentValue`
- [x] 9.2 Change `IOptions<ArrApiOptions>` to `IOptionsMonitor<ArrApiOptions>` in `NewznabSearchService.cs`, update `.Value` to `.CurrentValue`
- [x] 9.3 Change `IOptions<DownloadOptions>` to `IOptionsMonitor<DownloadOptions>` in `SabnzbdQueueService.cs`, update `.Value` to `.CurrentValue`
- [x] 9.4 Run ArrApi tests to verify: `dotnet run --project src/FunkArr.ArrApi.Tests/FunkArr.ArrApi.Tests.csproj`

## 10. Minor Fixes

- [x] 10.1 Change `HashSet<char>` to `FrozenSet<char>` for `_explicitInvalidChars` in `DataPaths.cs`, add `using System.Collections.Frozen`
- [x] 10.2 Change `SubtitleMuxed { get; set; }` to `{ get; private set; }` in `DownloadWorkerState.cs`, add `SetSubtitleMuxed(bool)` method
- [x] 10.3 Update callers in `DownloadWorker.cs` and `DownloadWorkerSubtitleTests.cs` to use the new method

## 11. Final Verification

- [x] 11.1 `dotnet build src/FunkArr.slnx` — no errors
- [x] 11.2 `dotnet format src/FunkArr.slnx --verify-no-changes` — clean
- [x] 11.3 Run all test projects to confirm no regressions (Download.Tests has pre-existing flaky file-lock issue)
