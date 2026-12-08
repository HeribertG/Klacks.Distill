#!/usr/bin/env bash
# Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only
# list, reset-owner, set-ai-key, lock-ai and allow of distill-instance, against the docker stub.
# shellcheck source=company-server/tests/lib.sh
source "$(dirname "$0")/lib.sh"
tool="$repo/company-server/distill-instance"

with_two() { new_root; bash "$tool" create anna anna.distill.test < /dev/null > /dev/null 2>&1; bash "$tool" create bob bob.distill.test < /dev/null > /dev/null 2>&1; : > "$STUB_CALLS"; }

test_set_ai_key_all_reaches_every_instance_with_stdin_only() (
  with_two
  printf 'sk-new\n' | bash "$tool" set-ai-key openai --all > /dev/null 2>&1
  local calls; calls="$(<"$STUB_CALLS")"
  assert_contains "$calls" "exec -T distill-anna dotnet /app/Klacks.Distill.Api.dll --set-ai-key openai" "anna"
  assert_contains "$calls" "exec -T distill-bob dotnet /app/Klacks.Distill.Api.dll --set-ai-key openai" "bob"
  assert_not_contains "$calls" "sk-new" "never an argument"
)

test_lock_ai_off_renders_false_and_restarts_only_that_instance() (
  with_two
  bash "$tool" lock-ai anna off > /dev/null 2>&1
  assert_contains "$(<"$DISTILL_COMPANY_OPT/instances/anna.yaml")" 'ProviderSettingsLocked: "false"' "anna unlocked"
  assert_contains "$(<"$DISTILL_COMPANY_OPT/instances/bob.yaml")" 'ProviderSettingsLocked: "true"' "bob stays locked"
  assert_contains "$(<"$STUB_CALLS")" "up -d distill-anna" "only anna recreated"
)

test_reset_owner_accepts_only_the_native_switches() (
  with_two
  ! bash "$tool" reset-owner anna --force > /dev/null 2>&1 || assert_eq accepted refused "unknown switch"
  bash "$tool" reset-owner anna --confirm --clear-recipient > /dev/null 2>&1
  assert_contains "$(<"$STUB_CALLS")" "exec -T distill-anna dotnet /app/Klacks.Distill.Api.dll --reset-owner --confirm --clear-recipient" "reset"
  assert_contains "$(<"$STUB_CALLS")" "restart distill-anna" "restart after the reset"
)

test_allow_writes_the_matcher_and_refuses_garbage() (
  with_two
  bash "$tool" allow 203.0.113.0/24 2001:db8::/48 > /dev/null 2>&1
  assert_eq "$(tail -n1 "$DISTILL_COMPANY_ETC/caddy/conf/allowlist.caddy")" "@allowed remote_ip 203.0.113.0/24 2001:db8::/48" "allowlist"
  ! bash "$tool" allow 'x;import /etc/passwd' > /dev/null 2>&1 || assert_eq accepted refused "garbage"
  bash "$tool" allow --nobody > /dev/null 2>&1
  assert_eq "$(tail -n1 "$DISTILL_COMPANY_ETC/caddy/conf/allowlist.caddy")" "@allowed not remote_ip 0.0.0.0/0 ::/0" "closed"
)

test_set_ai_key_passes_the_expected_endpoint_right_after_the_provider() (
  with_two
  printf 'sk-new\n' | bash "$tool" set-ai-key company-llm --endpoint https://llm.firma.ch/v1 bob > /dev/null 2>&1
  local calls; calls="$(<"$STUB_CALLS")"
  assert_contains "$calls" "exec -T distill-bob dotnet /app/Klacks.Distill.Api.dll --set-ai-key company-llm --endpoint https://llm.firma.ch/v1" "endpoint after the provider"
  assert_not_contains "$calls" "distill-anna dotnet" "only the named instance"
  assert_not_contains "$calls" "--endpoint=" "never the = form"
  assert_not_contains "$calls" "sk-new" "never an argument"
)

test_set_ai_key_refuses_a_bad_endpoint_an_unknown_instance_and_an_empty_key() (
  with_two
  ! printf 'sk-new\n' | bash "$tool" set-ai-key openai --endpoint 'not a url' anna > /dev/null 2>&1 || assert_eq accepted refused "bad endpoint"
  ! printf 'sk-new\n' | bash "$tool" set-ai-key openai --endpoint > /dev/null 2>&1 || assert_eq accepted refused "endpoint without value"
  ! printf 'sk-new\n' | bash "$tool" set-ai-key openai carl > /dev/null 2>&1 || assert_eq accepted refused "unknown instance"
  ! bash "$tool" set-ai-key openai anna < /dev/null > /dev/null 2>&1 || assert_eq accepted refused "empty key"
  assert_not_contains "$(<"$STUB_CALLS")" "--set-ai-key" "nothing reached a container"
)

test_set_ai_key_all_reaches_every_instance_with_stdin_only
test_set_ai_key_passes_the_expected_endpoint_right_after_the_provider
test_set_ai_key_refuses_a_bad_endpoint_an_unknown_instance_and_an_empty_key
test_lock_ai_off_renders_false_and_restarts_only_that_instance
test_reset_owner_accepts_only_the_native_switches
test_allow_writes_the_matcher_and_refuses_garbage
finish
