# Erste Schritte

## Docker Compose

```yaml
# docker-compose.yml
services:
  funkarr:
    image: ghcr.io/st0o0/funkarr:latest
    restart: unless-stopped
    ports:
      - "8080:6969"
    # UID:GID, dem dein Medienordner gehört (`id -u` und `id -g`)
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
# Datenordner vorher anlegen, damit er dir gehört und nicht root
mkdir -p funkarr-data
docker compose up -d
```

Die Web-Oberfläche ist unter `http://localhost:8080` erreichbar.

::: tip Hinweise
- **Benutzer**: Der Container läuft nie als root. `user:` legt UID/GID des FunkArr-Prozesses fest; nimm den Besitzer deines Medienordners, damit Sonarr/Radarr die Downloads importieren können. Ohne `user:` läuft der Prozess als `1654:1654`.
- **Schreibrechte**: FunkArr ändert keine Dateibesitzer. `/app/data` und der Download-Pfad müssen für den konfigurierten Benutzer schreibbar sein, sonst beendet sich der Container beim Start mit einer Meldung, die den Pfad nennt.
- **Regelwerke**: Beim ersten Start kopiert FunkArr die mitgelieferten Community-Regelwerke in einen leeren Datenordner. Spätere Aktualisierungen kommen von GitHub.
- **API-Schlüssel**: Ohne `FunkArr__ApiKey` wird der Standard-Schlüssel `funkarr-default-api-key` verwendet. Setze deinen eigenen für produktive Nutzung.
- **Datenbank**: SQLite ist Standard. Für PostgreSQL siehe [Konfiguration](configuration).
- **Pfade**: Sonarr/Radarr benötigen den Download-Pfad am selben Mount-Punkt um abgeschlossene Downloads importieren zu können.
- **Ports**: Im Docker-Netzwerk läuft FunkArr auf Port `6969`. Port `8080` ist nur das Host-Mapping.
:::

::: warning Umstieg von PUID/PGID
`PUID` und `PGID` werden nicht mehr unterstützt. Entferne beide Variablen und setze stattdessen `user: "<PUID>:<PGID>"` am Service. Sind die Variablen noch auf einen anderen Benutzer gesetzt, startet der Container nicht und schreibt die nötige Zeile ins Log. Installationen, die `PUID`/`PGID` nie gesetzt haben, müssen nichts ändern.

- **Lass deinen bisherigen `/app/data`-Mount genau so, wie er ist**, egal ob benanntes Volume oder Ordner. Die Dateien darin gehören bereits deiner `PUID:PGID`. Wechselst du auf einen neuen Ordner, startet FunkArr mit einer leeren Datenbank.
- **Bisher als root gelaufen (`PUID=0`)?** Setze `user: "0:0"`.
- **Kein `user`-Feld in deiner Oberfläche (Unraid, Synology, Portainer-Templates)?** Übergib `--user <PUID>:<PGID>` als zusätzliches Docker-Argument (Unraid: "Extra Parameters").
:::

### Benanntes Volume statt Ordner

Ein neues benanntes Volume für `/app/data` wird für den Standardbenutzer `1654:1654` angelegt, verwende ein neues also nur ohne `user:`. Ein Volume, das eine ältere Version bereits mit `PUID`/`PGID` genutzt hat, gehört diesem Benutzer und funktioniert mit dem passenden `user:` weiter.

```yaml
    volumes:
      - funkarr-data:/app/data
      - /path/to/media:/media
```

In diesem Fall muss `/path/to/media` für UID oder GID `1654` schreibbar sein (zum Beispiel `chown -R 1654:1654 /path/to/media/downloads`).

## Einrichtung in Prowlarr / Sonarr / Radarr

### Indexer (Prowlarr oder Sonarr/Radarr)

1. Neuen Indexer vom Typ **Newznab** hinzufügen
2. URL: `http://funkarr:6969/index/api`
3. API Key: der Wert, den du für `FunkArr__ApiKey` gesetzt hast
4. Testen und speichern

### Download Client (Sonarr / Radarr)

1. Neuen Download Client vom Typ **SABnzbd** hinzufügen
2. Host: `funkarr`, Port: `6969`
3. URL Base: `/download/api`
4. API Key: der Wert, den du für `FunkArr__ApiKey` gesetzt hast
5. Testen und speichern
