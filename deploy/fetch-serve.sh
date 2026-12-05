#!/usr/bin/env bash
# Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only
#
# The only command the server user "distill-fetch" may run (installed as /usr/local/sbin/distill-fetch-serve and forced by
# "restrict,command=..." in its authorized_keys; deploy/fetch-backup.ps1 is the client). It reads the requested command from
# SSH_ORIGINAL_COMMAND and only ever reads /srv/distill/backups, whose files the user can read but not change (group distill-fetch):
#   newest          prints "<name> <dump bytes> <key ring bytes>" of the newest backup (key ring bytes 0 when that file is missing)
#   dump <name>     streams <name>.dump.age
#   keyring <name>  streams <name>.keyring.tar.age
# <name> must look like distill-nightly-20261205T020000Z; nothing else is accepted. Everything streamed is age-encrypted.

set -euo pipefail

readonly dir="${DISTILL_BACKUP_DIR:-/srv/distill/backups}"
readonly name_rule='^distill-(nightly|pre-deploy)-[0-9]{8}T[0-9]{6}Z$'

size_of() { if [[ -f "$1" ]]; then stat -c %s "$1"; else echo 0; fi; }

read -r verb name extra <<< "${SSH_ORIGINAL_COMMAND:-}" || true
case "${verb:-}" in
  newest)
    [[ -z "${name:-}" ]] || exit 2
    newest="$(ls -1t "$dir"/distill-*.dump.age 2>/dev/null | head -n1 || true)"
    [[ -n "$newest" ]] || { echo "No backup." >&2; exit 3; }
    base="$(basename "$newest" .dump.age)"
    echo "$base $(size_of "$newest") $(size_of "$dir/$base.keyring.tar.age")"
    ;;
  dump|keyring)
    [[ "${name:-}" =~ $name_rule && -z "${extra:-}" ]] || { echo "Unexpected name." >&2; exit 2; }
    if [[ "$verb" == dump ]]; then file="$dir/$name.dump.age"; else file="$dir/$name.keyring.tar.age"; fi
    [[ -f "$file" ]] || { echo "No such backup." >&2; exit 3; }
    exec cat -- "$file"
    ;;
  *)
    echo "Allowed: newest | dump <name> | keyring <name>" >&2
    exit 2
    ;;
esac
