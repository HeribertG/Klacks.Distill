#!/usr/bin/env bash
# Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only
# Hardening of distill-instance from the security review of create/allow: reserved names, the allowlist always excludes the
# server's own networks, /0 only by --everyone, one mutating command at a time, a failed create leaves nothing behind, the speech
# key file lists only instances with a key, PostgreSQL learns a new pg_hba line before the instance starts.
# shellcheck source=company-server/tests/lib.sh
source "$(dirname "$0")/lib.sh"
tool="$repo/company-server/distill-instance"

line_of() { grep -nF -- "$1" "$STUB_CALLS" | head -n1 | cut -d: -f1; }

test_reserved_names_are_refused() (
  new_root
  local name
  for name in stt caddy postgres models; do
    ! bash "$tool" create "$name" "$name.distill.test" < /dev/null > /dev/null 2>&1 || assert_eq created refused "reserved $name"
  done
  [[ -z "$(ls "$DISTILL_COMPANY_ETC/instances")" ]] || assert_eq written nothing "no instance folder"
)

test_allow_always_excludes_the_own_networks() (
  new_root
  bash "$tool" allow 203.0.113.0/24 > /dev/null 2>&1 || assert_eq refused accepted "allow"
  local list; list="$(<"$DISTILL_COMPANY_ETC/caddy/conf/allowlist.caddy")"
  assert_contains "$list" "remote_ip 203.0.113.0/24" "allowed range"
  assert_contains "$list" "not remote_ip 10.213.0.0/16 172.30.0.0/16" "instance base and Caddy's edge network excluded"
  bash "$tool" allow --everyone > /dev/null 2>&1 || assert_eq refused accepted "everyone"
  list="$(<"$DISTILL_COMPANY_ETC/caddy/conf/allowlist.caddy")"
  assert_contains "$list" "remote_ip 0.0.0.0/0 ::/0" "everyone"
  assert_contains "$list" "not remote_ip 10.213.0.0/16 172.30.0.0/16" "own networks excluded for everyone too"
)

test_allow_refuses_ranges_of_the_own_networks_zero_prefixes_and_extra_arguments() (
  new_root
  local entry
  for entry in 10.213.5.0/24 10.0.0.0/8 172.30.1.0/24 0.0.0.0/0 ::/0; do
    ! bash "$tool" allow "$entry" > /dev/null 2>&1 || assert_eq accepted refused "$entry"
  done
  ! bash "$tool" allow --nobody 203.0.113.0/24 > /dev/null 2>&1 || assert_eq accepted refused "--nobody with more"
  ! bash "$tool" allow --everyone 203.0.113.0/24 > /dev/null 2>&1 || assert_eq accepted refused "--everyone with more"
  ! bash "$tool" allow 203.0.113.0/24 --everyone > /dev/null 2>&1 || assert_eq accepted refused "--everyone after a range"
  bash "$tool" allow 10.214.0.0/16 192.168.1.0/24 > /dev/null 2>&1 || assert_eq refused accepted "a neighbouring range"
)

test_a_mutating_command_waits_for_no_one_and_refuses_while_another_runs() (
  new_root
  bash "$tool" create anna anna.distill.test < /dev/null > /dev/null 2>&1
  flock "$DISTILL_COMPANY_ETC/distill-instance.lock" sleep 3 &
  local holder=$! out
  sleep 0.5
  out="$(bash "$tool" lock-ai anna off 2>&1)" && assert_eq ran refused "second command"
  assert_contains "$out" "Another distill-instance command runs" "message"
  bash "$tool" list > /dev/null 2>&1 || assert_eq refused ran "list reads without the lock"
  wait "$holder"
)

test_a_failed_create_removes_everything_it_made() (
  new_root
  bash "$tool" create bob bob.distill.test < /dev/null > /dev/null 2>&1
  : > "$STUB_CALLS"
  ! STUB_UP_FAILS=DISTILL_VERSION bash "$tool" create anna anna.distill.test < /dev/null > /dev/null 2>&1 || assert_eq created failed "up failed"
  local calls; calls="$(<"$STUB_CALLS")"
  [[ ! -e "$DISTILL_COMPANY_ETC/instances/anna" ]] || assert_eq kept removed "instance folder"
  [[ ! -e "$DISTILL_COMPANY_OPT/instances/anna.yaml" ]] || assert_eq kept removed "compose file"
  [[ ! -e "$DISTILL_COMPANY_ETC/caddy/conf/sites/anna.caddy" ]] || assert_eq kept removed "site"
  assert_not_contains "$(<"$DISTILL_COMPANY_ETC/postgres/hba/pg_hba.conf")" "distill_anna" "hba line"
  assert_not_contains "$(<"$DISTILL_COMPANY_ETC/stt/clients/client-keys")" "anna " "speech key"
  assert_contains "$(<"$DISTILL_COMPANY_ETC/stt/clients/client-keys")" "bob " "bob's speech key kept"
  assert_contains "$calls" "DROP DATABASE IF EXISTS distill_anna WITH (FORCE);" "database dropped"
  assert_contains "$calls" "DROP ROLE IF EXISTS distill_anna;" "role dropped"
  assert_not_contains "$calls" "distill_bob WITH" "bob untouched"
  bash "$tool" create anna anna.distill.test < /dev/null > /dev/null 2>&1 || assert_eq failed created "a new attempt works"
)

test_an_unhealthy_new_instance_is_removed_again() (
  new_root
  ! STUB_WGET_FAILS=1 bash "$tool" create anna anna.distill.test < /dev/null > /dev/null 2>&1 || assert_eq created failed "not healthy"
  [[ ! -e "$DISTILL_COMPANY_ETC/instances/anna" ]] || assert_eq kept removed "instance folder"
  assert_contains "$(<"$STUB_CALLS")" "logs --tail" "its log is shown before it goes"
)

test_the_speech_key_file_skips_an_instance_without_a_key() (
  new_root
  mkdir -p "$DISTILL_COMPANY_ETC/instances/anna/secrets"
  printf 'INDEX=0\nHOST=anna.distill.test\nLOCKED=true\n' > "$DISTILL_COMPANY_ETC/instances/anna/instance.env"
  # shellcheck source=company-server/distill-instance
  source "$tool"
  render_stt_keys
  assert_not_contains "$(<"$DISTILL_COMPANY_ETC/stt/clients/client-keys")" "anna" "no line without a key"
)

test_postgres_learns_the_new_line_before_the_instance_starts() (
  new_root
  bash "$tool" create anna anna.distill.test < /dev/null > /dev/null 2>&1
  (( $(line_of "pg_reload_conf") < $(line_of " up -d --remove-orphans") )) || assert_eq started-first reloaded-first "order"
)

test_every_container_has_a_process_limit() (
  new_root
  bash "$tool" create anna anna.distill.test < /dev/null > /dev/null 2>&1
  assert_eq "$(grep -c '^    pids_limit: ' "$repo/company-server/templates/compose.base.yaml")" "3" "caddy, postgres, speech"
  assert_contains "$(<"$DISTILL_COMPANY_OPT/instances/anna.yaml")" "    pids_limit: " "the instance API"
)

test_reserved_names_are_refused
test_every_container_has_a_process_limit
test_allow_always_excludes_the_own_networks
test_allow_refuses_ranges_of_the_own_networks_zero_prefixes_and_extra_arguments
test_a_mutating_command_waits_for_no_one_and_refuses_while_another_runs
test_a_failed_create_removes_everything_it_made
test_an_unhealthy_new_instance_is_removed_again
test_the_speech_key_file_skips_an_instance_without_a_key
test_postgres_learns_the_new_line_before_the_instance_starts
finish
