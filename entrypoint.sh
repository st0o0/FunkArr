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

exec dotnet FunkArr.dll
