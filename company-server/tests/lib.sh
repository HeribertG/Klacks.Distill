#!/usr/bin/env bash
# Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only
#
# Helpers of the distill-instance tests: assertions and a fresh server root in a temporary folder, with stub docker and age commands
# that record their arguments (and stdin) in $root/calls.log. Each test is a function whose body runs in a subshell; a counter
# variable would be lost there, so every failed assertion appends a line to a failure file that finish reads. On exit (also an early
# one) the file removes every server root the tests created (their paths are kept in a second file for the same reason).

set -euo pipefail
here="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
repo="$(cd "$here/../.." && pwd)"
failure_file="$(mktemp)"
roots_file="$(mktemp)"
export failure_file roots_file

remove_roots() {
  local created
  while IFS= read -r created; do
    [[ "$created" == "${TMPDIR:-/tmp}"/* ]] && chmod -R u+rwX "$created" && rm -rf "$created"
  done < "$roots_file"
  rm -f "$failure_file" "$roots_file"
}
trap remove_roots EXIT

record_failure() { echo "FAIL ${FUNCNAME[2]}: $1" | tee -a "$failure_file"; }
assert_eq() { [[ "$1" == "$2" ]] || record_failure "$3: expected '$2', got '$1'"; }
assert_contains() { [[ "$1" == *"$2"* ]] || record_failure "$3: missing '$2'"; }
assert_not_contains() { [[ "$1" != *"$2"* ]] || record_failure "$3: must not contain '$2'"; }
assert_file_mode() { assert_eq "$(stat -c %a "$1")" "$2" "mode of $(basename "$1")"; }

new_root() {
  root="$(mktemp -d)"
  echo "$root" >> "$roots_file"
  export DISTILL_COMPANY_ETC="$root/etc" DISTILL_COMPANY_OPT="$root/opt"
  export DISTILL_COMPANY_BACKUPS="$root/backups" DISTILL_DOCKER="$here/stubs/docker" DISTILL_IPTABLES="$here/stubs/iptables" DISTILL_TEST_MODE=1
  export STUB_CALLS="$root/calls.log" PATH="$here/stubs:$PATH" DISTILL_BACKUP_IDENTITY="$root/backup-identity.txt"
  mkdir -p "$root/etc/instances" "$root/etc/postgres/hba" "$root/etc/stt/clients" "$root/etc/caddy/conf/sites" \
    "$root/opt/instances" "$root/opt/releases" "$root/backups"
  ln -s "$repo/company-server" "$root/opt/current"
  printf 'DISTILL_VERSION=2027.01.1\nDISTILL_SUBNET_BASE=10.213.0.0\nDISTILL_IMAGE=ghcr.io/heribertg/klacks-distill:2027.01.1@sha256:%064d\n' 0 \
    > "$root/etc/server.env"
  echo "age1testrecipient" > "$root/etc/backup-recipient.txt"
  : > "$STUB_CALLS"
}

assert_no_plain_dump() {
  local found
  found="$(find "$root" -type f \( -name '*.dump' -o -name '*.sql' -o -name '*.backup' -o -name '*.tar' \) 2>/dev/null)"
  assert_eq "$found" "" "no plaintext dump anywhere under the server folders"
}

finish() {
  local count
  count="$(wc -l < "$failure_file")"
  if (( count > 0 )); then echo "$count failure(s) in $(basename "$0")"; exit 1; fi
  echo "ok $(basename "$0")"
}
