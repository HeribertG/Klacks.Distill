#!/usr/bin/env bash
# Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only
# create and setup-link of distill-instance, against the docker stub.
# shellcheck source=company-server/tests/lib.sh
source "$(dirname "$0")/lib.sh"
tool="$repo/company-server/distill-instance"

test_create_writes_sealed_secrets_its_own_role_and_shows_the_link() (
  new_root
  local out; out="$(bash "$tool" create anna anna.distill.test < /dev/null 2>&1)"
  local dir="$DISTILL_COMPANY_ETC/instances/anna" calls; calls="$(<"$STUB_CALLS")"
  for secret in ConnectionStrings__Default Security__KeyRingCertificatePassword Distill__Speech__ApiKey; do
    assert_file_mode "$dir/secrets/$secret" 400
    assert_not_contains "$out" "$(<"$dir/secrets/$secret")" "no secret on screen ($secret)"
    assert_not_contains "$calls" "$(<"$dir/secrets/$secret")" "no secret as an argument ($secret)"
  done
  local db_password arguments
  db_password="$(sed -n 's/.*;Password=//p' "$dir/secrets/ConnectionStrings__Default")"
  arguments="$(grep '^docker ' "$STUB_CALLS")"
  assert_eq "${#db_password}" "64" "database password found"
  assert_not_contains "$arguments" "$db_password" "database password never an argument"
  assert_not_contains "$out" "$db_password" "database password never on screen"
  assert_contains "$calls" "PASSWORD '$db_password'" "database password only on the stdin of psql"
  assert_file_mode "$dir/keyring/keyring-certificate.pfx" 400
  assert_contains "$calls" "CREATE ROLE distill_anna LOGIN NOSUPERUSER NOCREATEDB NOCREATEROLE NOREPLICATION NOBYPASSRLS NOINHERIT PASSWORD" "own role"
  assert_contains "$calls" "CREATE DATABASE distill_anna OWNER distill_anna" "own database"
  assert_contains "$calls" "REVOKE ALL ON DATABASE distill_anna FROM PUBLIC;" "no connect for others"
  local hba; hba="$(<"$DISTILL_COMPANY_ETC/postgres/hba/pg_hba.conf")"
  assert_contains "$hba" "host distill_anna distill_anna 10.213.0.16/28 scram-sha-256" "role bound to its subnet"
  assert_contains "$hba" "host all all 0.0.0.0/0 reject" "everything else refused"
  local expected; expected="$(sha256sum < "$dir/secrets/Distill__Speech__ApiKey" | cut -d' ' -f1)"
  assert_contains "$(<"$DISTILL_COMPANY_ETC/stt/clients/client-keys")" "anna $expected" "stt knows the hash only"
  assert_contains "$out" "https://anna.distill.test/setup#code=ABCD-EFGH-JKLM-NPQR" "setup link"
)

test_a_second_instance_gets_the_next_slot() (
  new_root
  bash "$tool" create anna anna.distill.test < /dev/null > /dev/null 2>&1
  bash "$tool" create bob bob.distill.test < /dev/null > /dev/null 2>&1
  assert_contains "$(<"$DISTILL_COMPANY_OPT/instances/bob.yaml")" "subnet: 10.213.0.64/28" "bob's proxy subnet"
  assert_contains "$(<"$DISTILL_COMPANY_ETC/postgres/hba/pg_hba.conf")" "host distill_bob distill_bob 10.213.0.80/28" "bob's db line"
)

test_create_refuses_a_taken_name_or_host() (
  new_root
  bash "$tool" create anna anna.distill.test < /dev/null > /dev/null 2>&1
  ! bash "$tool" create anna x.distill.test < /dev/null > /dev/null 2>&1 || assert_eq created refused "same name"
  ! bash "$tool" create bob anna.distill.test < /dev/null > /dev/null 2>&1 || assert_eq created refused "same host"
)

test_the_ai_key_comes_from_stdin_and_goes_only_to_the_container_stdin() (
  new_root
  local out; out="$(printf 'sk-company-1\n' | bash "$tool" create anna anna.distill.test --ai-provider openai 2>&1)"
  local calls; calls="$(<"$STUB_CALLS")"
  assert_contains "$calls" "exec -T distill-anna dotnet /app/Klacks.Distill.Api.dll --set-ai-key openai" "command"
  assert_not_contains "$calls" "sk-company-1" "never an argument"
  assert_not_contains "$out" "sk-company-1" "never printed"
)

test_create_refuses_an_ai_provider_switch_without_a_value() (
  new_root
  local out; out="$(bash "$tool" create anna anna.distill.test --ai-provider < /dev/null 2>&1)" && assert_eq created refused "missing provider id"
  assert_contains "$out" "--ai-provider needs a provider id." "message"
  [[ ! -e "$DISTILL_COMPANY_ETC/instances/anna" ]] || assert_eq written untouched "nothing written"
)

test_create_writes_sealed_secrets_its_own_role_and_shows_the_link
test_create_refuses_an_ai_provider_switch_without_a_value
test_a_second_instance_gets_the_next_slot
test_create_refuses_a_taken_name_or_host
test_the_ai_key_comes_from_stdin_and_goes_only_to_the_container_stdin
finish
