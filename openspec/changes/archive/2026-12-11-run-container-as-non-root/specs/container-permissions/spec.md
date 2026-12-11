## ADDED Requirements

### Requirement: Non-root runtime identity
The image SHALL declare the numeric user `1654:1654` and the FunkArr process SHALL run with that identity unless the container runtime overrides it. No process in the container SHALL run as root unless the operator explicitly selects UID 0 through the container runtime.

#### Scenario: Default identity
- **WHEN** the container starts without a user override
- **THEN** the FunkArr process SHALL run as UID 1654 and GID 1654
- **AND** the first process of the container SHALL already run as UID 1654

#### Scenario: Identity overridden by the runtime
- **WHEN** the container starts with the runtime user set to `1000:1000`
- **THEN** the FunkArr process SHALL run as UID 1000 and GID 1000
- **AND** the application SHALL start successfully when `/app/data` and the download path are writable by that identity

#### Scenario: Image passes the root-user check
- **WHEN** the Dockerfile is scanned for misconfigurations without an ignore file
- **THEN** the scan SHALL NOT report that the image user is root

### Requirement: Legacy identity variables are rejected
The entrypoint SHALL refuse to start when `PUID` or `PGID` is set to a value that differs from the actual runtime UID or GID, and SHALL print a message that names the runtime `user` setting as the replacement.

#### Scenario: Leftover PUID does not match
- **WHEN** the container starts as `1654:1654` with `PUID=1000`
- **THEN** the container SHALL exit with a non-zero exit code before the application starts
- **AND** the error output SHALL state that `PUID`/`PGID` are no longer supported and that `user: "1000:<gid>"` must be set instead

#### Scenario: Leftover variables match the runtime identity
- **WHEN** the container starts with the runtime user `1000:1000` and `PUID=1000`, `PGID=1000`
- **THEN** the application SHALL start normally

### Requirement: Data directory ownership in the image
The image SHALL contain `/app/data` owned by `1654:1654`. The container SHALL NOT change the ownership of any file or directory at startup.

#### Scenario: Fresh named volume
- **WHEN** a new named volume is mounted at `/app/data` and the container starts with the default identity
- **THEN** the application SHALL be able to create its database and working files in `/app/data`

#### Scenario: No ownership change at startup
- **WHEN** the container starts with files in `/app/data` or `/media` owned by another UID
- **THEN** the ownership of those files SHALL remain unchanged

### Requirement: Group-writable umask
The entrypoint SHALL set umask `0002` before starting the application so that containers sharing the group can modify the files FunkArr creates.

#### Scenario: Created files are group-writable
- **WHEN** the FunkArr process creates a file and a directory in the download path
- **THEN** the file SHALL have permissions 664 and the directory 775

## REMOVED Requirements

### Requirement: Configurable runtime user identity
**Reason**: `PUID`/`PGID` required the container to start as root. The identity is now fixed in the image and overridden through the container runtime.
**Migration**: Remove `PUID` and `PGID` and set `user: "UID:GID"` on the service (or `docker run --user UID:GID`). Installations on the default `1654:1654` only remove the variables.

### Requirement: Root mode bypass
**Reason**: There is no root phase to bypass any more.
**Migration**: An installation that must run as root sets `user: "0:0"` explicitly.

### Requirement: Data directory ownership
**Reason**: A non-root process cannot change ownership, and startup chown is replaced by the ownership baked into the image.
**Migration**: Make `/app/data` (bind mounts) writable by the runtime identity once, for example `chown -R UID:GID <host path>`.

### Requirement: Media volume not modified
**Reason**: Superseded by "Data directory ownership in the image", which forbids every ownership change at startup.
**Migration**: None.

### Requirement: Privilege dropping via su-exec
**Reason**: The process starts unprivileged, so there is nothing to drop and `su-exec` is removed from the image.
**Migration**: None.

### Requirement: No umask workaround
**Reason**: The image has used umask `0002` so that Sonarr/Radarr can import files through a shared group; the requirement is replaced by "Group-writable umask".
**Migration**: None.
