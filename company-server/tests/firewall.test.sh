#!/usr/bin/env bash
# Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only
# The egress rules of distill-instance (iptables stub): every instance network is kept away from the cloud metadata address, from
# the host itself and from every other instance; the company LAN stays reachable unless DISTILL_EGRESS_BLOCK_PRIVATE=1.
# shellcheck source=company-server/tests/lib.sh
source "$(dirname "$0")/lib.sh"
tool="$repo/company-server/distill-instance"

rules() { grep '^iptables ' "$STUB_CALLS"; }

test_create_applies_the_rules_of_every_instance() (
  new_root
  bash "$tool" create anna anna.distill.test < /dev/null > /dev/null 2>&1
  bash "$tool" create bob bob.distill.test < /dev/null > /dev/null 2>&1
  local calls; calls="$(rules)"
  assert_contains "$calls" "iptables -w -F DISTILL-distill-F" "chain rebuilt"
  assert_contains "$calls" "iptables -w -A DISTILL-distill-F -m conntrack --ctstate ESTABLISHED,RELATED -j RETURN" "answers pass"
  assert_contains "$calls" "iptables -w -A DISTILL-distill-F -s 10.213.0.0/16 -d 169.254.0.0/16 -j DROP" "no cloud metadata"
  assert_contains "$calls" "iptables -w -A DISTILL-distill-F -s 10.213.0.0/26 -d 10.213.0.0/26 -j RETURN" "anna keeps her own networks"
  assert_contains "$calls" "iptables -w -A DISTILL-distill-F -s 10.213.0.0/26 -d 10.213.0.0/16 -j DROP" "anna never reaches bob"
  assert_contains "$calls" "iptables -w -A DISTILL-distill-F -s 10.213.0.64/26 -d 10.213.0.0/16 -j DROP" "bob never reaches anna"
  assert_contains "$calls" "iptables -w -I DOCKER-USER 1 -j DISTILL-distill-F" "hooked into DOCKER-USER"
  assert_contains "$calls" "iptables -w -A DISTILL-distill-I -s 10.213.0.0/16 -j DROP" "no instance reaches the host"
  assert_contains "$calls" "iptables -w -I INPUT 1 -j DISTILL-distill-I" "hooked into INPUT"
  assert_not_contains "$calls" "-d 192.168.0.0/16" "the company LAN stays reachable"
)

test_the_private_ranges_can_be_blocked() (
  new_root
  echo "DISTILL_EGRESS_BLOCK_PRIVATE=1" >> "$DISTILL_COMPANY_ETC/server.env"
  bash "$tool" create anna anna.distill.test < /dev/null > /dev/null 2>&1
  local calls range; calls="$(rules)"
  for range in 10.0.0.0/8 172.16.0.0/12 192.168.0.0/16 100.64.0.0/10; do
    assert_contains "$calls" "iptables -w -A DISTILL-distill-F -s 10.213.0.0/16 -d $range -j DROP" "blocked $range"
  done
  (( $(grep -nF -- "-d 10.213.0.0/26 -j RETURN" "$STUB_CALLS" | cut -d: -f1) < $(grep -nF -- "-d 10.0.0.0/8 -j DROP" "$STUB_CALLS" | cut -d: -f1) )) \
    || assert_eq blocked-first own-first "an instance keeps its own networks"
)

test_a_hook_that_exists_is_not_added_twice() (
  new_root
  STUB_IPTABLES_HOOKED=1 bash "$tool" create anna anna.distill.test < /dev/null > /dev/null 2>&1
  assert_not_contains "$(rules)" "-I DOCKER-USER" "no second hook"
)

test_firewall_remove_takes_every_rule_away() (
  new_root
  STUB_IPTABLES_HOOKED=1 bash "$tool" firewall --remove > /dev/null 2>&1 || assert_eq failed removed "remove"
  local calls; calls="$(rules)"
  assert_contains "$calls" "iptables -w -D DOCKER-USER -j DISTILL-distill-F" "hook gone"
  assert_contains "$calls" "iptables -w -X DISTILL-distill-F" "chain gone"
  assert_contains "$calls" "iptables -w -D INPUT -j DISTILL-distill-I" "input hook gone"
  assert_contains "$calls" "iptables -w -X DISTILL-distill-I" "input chain gone"
)

test_remove_takes_the_rules_of_the_instance_away() (
  new_root
  bash "$tool" create anna anna.distill.test < /dev/null > /dev/null 2>&1
  : > "$STUB_CALLS"
  DISTILL_CONFIRM=anna bash "$tool" remove anna --discard < /dev/null > /dev/null 2>&1
  assert_contains "$(rules)" "iptables -w -F DISTILL-distill-F" "rebuilt"
  assert_not_contains "$(rules)" "-s 10.213.0.0/26" "anna's rules gone"
)

test_firewall_waits_for_a_running_backup() (
  new_root
  bash "$tool" create anna anna.distill.test < /dev/null > /dev/null 2>&1
  : > "$STUB_CALLS"
  flock "$DISTILL_COMPANY_ETC/distill-instance.lock" sleep 2 &
  local holder=$! started out
  sleep 0.5
  started=$SECONDS
  out="$(bash "$tool" firewall 2>&1)" || assert_eq refused waited "firewall while a backup runs"
  (( SECONDS - started >= 1 )) || assert_eq instant waited "firewall waited for the lock"
  assert_contains "$out" "Waiting up to 3600 seconds for another distill-instance command" "says that it waits"
  wait "$holder"
  assert_contains "$(rules)" "iptables -w -A DISTILL-distill-F -s 10.213.0.0/26 -d 10.213.0.0/16 -j DROP" "rules applied after the wait"
)

test_the_units_start_the_firewall_before_the_backup_and_let_it_wait() (
  local units="$repo/company-server/systemd"
  grep -qxE 'After=.*distill-company-firewall\.service.*' "$units/distill-company-backup.service" \
    || assert_eq unordered ordered "the backup starts after the firewall"
  grep -qx 'TimeoutStartSec=65min' "$units/distill-company-firewall.service" \
    || assert_eq unbounded 65min "the start of the firewall is bounded just above the lock wait of one hour"
  grep -qx 'Restart=on-failure' "$units/distill-company-firewall.service" \
    || assert_eq "no retry" retried "a failed firewall start is tried again"
)

test_create_applies_the_rules_of_every_instance
test_the_private_ranges_can_be_blocked
test_a_hook_that_exists_is_not_added_twice
test_firewall_remove_takes_every_rule_away
test_remove_takes_the_rules_of_the_instance_away
test_firewall_waits_for_a_running_backup
test_the_units_start_the_firewall_before_the_backup_and_let_it_wait
finish
