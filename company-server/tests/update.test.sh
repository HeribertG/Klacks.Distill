#!/usr/bin/env bash
# Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only
# update of distill-instance (owner decision O10): an in-cluster copy per database instead of a dump; success drops the copies, a
# failure renames them back; an existing copy, too little disk space or a PostgreSQL major change stop it before anything stops.
# shellcheck source=company-server/tests/lib.sh
source "$(dirname "$0")/lib.sh"
tool="$repo/company-server/distill-instance"

fake_release() {
  local version="$1" image="$2" folder="$root/releases/distill-company-$1"
  mkdir -p "$folder"
  cp -R "$repo/company-server/templates" "$repo/company-server/distill-instance" "$folder/"
  printf 'DISTILL_VERSION=%s\nDISTILL_IMAGE=%s\nDISTILL_STT_IMAGE=stt@sha256:%064d\nDISTILL_CADDY_IMAGE=caddy@sha256:%064d\nDISTILL_POSTGRES_IMAGE=postgres:19-bookworm@sha256:%064d\n' \
    "$version" "$image" 1 2 3 > "$folder/images.env"
  pack_release "$version"
  export DISTILL_RELEASE_DIR="$root/releases"
}

pack_release() { ( cd "$root/releases" && tar -czf "distill-company-$1.tar.gz" "distill-company-$1" && sha256sum "distill-company-$1.tar.gz" > "SHA256SUMS-$1" ); }

with_two() {
  new_root
  bash "$tool" create anna anna.distill.test < /dev/null > /dev/null 2>&1
  bash "$tool" create bob bob.distill.test < /dev/null > /dev/null 2>&1
  : > "$STUB_CALLS"
}

line_of() { grep -nF -- "$1" "$STUB_CALLS" | head -n1 | cut -d: -f1; }
last_line_of() { grep -nF -- "$1" "$STUB_CALLS" | tail -n1 | cut -d: -f1; }

test_a_good_update_copies_each_database_while_stopped_and_drops_the_copies() (
  with_two
  fake_release 2027.02.1 "ghcr.io/heribertg/klacks-distill:2027.02.1@sha256:$(printf '%064d' 7)"
  bash "$tool" update 2027.02.1 > /dev/null 2>&1 || assert_eq failed succeeded "update"
  local calls; calls="$(<"$STUB_CALLS")"
  for name in anna bob; do
    assert_contains "$calls" "CREATE DATABASE distill_${name}_preupdate TEMPLATE distill_${name} OWNER distill_${name};" "copy of $name"
    assert_contains "$calls" "REVOKE ALL ON DATABASE distill_${name}_preupdate FROM PUBLIC;" "copy of $name closed for others"
    assert_contains "$calls" "DROP DATABASE distill_${name}_preupdate;" "copy of $name dropped after success"
  done
  (( $(line_of " stop distill-anna distill-bob") < $(line_of "CREATE DATABASE distill_anna_preupdate") )) || assert_eq copied-first stopped-first "order"
  assert_not_contains "$calls" "pg_dump" "no dump at all"
  assert_contains "$(<"$DISTILL_COMPANY_ETC/server.env")" "DISTILL_VERSION=2027.02.1" "version"
  assert_eq "$(readlink -f "$DISTILL_COMPANY_OPT/current")" "$DISTILL_COMPANY_OPT/releases/2027.02.1" "current release"
  assert_contains "$(<"$DISTILL_COMPANY_OPT/instances/anna.yaml")" "Distill__Deployment__TrustedProxyNetwork" "instances rendered again"
  assert_no_plain_dump
)

test_a_failed_update_renames_every_copy_back_and_starts_the_old_digest() (
  with_two
  local before; before="$(readlink -f "$DISTILL_COMPANY_OPT/current")"
  fake_release 2027.02.1 "ghcr.io/heribertg/klacks-distill:broken@sha256:$(printf '%064d' 9)"
  ! STUB_UP_FAILS="broken" bash "$tool" update 2027.02.1 > /dev/null 2>&1 || assert_eq succeeded failed "the update must fail"
  local calls; calls="$(<"$STUB_CALLS")"
  for name in anna bob; do
    assert_contains "$calls" "ALTER DATABASE distill_${name} RENAME TO distill_${name}_failedupdate;" "broken $name renamed aside"
    assert_contains "$calls" "DROP DATABASE distill_${name}_failedupdate WITH (FORCE);" "broken $name dropped after the rename"
    assert_contains "$calls" "ALTER DATABASE distill_${name}_preupdate RENAME TO distill_${name};" "copy of $name renamed back"
    assert_not_contains "$calls" "DROP DATABASE distill_${name}_preupdate;" "the copy of $name is kept, never dropped"
  done
  (( $(line_of "RENAME TO distill_bob") < $(last_line_of " up -d") )) || assert_eq started-first renamed-first "order"
  local env; env="$(<"$DISTILL_COMPANY_ETC/server.env")"
  assert_contains "$env" "DISTILL_VERSION=2027.01.1" "old version back"
  assert_contains "$env" "DISTILL_IMAGE=ghcr.io/heribertg/klacks-distill:2027.01.1@sha256:$(printf '%064d' 0)" "old digest back"
  assert_eq "$(readlink -f "$DISTILL_COMPANY_OPT/current")" "$before" "previous release link back"
  assert_no_plain_dump
)

test_a_release_that_cannot_be_applied_is_rolled_back_too() (
  with_two
  local before; before="$(readlink -f "$DISTILL_COMPANY_OPT/current")"
  fake_release 2027.02.1 "img@sha256:$(printf '%064d' 7)"
  echo "  @@NO_SUCH_VALUE@@" >> "$root/releases/distill-company-2027.02.1/templates/site.caddy"
  pack_release 2027.02.1
  ! bash "$tool" update 2027.02.1 > /dev/null 2>&1 || assert_eq succeeded failed "the update must fail"
  local calls; calls="$(<"$STUB_CALLS")"
  assert_contains "$calls" "ALTER DATABASE distill_anna_preupdate RENAME TO distill_anna;" "copy renamed back"
  (( $(line_of "RENAME TO distill_bob") < $(last_line_of " up -d") )) || assert_eq stopped renamed-and-started "instances started again"
  assert_contains "$(<"$DISTILL_COMPANY_ETC/server.env")" "DISTILL_VERSION=2027.01.1" "old version back"
  assert_eq "$(readlink -f "$DISTILL_COMPANY_OPT/current")" "$before" "previous release link back"
  assert_not_contains "$(<"$DISTILL_COMPANY_ETC/caddy/conf/sites/anna.caddy")" "@@" "old site rendered again"
)

test_an_existing_copy_stops_the_update_before_anything_stops() (
  with_two
  fake_release 2027.02.1 "img@sha256:$(printf '%064d' 7)"
  local out; out="$(STUB_PREUPDATE_EXISTS=bob bash "$tool" update 2027.02.1 2>&1)" && assert_eq succeeded refused "existing copy"
  assert_contains "$out" "distill_bob_preupdate" "the message names the copy"
  assert_contains "$out" "distill-instance drop-preupdate bob" "the message names the way out"
  assert_not_contains "$(<"$STUB_CALLS")" " stop " "nothing stopped"
  assert_not_contains "$(<"$STUB_CALLS")" "CREATE DATABASE" "nothing copied or overwritten"
)

test_too_little_disk_space_stops_the_update_before_anything_stops() (
  with_two
  fake_release 2027.02.1 "img@sha256:$(printf '%064d' 7)"
  local out; out="$(STUB_DB_BYTES=10737418240 STUB_FREE_KB=11534336 bash "$tool" update 2027.02.1 2>&1)" && assert_eq succeeded refused "disk"
  assert_contains "$out" "free" "the message names the space"
  assert_not_contains "$(<"$STUB_CALLS")" " stop " "nothing stopped"
)

test_a_failed_copy_drops_the_copies_made_and_starts_the_instances_again() (
  with_two
  fake_release 2027.02.1 "img@sha256:$(printf '%064d' 7)"
  ! STUB_COPY_FAILS=bob bash "$tool" update 2027.02.1 > /dev/null 2>&1 || assert_eq succeeded failed "copy failure"
  local calls; calls="$(<"$STUB_CALLS")"
  assert_contains "$calls" "DROP DATABASE IF EXISTS distill_anna_preupdate;" "anna's copy removed"
  (( $(last_line_of " up -d") > $(line_of "TEMPLATE distill_bob") )) || assert_eq stopped started "instances started again"
  assert_contains "$(<"$DISTILL_COMPANY_ETC/server.env")" "DISTILL_VERSION=2027.01.1" "release unchanged"
)

test_a_postgres_major_change_is_refused_before_anything_stops() (
  with_two
  printf 'DISTILL_POSTGRES_IMAGE=postgres:19-bookworm@sha256:%064d\n' 3 >> "$DISTILL_COMPANY_ETC/server.env"
  fake_release 2027.02.1 "img@sha256:$(printf '%064d' 7)"
  sed -i 's/postgres:19-bookworm/postgres:20-bookworm/' "$root/releases/distill-company-2027.02.1/images.env"
  pack_release 2027.02.1
  ! bash "$tool" update 2027.02.1 > /dev/null 2>&1 || assert_eq updated refused "major change"
  assert_not_contains "$(<"$STUB_CALLS")" " stop " "nothing stopped"
)

test_a_bundle_that_does_not_match_its_checksum_is_refused() (
  with_two
  fake_release 2027.02.1 "img@sha256:$(printf '%064d' 7)"
  printf '%064d  distill-company-2027.02.1.tar.gz\n' 5 > "$root/releases/SHA256SUMS-2027.02.1"
  ! bash "$tool" update 2027.02.1 > /dev/null 2>&1 || assert_eq updated refused "checksum"
  [[ ! -e "$DISTILL_COMPANY_OPT/releases/2027.02.1" ]] || assert_eq unpacked refused "nothing unpacked"
  assert_not_contains "$(<"$STUB_CALLS")" " stop " "nothing stopped"
)

test_a_rollback_keeps_the_live_database_when_its_copy_is_missing() (
  with_two
  fake_release 2027.02.1 "img:broken@sha256:$(printf '%064d' 9)"
  local out; out="$(STUB_UP_FAILS="broken" STUB_LOSE_COPY=bob bash "$tool" update 2027.02.1 2>&1)" && assert_eq succeeded failed "the update must fail"
  local calls; calls="$(<"$STUB_CALLS")"
  assert_contains "$calls" "ALTER DATABASE distill_anna_preupdate RENAME TO distill_anna;" "anna taken back"
  assert_not_contains "$calls" "RENAME TO distill_bob_failedupdate" "bob's live database untouched"
  assert_contains "$out" "the copy of bob could not be taken back" "the message names bob"
)

test_a_release_with_a_bad_image_value_is_refused_before_anything_stops() (
  with_two
  fake_release 2027.02.1 "img@sha256:$(printf '%064d' 7)|e"
  ! bash "$tool" update 2027.02.1 > /dev/null 2>&1 || assert_eq updated refused "bad image value"
  assert_not_contains "$(<"$STUB_CALLS")" " stop " "nothing stopped"
  assert_contains "$(<"$DISTILL_COMPANY_ETC/server.env")" "DISTILL_VERSION=2027.01.1" "release unchanged"
)

test_a_bundle_with_a_link_is_refused() (
  with_two
  fake_release 2027.02.1 "img@sha256:$(printf '%064d' 7)"
  ln -s /etc/passwd "$root/releases/distill-company-2027.02.1/passwd"
  pack_release 2027.02.1
  ! bash "$tool" update 2027.02.1 > /dev/null 2>&1 || assert_eq updated refused "link in the bundle"
  [[ ! -e "$DISTILL_COMPANY_OPT/releases/2027.02.1" ]] || assert_eq unpacked refused "nothing unpacked"
)

test_drop_preupdate_needs_the_name_and_drops_only_that_copy() (
  with_two
  ! DISTILL_CONFIRM=bob bash "$tool" drop-preupdate anna < /dev/null > /dev/null 2>&1 || assert_eq dropped refused "wrong name"
  DISTILL_CONFIRM=anna bash "$tool" drop-preupdate anna < /dev/null > /dev/null 2>&1
  assert_contains "$(<"$STUB_CALLS")" "DROP DATABASE IF EXISTS distill_anna_preupdate;" "anna's copy"
  assert_not_contains "$(<"$STUB_CALLS")" "distill_bob_preupdate" "bob untouched"
)

test_remove_also_drops_a_leftover_copy_before_the_role() (
  with_two
  DISTILL_CONFIRM=anna bash "$tool" remove anna --discard < /dev/null > /dev/null 2>&1 || assert_eq failed removed "remove"
  assert_contains "$(<"$STUB_CALLS")" "DROP DATABASE IF EXISTS distill_anna_preupdate WITH (FORCE);" "leftover copy dropped"
  (( $(line_of "distill_anna_preupdate WITH (FORCE)") < $(line_of "DROP ROLE IF EXISTS distill_anna;") )) || assert_eq role-first copy-first "order"
)

test_a_good_update_copies_each_database_while_stopped_and_drops_the_copies
test_a_failed_update_renames_every_copy_back_and_starts_the_old_digest
test_a_release_that_cannot_be_applied_is_rolled_back_too
test_an_existing_copy_stops_the_update_before_anything_stops
test_too_little_disk_space_stops_the_update_before_anything_stops
test_a_failed_copy_drops_the_copies_made_and_starts_the_instances_again
test_a_postgres_major_change_is_refused_before_anything_stops
test_a_bundle_that_does_not_match_its_checksum_is_refused
test_drop_preupdate_needs_the_name_and_drops_only_that_copy
test_remove_also_drops_a_leftover_copy_before_the_role
test_a_rollback_keeps_the_live_database_when_its_copy_is_missing
test_a_release_with_a_bad_image_value_is_refused_before_anything_stops
test_a_bundle_with_a_link_is_refused
finish
