#!/usr/bin/env bash
# Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only
# Guard (owner decision O10): distill-instance never writes a plaintext dump. Every pg_dump is piped into "age --encrypt" on the same
# or the next line; no pg_dump output is redirected into a file; no update/dump folder is named.
# shellcheck source=company-server/tests/lib.sh
source "$(dirname "$0")/lib.sh"
tool="${DISTILL_GUARD_TOOL:-$repo/company-server/distill-instance}"

test_every_pg_dump_goes_into_age() (
  local offenders
  offenders="$(awk '/pg_dump/ { if ($0 ~ /\| *age --encrypt/) next; following = ""; getline following; if (following ~ /^ *\| *age --encrypt/) next; print FILENAME ":" NR ": " $0 }' "$tool")"
  assert_eq "$offenders" "" "pg_dump without age"
)

test_no_dump_is_redirected_into_a_file() (
  assert_eq "$(grep -nE 'pg_dump[^|]*>' "$tool" || true)" "" "pg_dump redirected"
  assert_eq "$(grep -nE '\.dump"?( |$)|distill-company/update|state_dir' "$tool" | grep -v '\.dump\.age' || true)" "" "plaintext dump paths"
)

test_every_pg_dump_goes_into_age
test_no_dump_is_redirected_into_a_file
finish
