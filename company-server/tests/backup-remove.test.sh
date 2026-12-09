#!/usr/bin/env bash
# Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only
# backup and remove of distill-instance, against the docker and age stubs.
# shellcheck source=company-server/tests/lib.sh
source "$(dirname "$0")/lib.sh"
tool="$repo/company-server/distill-instance"

test_backup_writes_an_encrypted_dump_and_key_ring_per_instance() (
  new_root
  bash "$tool" create anna anna.distill.test < /dev/null > /dev/null 2>&1
  bash "$tool" backup anna manual > /dev/null 2>&1
  ls "$DISTILL_COMPANY_BACKUPS"/anna-manual-*.dump.age > /dev/null 2>&1 || assert_eq none present "dump"
  ls "$DISTILL_COMPANY_BACKUPS"/anna-manual-*.keyring.tar.age > /dev/null 2>&1 || assert_eq none present "key ring"
  assert_contains "$(<"$STUB_CALLS")" "age --encrypt --recipients-file $DISTILL_COMPANY_ETC/backup-recipient.txt" "public key only"
  assert_contains "$(<"$STUB_CALLS")" "pg_dump --format=custom --no-owner --no-privileges --dbname=distill_anna" "own database"
  assert_contains "$(<"$STUB_CALLS")" "-v $DISTILL_COMPANY_ETC/instances/anna/keyring:/backup/certificate:ro" "key ring certificate in the backup"
  assert_contains "$(<"$STUB_CALLS")" "Security__KeyRingCertificatePassword:/backup/certificate-password:ro" "its password in the backup"
  assert_not_contains "$(<"$STUB_CALLS")" "ConnectionStrings__Default:/backup" "no other secret in the backup"
  assert_contains "$(<"$STUB_CALLS")" "run --rm --pull never --network none --read-only --cap-drop ALL" "locked-down tar container"
  assert_no_plain_dump
)

test_remove_needs_the_name_backs_up_then_deletes_everything_of_the_instance() (
  new_root
  bash "$tool" create anna anna.distill.test < /dev/null > /dev/null 2>&1
  bash "$tool" create bob bob.distill.test < /dev/null > /dev/null 2>&1
  ! DISTILL_CONFIRM=bob bash "$tool" remove anna < /dev/null > /dev/null 2>&1 || assert_eq removed refused "wrong confirmation"
  DISTILL_CONFIRM=anna bash "$tool" remove anna < /dev/null > /dev/null 2>&1
  [[ ! -e "$DISTILL_COMPANY_ETC/instances/anna" ]] || assert_eq present gone "secrets of anna"
  [[ ! -e "$DISTILL_COMPANY_OPT/instances/anna.yaml" ]] || assert_eq present gone "compose file"
  [[ ! -e "$DISTILL_COMPANY_ETC/caddy/conf/sites/anna.caddy" ]] || assert_eq present gone "site"
  assert_not_contains "$(<"$DISTILL_COMPANY_ETC/stt/clients/client-keys")" "anna " "speech key revoked"
  assert_not_contains "$(<"$DISTILL_COMPANY_ETC/postgres/hba/pg_hba.conf")" "distill_anna" "hba line gone"
  assert_contains "$(<"$STUB_CALLS")" "DROP DATABASE IF EXISTS distill_anna WITH (FORCE);" "database dropped"
  assert_contains "$(<"$STUB_CALLS")" "volume rm distill_data_anna" "volume removed"
  assert_contains "$(<"$STUB_CALLS")" " rm -f -v distill-anna" "container removed with its anonymous volumes"
  ls "$DISTILL_COMPANY_BACKUPS"/anna-pre-remove-*.dump.age > /dev/null 2>&1 || assert_eq none present "backup before removal"
  [[ -e "$DISTILL_COMPANY_ETC/instances/bob" ]] || assert_eq gone present "bob untouched"
)

test_a_failed_dump_stops_remove_before_anything_is_deleted() (
  new_root
  bash "$tool" create anna anna.distill.test < /dev/null > /dev/null 2>&1
  : > "$STUB_CALLS"
  ! STUB_DUMP_FAILS=1 DISTILL_CONFIRM=anna bash "$tool" remove anna < /dev/null > /dev/null 2>&1 || assert_eq removed refused "dump failed"
  assert_not_contains "$(<"$STUB_CALLS")" "DROP DATABASE" "database kept"
  (( $(grep -n " stop distill-anna" "$STUB_CALLS" | head -n1 | cut -d: -f1) < $(grep -n "pg_dump" "$STUB_CALLS" | head -n1 | cut -d: -f1) )) \
    || assert_eq dumped-first stopped-first "stopped before the backup"
  assert_contains "$(tail -n1 "$STUB_CALLS")" "up -d distill-anna" "started again after the failed backup"
  [[ -e "$DISTILL_COMPANY_ETC/instances/anna" ]] || assert_eq gone present "secrets of anna kept"
  [[ -z "$(ls "$DISTILL_COMPANY_BACKUPS"/*.age 2>/dev/null)" ]] || assert_eq written none "no backup claimed"
)

test_a_failed_key_ring_copy_stops_remove_before_anything_is_deleted() (
  new_root
  bash "$tool" create anna anna.distill.test < /dev/null > /dev/null 2>&1
  : > "$STUB_CALLS"
  ! STUB_TAR_FAILS=1 DISTILL_CONFIRM=anna bash "$tool" remove anna < /dev/null > /dev/null 2>&1 || assert_eq removed refused "tar failed"
  assert_not_contains "$(<"$STUB_CALLS")" "DROP DATABASE" "database kept"
  [[ -e "$DISTILL_COMPANY_ETC/instances/anna" ]] || assert_eq gone present "secrets of anna kept"
)

test_backup_all_fails_when_one_instance_fails_and_still_backs_up_the_others() (
  new_root
  bash "$tool" create anna anna.distill.test < /dev/null > /dev/null 2>&1
  bash "$tool" create bob bob.distill.test < /dev/null > /dev/null 2>&1
  local out; out="$(STUB_DUMP_FAILS=anna bash "$tool" backup --all nightly 2>&1)" && assert_eq succeeded failed "one dump failed"
  assert_contains "$out" "anna" "the message names the failed instance"
  ls "$DISTILL_COMPANY_BACKUPS"/bob-nightly-*.dump.age > /dev/null 2>&1 || assert_eq none present "bob backed up"
  [[ -z "$(ls "$DISTILL_COMPANY_BACKUPS"/anna-* 2>/dev/null)" ]] || assert_eq written none "no backup of anna claimed"
)

test_backup_refuses_an_unknown_kind_and_a_missing_public_key() (
  new_root
  bash "$tool" create anna anna.distill.test < /dev/null > /dev/null 2>&1
  ! bash "$tool" backup anna weekly > /dev/null 2>&1 || assert_eq accepted refused "unknown kind"
  rm -f "$DISTILL_COMPANY_ETC/backup-recipient.txt"
  ! bash "$tool" backup anna manual > /dev/null 2>&1 || assert_eq accepted refused "no public key"
)

test_retention_removes_only_old_nightly_backups_and_none_after_a_failure() (
  new_root
  bash "$tool" create anna anna.distill.test < /dev/null > /dev/null 2>&1
  local old
  for old in anna-nightly-20200101T000000Z.dump.age anna-manual-20200101T000000Z.dump.age anna-pre-remove-20200101T000000Z.dump.age; do
    touch -d '30 days ago' "$DISTILL_COMPANY_BACKUPS/$old"
  done
  ! STUB_DUMP_FAILS=1 bash "$tool" backup --all nightly > /dev/null 2>&1 || assert_eq succeeded failed "failed run"
  [[ -e "$DISTILL_COMPANY_BACKUPS/anna-nightly-20200101T000000Z.dump.age" ]] || assert_eq pruned kept "nothing pruned after a failure"
  bash "$tool" backup --all nightly > /dev/null 2>&1
  [[ ! -e "$DISTILL_COMPANY_BACKUPS/anna-nightly-20200101T000000Z.dump.age" ]] || assert_eq kept pruned "old nightly pruned"
  [[ -e "$DISTILL_COMPANY_BACKUPS/anna-manual-20200101T000000Z.dump.age" ]] || assert_eq pruned kept "manual kept"
  [[ -e "$DISTILL_COMPANY_BACKUPS/anna-pre-remove-20200101T000000Z.dump.age" ]] || assert_eq pruned kept "pre-remove kept"
)

test_remove_refuses_while_a_preupdate_copy_exists_unless_discarded() (
  new_root
  bash "$tool" create anna anna.distill.test < /dev/null > /dev/null 2>&1
  local out; out="$(STUB_PREUPDATE_EXISTS=anna DISTILL_CONFIRM=anna bash "$tool" remove anna < /dev/null 2>&1)" && assert_eq removed refused "copy exists"
  assert_contains "$out" "distill_anna_preupdate" "the message names the copy"
  [[ -e "$DISTILL_COMPANY_ETC/instances/anna" ]] || assert_eq gone present "anna kept"
)

test_backup_writes_an_encrypted_dump_and_key_ring_per_instance
test_retention_removes_only_old_nightly_backups_and_none_after_a_failure
test_remove_refuses_while_a_preupdate_copy_exists_unless_discarded
test_remove_needs_the_name_backs_up_then_deletes_everything_of_the_instance
test_a_failed_dump_stops_remove_before_anything_is_deleted
test_a_failed_key_ring_copy_stops_remove_before_anything_is_deleted
test_backup_all_fails_when_one_instance_fails_and_still_backs_up_the_others
test_backup_refuses_an_unknown_kind_and_a_missing_public_key
finish
