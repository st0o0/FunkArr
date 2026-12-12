#!/bin/sh
set -e

# The container runs as the user the runtime selects (image default: 1654:1654).
# PUID/PGID are no longer supported; refuse to start if a leftover value does not
# match the actual identity, instead of running under an unexpected user.
uid=$(id -u)
gid=$(id -g)

if { [ -n "${PUID:-}" ] && [ "$PUID" != "$uid" ]; } || { [ -n "${PGID:-}" ] && [ "$PGID" != "$gid" ]; }; then
    echo "FunkArr: PUID/PGID are no longer supported. The container runs as ${uid}:${gid}." >&2
    echo "FunkArr: Remove PUID and PGID and set the user on the service instead:" >&2
    echo "FunkArr:   user: \"${PUID:-$uid}:${PGID:-$gid}\"" >&2
    exit 1
fi

# Group-writable files so other containers sharing the same GID can import
umask 0002

# Copy the bundled community rulesets into a data folder that has none yet.
# Docker pre-fills only empty named volumes, never a bind-mounted folder.
data="${FunkArr__DataPath:-/app/data}"
if [ ! -e "$data/rulesets/version.txt" ] && [ -z "$(ls -A "$data/rulesets/community" 2>/dev/null)" ]; then
    if ! { mkdir -p "$data/rulesets" && cp -R /app/bundled/rulesets/. "$data/rulesets/"; } 2>/dev/null; then
        echo "FunkArr: could not copy the bundled rulesets to $data/rulesets (is $data writable by ${uid}:${gid}?)" >&2
    fi
fi

exec dotnet FunkArr.dll
