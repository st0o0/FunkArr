## Why

The FunkArr image starts as root: `entrypoint.sh` creates a user from `PUID`/`PGID`, chowns `/app/data` and then drops privileges with `su-exec`. That keeps a root phase in every container start, forces a permanent `AVD-DS-0002` suppression in `.trivyignore`, and makes the security scan depend on an ignore file instead of on the image being clean. Docker already has a first-class way to choose the runtime identity (`user:`), so the root phase is not needed.

## What Changes

- **BREAKING** The image declares `USER 1654:1654` and never runs as root on its own. The `PUID` and `PGID` environment variables are removed; a different identity is selected with Compose `user: "UID:GID"` (or `docker run --user`).
- **BREAKING** The container no longer changes ownership of anything at startup. `/app/data` is owned by `1654:1654` in the image (so a fresh named volume works with the default identity); bind mounts and the download path must already be writable by the runtime identity.
- `entrypoint.sh` shrinks to a non-root launcher: it refuses to start with a clear message when a leftover `PUID`/`PGID` does not match the actual runtime identity, sets the group-writable umask, and `exec`s the application.
- `su-exec` is removed from the image.
- `.trivyignore` is deleted (its only entry was `AVD-DS-0002`).
- Documentation (both locales), `README.md`, `docker-compose.example.yml` and `docker-compose.dev.yml` show `user:` instead of `PUID`/`PGID` and explain what an upgrading installation has to change.
- Startup error messages that tell the user to check `PUID/PGID` point to the runtime user instead.

## Capabilities

### New Capabilities

None.

### Modified Capabilities

- `container-permissions`: the runtime identity is fixed in the image and overridden by the container runtime instead of `PUID`/`PGID`; root mode, startup chown and `su-exec` privilege dropping are removed; the umask requirement is corrected to the group-writable umask the image actually uses.

## Impact

- `Dockerfile`, `entrypoint.sh`, `.trivyignore`.
- `docker-compose.example.yml`, `docker-compose.dev.yml`.
- `README.md`, `docs/getting-started.md`, `docs/en/getting-started.md`, `docs/index.md`, `docs/en/index.md`, `docs/comparison.md`, `docs/en/comparison.md`, `scripts/soak/SOAK-TEST-PLAN.md`.
- `src/FunkArr.Core/Data/DataPaths.cs` (error message text only).
- Existing installations that set `PUID`/`PGID` to something other than `1654` must replace them with `user:` before upgrading; installations on the default identity need no change.
