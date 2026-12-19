---
paths:
  - "src/FunkArr.Api/**"
  - "src/FunkArr.Api.Tests/**"
  - "src/FunkArr.ArrApi/**"
  - "src/FunkArr.ArrApi.Tests/**"
---

# API conventions

## API conventions (FunkArr.Api)

### Endpoint files
- One static class per feature area: `{Feature}ApiEndpoints.cs`.
- One extension method `Map{Feature}Api(this WebApplication app)` per class.
- All handlers are inline lambdas. No `private static` handler methods
  (method group references prohibited). If a lambda grows too large, the
  logic belongs in the domain layer, not in a helper method.
- Constants (timeouts, JsonSerializerOptions) are `private static readonly`
  fields on the class  - that is the only non-lambda content.
- Exception: `SystemApiEndpoints` setup checks are co-located with the
  endpoint (self-contained health probes, no domain actor).

### Endpoint lambda shape
Every handler follows: (1) resolve actor(s) from `IActorRegistry`,
(2) Ask with a message (`request.ToMessage()`/`request.ToCommand()` if
mapping needed), (3) switch on response -> `IResult`. No business logic,
no multi-actor orchestration in the lambda body.

### Route paths
- Groups: `/api/{feature}` (plural for collections: `downloads`,
  `rulesets`; singular where natural: `mediathek`, `feed`, `system`,
  `setup`).
- Sub-resources use consistent nesting: queue operations under `/queue/`,
  history under `/history/`.
- Actions on a resource: `POST /resource/{id}/action`.
- Collection-level actions: `POST /resource/action`.
- Root of a group uses `"/"`, not `""`.

### Request and response models
- Organized in `Models/{Feature}/` subfolders: Downloads, RuleSets,
  Scoring, Feed, Mediathek, System, Setup, Shared. Namespace stays
  `FunkArr.Api.Models` (subfolders are for physical organization only).
- Shared types (`MediaType`, `OperationResult`, `ErrorResponse`) live
  in `Models/Shared/`.
- Enums live with the feature that owns them, not in a central `Enums.cs`.
- A file contains either request records or response records, not both
  (unless matched pair for a single endpoint).

### Enums over strings
- Request/response records use enum types for all known finite values.
  Never `string` for a value from a known set.
- API enums serialize as integers (no global `JsonStringEnumConverter`).
  Per-type string converters remain on SABnzbd enums and disk-model enums.
- Query parameters that represent enums bind directly as the enum type.
- Only exception: values passed through 1:1 to an external API (e.g.
  MediathekViewWeb `SortBy`/`SortOrder`).
- Response records never use `.ToString()` on enum values.
- `DateTimeOffset` stays `DateTimeOffset`, never `.ToString("o")`.
  `TimeOnly` stays `TimeOnly`, never `.ToString("HH:mm")`.

### Mapping extensions
- Live in `Extensions/{Feature}MappingExtensions.cs`.
- `ToApi()` for domain -> API model, `ToMessage()`/`ToCommand()` for
  API -> domain.
- Enum mapping via exhaustive switch (per enum-conventions rules).
- These are the only non-inline code the endpoint layer calls besides
  `IActorRegistry.GetAsync` and `actor.Ask`.
