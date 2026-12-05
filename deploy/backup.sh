#!/usr/bin/env bash
# Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only
#
# One encrypted dump of the Distill database on this server (native installation, docs/deployment.md). Installed as
# /usr/local/sbin/distill-backup and run as root: nightly by distill-backup.timer ("nightly") and before every deployment
# ("pre-deploy"). pg_dump runs as the PostgreSQL superuser over the local socket (peer authentication, no password anywhere), its
# custom-format output is encrypted with age to a PUBLIC key (/etc/distill/backup-recipient.txt), so this server holds nothing that
# opens a dump; the private key lives only with the owner. A dump is written to a temporary name and renamed when complete, so a
# half-written file never looks like a backup. Dumps older than the retention (14 days) are deleted. The key ring certificate and
# setup-code.txt are never part of a dump (they are files, not database rows).
#
# Usage: distill-backup [nightly|pre-deploy]
# Environment (all optional): DISTILL_BACKUP_DIR, DISTILL_BACKUP_RECIPIENT, DISTILL_DATABASE, DISTILL_BACKUP_RETENTION_DAYS,
# DISTILL_PG_OS_USER.

set -euo pipefail
umask 077

readonly kind="${1:-nightly}"
readonly backup_dir="${DISTILL_BACKUP_DIR:-/srv/distill/backups}"
readonly recipient_file="${DISTILL_BACKUP_RECIPIENT:-/etc/distill/backup-recipient.txt}"
readonly database="${DISTILL_DATABASE:-distill}"
readonly retention_days="${DISTILL_BACKUP_RETENTION_DAYS:-14}"
readonly pg_os_user="${DISTILL_PG_OS_USER:-postgres}"
readonly name_prefix="distill"
readonly suffix=".dump.age"

case "$kind" in
  nightly|pre-deploy) ;;
  *) echo "Unknown kind '$kind' (nightly or pre-deploy)." >&2; exit 2 ;;
esac

command -v age >/dev/null || { echo "age is not installed." >&2; exit 1; }
command -v pg_dump >/dev/null || { echo "pg_dump is not installed." >&2; exit 1; }
[[ -s "$recipient_file" ]] || { echo "The recipient file $recipient_file is missing or empty." >&2; exit 1; }
[[ "$retention_days" =~ ^[0-9]+$ ]] && (( retention_days >= 1 )) || { echo "DISTILL_BACKUP_RETENTION_DAYS must be a whole number >= 1." >&2; exit 2; }

cd /
mkdir -p "$backup_dir"
chmod 0700 "$backup_dir"

stamp="$(date -u +%Y%m%dT%H%M%SZ)"
target="$backup_dir/${name_prefix}-${kind}-${stamp}${suffix}"
partial="$target.partial"
trap 'rm -f "$partial"' EXIT

runuser -u "$pg_os_user" -- pg_dump --format=custom --no-owner --no-privileges --dbname="$database" \
  | age --encrypt --recipients-file "$recipient_file" --output "$partial"

[[ -s "$partial" ]] || { echo "The dump is empty." >&2; exit 1; }
mv -f "$partial" "$target"
trap - EXIT

find "$backup_dir" -maxdepth 1 -type f -name "${name_prefix}-*${suffix}" -mtime "+$((retention_days - 1))" -delete
find "$backup_dir" -maxdepth 1 -type f -name "${name_prefix}-*${suffix}.partial" -mmin +60 -delete

echo "Backup written: $target ($(stat -c %s "$target") bytes)"
