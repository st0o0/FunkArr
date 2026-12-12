# Getting Started

## Docker Compose

```yaml
# docker-compose.yml
services:
  funkarr:
    image: ghcr.io/st0o0/funkarr:latest
    restart: unless-stopped
    ports:
      - "8080:6969"
    # UID:GID that owns your media folder (run `id -u` and `id -g`)
    user: "1000:1000"
    volumes:
      - ./funkarr-data:/app/data
      - /path/to/media:/media
    environment:
      - FunkArr__ApiKey=your-api-key-here
      - FunkArr__Download__Path=/media/downloads
      - FunkArr__Download__Categories__0__Name=tv
      - FunkArr__Download__Categories__0__Dir=tv
      - FunkArr__Download__Categories__1__Name=movies
      - FunkArr__Download__Categories__1__Dir=movies
```

```bash
# Create the data folder first so it belongs to you, not to root
mkdir -p funkarr-data
docker compose up -d
```

The web UI is available at `http://localhost:8080`.

::: tip Notes
- **User**: The container never runs as root. `user:` sets the UID/GID of the FunkArr process; use the owner of your media folder so Sonarr/Radarr can import the downloads. Without `user:` the process runs as `1654:1654`.
- **Write access**: FunkArr does not change file ownership. `/app/data` and the download path must be writable by the configured user, otherwise the container stops at startup with a message naming the path.
- **Rulesets**: On the first start FunkArr copies the bundled community rulesets into an empty data folder. Later updates come from GitHub.
- **API Key**: Without `FunkArr__ApiKey`, the default key `funkarr-default-api-key` is used. Set your own for production use.
- **Database**: SQLite is the default. For PostgreSQL see [Configuration](configuration).
- **Paths**: Sonarr/Radarr need the download path mounted at the same path to import completed downloads.
- **Ports**: Inside the Docker network, FunkArr runs on port `6969`. Port `8080` is only the host mapping.
:::

::: warning Upgrading from PUID/PGID
`PUID` and `PGID` are no longer supported. Remove both variables and set `user: "<PUID>:<PGID>"` on the service instead. If the variables are still set to a different user, the container refuses to start and logs the line to add. Installations that never set `PUID`/`PGID` need no change.

- **Keep your existing `/app/data` mount exactly as it is**, whether it is a named volume or a folder. Its files already belong to your `PUID:PGID`. If you switch to a new folder, FunkArr starts with an empty database.
- **Ran as root before (`PUID=0`)?** Set `user: "0:0"`.
- **No `user` field in your UI (Unraid, Synology, Portainer templates)?** Pass `--user <PUID>:<PGID>` as an extra Docker argument (Unraid: "Extra Parameters").
:::

### Named volume instead of a folder

A new named volume for `/app/data` is created for the default user `1654:1654`, so use a new one only without `user:`. A volume that an older version already used with `PUID`/`PGID` belongs to that user and keeps working with the matching `user:`.

```yaml
    volumes:
      - funkarr-data:/app/data
      - /path/to/media:/media
```

In that case `/path/to/media` must be writable by UID or GID `1654` (for example `chown -R 1654:1654 /path/to/media/downloads`).

## Setup in Prowlarr / Sonarr / Radarr

### Indexer (Prowlarr or Sonarr/Radarr)

1. Add a new indexer of type **Newznab**
2. URL: `http://funkarr:6969/index/api`
3. API Key: the value you set for `FunkArr__ApiKey`
4. Test and save

### Download Client (Sonarr / Radarr)

1. Add a new download client of type **SABnzbd**
2. Host: `funkarr`, Port: `6969`
3. URL Base: `/download/api`
4. API Key: the value you set for `FunkArr__ApiKey`
5. Test and save
