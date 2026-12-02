# CLAUDE.md

@AGENTS.md

## Workflow

Changes go through OpenSpec: `/opsx:explore` to think - `/opsx:propose` to create
a change (proposal/design/specs/tasks) - `/opsx:apply` to implement - `/opsx:archive`.

## Skill routing

### Project skills (FunkArr-specific)

- `funkarr-actor` - **Load before creating/modifying any actor.** Pathfinder
  pattern with FunkArr namespaces, Persist/DeferAsync/SaveSnapshot pattern.
- `funkarr-message` - **Load before creating/modifying messages or persistence
  DTOs.** Commands, queries, events, three type worlds (Messages, Persistence, API).
- `funkarr-endpoint` - **Load before creating/modifying API endpoints.** Minimal
  API + actor Ask, for FunkArr.Api only.
- `funkarr-test` - **Load before writing tests.** TestKit with DataPaths,
  TestDataFiles.

### Akka.NET conventions

The Anvil pages for actor design, state, messaging, persistence, streams, supervision and cluster are binding
(see AGENTS.md, Where to look). If the `anvil` Claude Code plugin is installed it hands the page over on the first edit per topic; otherwise read it yourself.
The project skills above are the FunkArr-specific templates on top of that.

### Plugin skills

- Akka.NET: `dotnet-skills:akka-*` (hosting, testing, best-practices, management)
- Actor patterns: `dotnet-skills:csharp-concurrency-patterns`
- C# coding: `dotnet-skills:csharp-coding-standards`, `dotnet-skills:csharp-type-design-performance`
- EF Core / DB: `dotnet-skills:efcore-patterns`, `dotnet-skills:database-performance`
- Testing: `dotnet-skills:akka-testing-patterns`, `dotnet-skills:testcontainers`, `dotnet-skills:snapshot-testing`
- Project structure: `dotnet-skills:project-structure`, `dotnet-skills:package-management`
- DI / Config: `dotnet-skills:microsoft-extensions-dependency-injection`, `dotnet-skills:microsoft-extensions-configuration`
- Aspire: `dotnet-skills:aspire-*`
- Serialization: `dotnet-skills:serialization`
- OpenTelemetry: `dotnet-skills:opentelementry-dotnet-instrumentation`
