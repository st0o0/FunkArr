---
paths:
  - "src/**/*.cs"
---

# FunkArr C# and enum conventions

## FunkArr-specific C# extensions

- **Never modify `.editorconfig`** to silence naming or style warnings. Fix the
  code to match, not the other way around.
- Tests pass `TestContext.Current.CancellationToken` to every call that accepts a
  `CancellationToken` (xUnit1051). The analyzer's code fix can apply it:
  `dotnet format analyzers src/FunkArr.slnx --diagnostics xUnit1051 --severity info`.

## FunkArr-specific enum extensions

- **Persistence enums have explicit `int` values.** Every member of every enum in
  `FunkArr.Persistence` is assigned a value (`Show = 0, Movie = 1`), starting at 0.
  Values are a stored contract: never change, reuse, or reorder them. New members get
  a new, unused value (gaps are fine, e.g. `PersistedSearchSource.Feed = 4`).
- **Every new enum starts with an explicit `Unknown = 0` member**, in every project
  (Api, ArrApi, Messages, Persistence). Existing Persistence enums keep
  their stored values (`Show = 0`) and are not renumbered.
- **No `[JsonStringEnumMemberName]` on API enums.** API enums serialize as integers.
  Never put serialization attributes on `FunkArr.Messages` or `FunkArr.Persistence` enums.
