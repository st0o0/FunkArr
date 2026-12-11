## 1. Image

- [x] 1.1 Rewrite `entrypoint.sh` as a non-root launcher: legacy `PUID`/`PGID` guard, `umask 0002`, `exec dotnet FunkArr.dll`
- [x] 1.2 Update the `Dockerfile` runtime stage: remove `su-exec`, create `/app/data/temp` owned by `1654:1654`, copy the application with `--chown=1654:1654`, set `HOME=/tmp`, add `USER 1654:1654`
- [x] 1.3 Delete `.trivyignore`

## 2. Application

- [x] 2.1 Reword the two `DataPaths.EnsureWritableDirectory` error messages to refer to the container user instead of `PUID/PGID`, and adjust any test asserting the old text

## 3. Compose files and documentation

- [x] 3.1 `docker-compose.example.yml`: replace the `PUID`/`PGID` block with a commented `user:` entry and a note on volume ownership
- [x] 3.2 `docker-compose.dev.yml`: remove `PUID`/`PGID`
- [x] 3.3 `docs/en/getting-started.md` and `docs/getting-started.md`: show `user:` in the example, replace the PUID/PGID note, add the upgrade steps
- [x] 3.4 `README.md`, `docs/index.md`, `docs/en/index.md`, `docs/comparison.md`, `docs/en/comparison.md`, `scripts/soak/SOAK-TEST-PLAN.md`: replace PUID/PGID wording

## 4. Verification

- [x] 4.1 `dotnet build src/FunkArr.slnx` with 0 warnings, `dotnet format src/FunkArr.slnx --verify-no-changes`, and the affected test project passes
- [x] 4.2 Build the image; confirm with the default identity that the process runs as `1654`, `/healthz` answers and the download path is created with group-writable permissions
- [x] 4.3 Start the image with `user: "1000:1000"` on writable mounts and confirm it starts; start it with `PUID=1000` and no `user:` and confirm the guard exits non-zero with the migration message
- [x] 4.4 Run the Trivy misconfiguration scan on the repository without an ignore file and confirm no CRITICAL/HIGH finding
