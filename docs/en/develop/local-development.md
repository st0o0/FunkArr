# Local development

FunkArr runs in the dev stack, not with `dotnet run` on the host project: the container brings FFmpeg, the data paths and the *arr apps FunkArr talks to.

```bash
docker compose -f docker-compose.dev.yml up -d --build
```

| Service | URL |
|---|---|
| FunkArr | `http://localhost:6969` |
| Sonarr | `http://localhost:8989` |
| Radarr | `http://localhost:7878` |
| Prowlarr | `http://localhost:9696` |

FunkArr is built from your working tree. Run the same command again after backend changes. FunkArr uses the API key `funkarr-dev-api-key-01`, logs at `Debug` level, and downloads to a volume that Sonarr and Radarr also mount.

## Metadata keys

Enrichment needs TVDB and TMDB keys. Pass them in from your shell or a `.env` file next to the compose file:

```bash
TVDB_API_KEY=… TMDB_API_KEY=… docker compose -f docker-compose.dev.yml up -d --build
```

## Geo-restricted channels

The `proxy` profile adds a Gluetun container. ORF channels are routed through it; everything else goes direct. It needs WireGuard credentials in the environment:

```bash
docker compose -f docker-compose.dev.yml --profile proxy up -d --build
```

## Day to day

```bash
docker compose -f docker-compose.dev.yml logs -f funkarr     # follow the logs
docker compose -f docker-compose.dev.yml down                # stop
docker compose -f docker-compose.dev.yml down -v             # stop and wipe all data
```

For UI work, run the Vite dev server on top of the stack, see [Web UI](./web-ui). Configuration options are described in [Configuration](/en/configuration); the dev stack sets them as `FunkArr__…` environment variables.

## Mutation testing

[Stryker.NET](https://stryker-mutator.io/) changes production code in small steps and re-runs the tests. A mutant that survives means no test noticed the change.

```bash
bash scripts/run-mutation.sh                     # all targets (Docker)
bash scripts/run-mutation.sh FunkArr.Scoring     # a single target
bash scripts/run-mutation.sh FunkArr.Scoring --local   # without Docker, using the installed SDK
```

Targets are listed in `src/mutation-targets.txt`, the configuration lives in `src/stryker-config.json`. Reports go to `src/<Project>.Tests/StrykerOutput/` (git-ignored). Thresholds: target 80%, warning and break below 65%. Actors, options classes and string mutations are excluded; actor logic lives in the `*State` classes, which are mutated. CI runs it weekly via `.github/workflows/mutation.yml`, never on pull requests.
