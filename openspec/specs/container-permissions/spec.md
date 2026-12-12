# container-permissions Specification

## Purpose
Defines the non-root runtime user of the container, how it is overridden through the container runtime, data directory ownership and the umask.
## Requirements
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

### Requirement: Bundled rulesets reach an empty data folder
The image SHALL keep the bundled community rulesets outside `/app/data`, and the entrypoint SHALL copy them into the data folder when that folder contains neither a ruleset version file nor community rulesets. The entrypoint SHALL NOT overwrite rulesets that are already present.

#### Scenario: Empty bind-mounted data folder
- **WHEN** the container starts with an empty folder mounted at `/app/data` that the runtime user can write to
- **THEN** `/app/data/rulesets/community` SHALL contain the bundled rulesets and `/app/data/rulesets/version.txt` SHALL exist before the application starts

#### Scenario: Data folder already has rulesets
- **WHEN** the container starts with a data folder that already contains `rulesets/version.txt`
- **THEN** the entrypoint SHALL leave the existing rulesets unchanged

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

