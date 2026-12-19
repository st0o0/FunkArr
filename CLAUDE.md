# CLAUDE.md

@AGENTS.md

## Workflow

Changes go through OpenSpec: `/opsx:explore` to think - `/opsx:propose` to create
a change (proposal/design/specs/tasks) - `/opsx:apply` to implement - `/opsx:archive`.

## Skill routing

### Project skills (FunkArr-specific)

- `e2e-verify` - runs the manual E2E test plan against the dev stack.
- `openspec-*` - the OpenSpec workflow behind the `/opsx:*` commands.

### Akka.NET conventions

The Anvil pages for actor design, state, messaging, persistence, streams, supervision and cluster are binding
(see AGENTS.md, Where to look). If the `anvil` Claude Code plugin is installed it hands the page over on the first edit per topic; otherwise read it yourself.
The FunkArr-specific extensions on top of that are in AGENTS.md.

### Plugin skills

- Akka.NET: `dotnet-skills:akka-*` (testing, best-practices, management). Where a plugin skill disagrees with AGENTS.md (for example `akka-hosting-actor-patterns` teaches `GenericChildPerEntityParent`; AGENTS.md requires `WithEntityRegion`), AGENTS.md wins.
- Actor patterns: `dotnet-skills:csharp-concurrency-patterns`
- C# coding: `dotnet-skills:csharp-coding-standards`, `dotnet-skills:csharp-type-design-performance`
- EF Core / DB: `dotnet-skills:efcore-patterns`, `dotnet-skills:database-performance`
- Testing: `dotnet-skills:akka-testing-patterns`, `dotnet-skills:testcontainers`, `dotnet-skills:snapshot-testing`
- Project structure: `dotnet-skills:project-structure`, `dotnet-skills:package-management`
- DI / Config: `dotnet-skills:microsoft-extensions-dependency-injection`, `dotnet-skills:microsoft-extensions-configuration`
- Aspire: `dotnet-skills:aspire-*`
- Serialization: `dotnet-skills:serialization`
- OpenTelemetry: `dotnet-skills:opentelementry-dotnet-instrumentation`
