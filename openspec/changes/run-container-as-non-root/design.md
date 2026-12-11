## Context

The runtime stage of the image has no `USER` instruction. `entrypoint.sh` runs as root, resolves `PUID`/`PGID` (default `1654`), creates a matching user and group, recursively chowns `/app/data`, creates and chowns the download path, sets `umask 0002` and finally runs `su-exec <user> dotnet FunkArr.dll`. Trivy reports this as `AVD-DS-0002` ("Image user should not be root"), which is suppressed in `.trivyignore`.

The base image `mcr.microsoft.com/dotnet/aspnet:10.0-alpine` already ships a non-root user `app` with UID/GID `1654`, which is why `1654` is the current default. njord (same base image) already runs with `USER 1654:1654`.

Constraints:

- Sonarr/Radarr import completed downloads from a shared volume, so files FunkArr writes must stay group-writable (`umask 0002`).
- Existing installations own `/app/data` with whatever `PUID:PGID` they configured.
- Version 0.x: breaking changes are allowed, but an upgrade must fail loudly, not silently run under the wrong identity.

## Goals / Non-Goals

**Goals:**

- No root phase: the image runs as `1654:1654` from the first process on.
- A custom identity is chosen with the container runtime's own mechanism (`user:`).
- `.trivyignore` is no longer needed.
- An installation that still passes a non-matching `PUID`/`PGID` gets one clear startup error that says what to change.
- The example compose file and the docs show exactly what a deployment has to contain.

**Non-Goals:**

- Read-only root filesystem, dropped capabilities or a distroless/chiseled base image.
- Changing how Sonarr/Radarr containers are configured.
- Automatic migration of volume ownership.

## Decisions

### Fixed image user, override through the runtime

The Dockerfile sets `USER 1654:1654` (numeric, so the scanner and Kubernetes `runAsNonRoot` can verify it). A different identity is set with Compose `user: "1000:1000"`.

Alternative considered: keep `PUID`/`PGID` and start as root. Rejected: it is the cause of the finding and duplicates a feature Docker already has.

### Keep a minimal non-root `entrypoint.sh`

The script stays, but it only does three things, none of which need root:

1. If `PUID` or `PGID` is set and differs from `id -u` / `id -g`, print an error naming the `user:` setting and exit with a non-zero code.
2. `umask 0002`.
3. `exec dotnet FunkArr.dll`.

Alternative considered: `ENTRYPOINT ["dotnet", "FunkArr.dll"]` with no script. Rejected: .NET has no managed umask API, and without the guard an upgraded installation with `PUID=1000` would silently run as `1654` and fail later with scattered permission errors on data owned by `1000`.

Fail fast instead of warn: a warning scrolls away in the log while the application half-starts; a refusal with the exact fix is easier to act on. When the legacy variables match the actual identity (for example a leftover `PUID=1654`), the container starts normally.

### No ownership changes at startup

A non-root process cannot chown, and it should not need to. The image creates `/app/data` owned by `1654:1654`, so Docker initialises a fresh named volume with that ownership. For everything else the operator is responsible: bind mounts and the download path must be writable by the runtime identity. `DataPaths.EnsureWritableDirectory` already probes the download directories at startup and throws a descriptive error; only its wording changes.

### Correct the umask requirement

The current spec demands umask `0022`, but the shipped entrypoint has used `0002` so that containers sharing the GID can import files. The delta spec records `0002` as the requirement, because that is the behaviour installations rely on.

### Running with an arbitrary UID

With `user: "1000:1000"` there is no passwd entry and `HOME` is unset or not writable. The image sets `HOME=/tmp` so libraries that look for a home directory have a writable location. This is verified in the tasks by starting the image with a non-default `user:`.

## Risks / Trade-offs

- [Installation with a custom `PUID` upgrades without reading the notes] → the entrypoint guard stops the container with the exact `user:` line to add.
- [Named volume plus custom `user:`] → the volume is initialised as `1654:1654` and is not writable by another UID. Documented: use a bind mount owned by that UID, or keep the default identity.
- [Installation that ran in root mode (`PUID=0`)] → must set `user: "0:0"` explicitly; documented as possible but not recommended.
- [Download path does not exist and its parent is not writable] → previously created by root; now the application fails at startup with the `DataPaths` error. Documented in the getting-started notes.

## Migration Plan

1. Default identity (`PUID`/`PGID` unset or `1654`): pull the new image, remove the variables if present. No ownership change is needed.
2. Custom identity (`PUID=1000`, `PGID=1000`): remove both variables and add `user: "1000:1000"` to the service. Data is already owned by that identity.
3. Rollback: pin the previous image tag and restore the variables.

The change is released as a breaking change (`feat!:`) so the release notes carry the migration steps.
