#!/usr/bin/env bash
# Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only
# The egress rules of distill-instance (iptables stub): every instance network is kept away from the cloud metadata address, from
# the host itself and from every other instance; the company LAN stays reachable unless DISTILL_EGRESS_BLOCK_PRIVATE=1. Every write of
# the rules takes the firewall lock, never the tool lock, so the rules never wait for a backup or an update. A lock holder notes
# "released <who>" in the call log when it lets go, so a test sees the order of the writes without measuring time.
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

wait_for() {
  local _
  for _ in $(seq 300); do eval "$1" && return 0; sleep 0.1; done
  return 1
}

# hold_lock <lock file> <who>: a background holder takes the lock and keeps it until release_lock; it notes "released <who>" in the
# call log when it lets go. Returns once the lock is held (no sleeping on a guess), the holder's pid is in $holder.
hold_lock() {
  local ready="$root/$2.ready"
  flock "$1" bash -c 'touch "$1"; for _ in $(seq 600); do [[ -e "$2" ]] && break; sleep 0.1; done; echo "released $3" >> "$STUB_CALLS"' \
    _ "$ready" "$root/$2.release" "$2" &
  holder=$!
  wait_for "[[ -e '$ready' ]]" || assert_eq "not held" held "lock of $2"
}
release_lock() { touch "$root/$1.release"; wait "$holder"; }
first_line_of() { grep -nF -- "$1" "$STUB_CALLS" | head -n1 | cut -d: -f1; }
after_release() { local released written; released="$(first_line_of "released $1")"; written="$(first_line_of "$2")"; [[ -n "$released" && -n "$written" ]] && (( released < written )); }

# run_waiting <who> <command...>: runs the command in the background and returns once it says that it waits for a lock.
run_waiting() {
  local who="$1"; shift
  "$@" > "$root/$who.out" 2>&1 < /dev/null &
  waiter=$!
  wait_for "grep -q 'Waiting up to' '$root/$who.out'" || assert_eq "did not wait" waited "$who"
}

test_firewall_never_waits_for_the_tool_lock() (
  new_root
  bash "$tool" create anna anna.distill.test < /dev/null > /dev/null 2>&1
  : > "$STUB_CALLS"
  hold_lock "$DISTILL_COMPANY_ETC/distill-instance.lock" backup
  local out
  out="$(timeout 60 bash "$tool" firewall 2>&1)" || assert_eq refused applied "firewall while a backup holds the tool lock"
  assert_not_contains "$out" "Waiting" "no wait"
  assert_contains "$(rules)" "iptables -w -A DISTILL-distill-F -s 10.213.0.0/26 -d 10.213.0.0/16 -j DROP" "rules applied"
  release_lock backup
  ! after_release backup "iptables -w -F DISTILL-distill-F" || assert_eq waited "applied while the tool lock was held" "the firewall did not wait"
)

test_firewall_waits_for_another_firewall_change() (
  new_root
  bash "$tool" create anna anna.distill.test < /dev/null > /dev/null 2>&1
  : > "$STUB_CALLS"
  hold_lock "$DISTILL_COMPANY_ETC/distill-firewall.lock" firewall
  run_waiting apply bash "$tool" firewall
  release_lock firewall
  wait "$waiter" || assert_eq refused applied "firewall after the other change"
  assert_contains "$(<"$root/apply.out")" "Waiting up to 300 seconds for another change of the egress rules" "says that it waits"
  after_release firewall "iptables -w -F DISTILL-distill-F" || assert_eq interleaved serialised "the second apply ran after the first"
)

test_create_and_remove_change_the_rules_under_the_firewall_lock() (
  new_root
  hold_lock "$DISTILL_COMPANY_ETC/distill-firewall.lock" create
  run_waiting create bash "$tool" create anna anna.distill.test
  release_lock create
  wait "$waiter" || assert_eq failed created "create"
  after_release create "iptables -w -F DISTILL-distill-F" || assert_eq interleaved serialised "create applied after the firewall lock"
  : > "$STUB_CALLS"
  hold_lock "$DISTILL_COMPANY_ETC/distill-firewall.lock" remove
  run_waiting remove env DISTILL_CONFIRM=anna bash "$tool" remove anna --discard
  release_lock remove
  wait "$waiter" || assert_eq failed removed "remove"
  after_release remove "iptables -w -F DISTILL-distill-F" || assert_eq interleaved serialised "remove applied after the firewall lock"
)

test_a_damaged_instance_is_shut_off_and_the_others_keep_their_rules() (
  local damaged
  for damaged in "" abc 1024 007; do
    new_root
    bash "$tool" create anna anna.distill.test < /dev/null > /dev/null 2>&1
    bash "$tool" create bob bob.distill.test < /dev/null > /dev/null 2>&1
    sed -i "s/^INDEX=.*/INDEX=$damaged/" "$DISTILL_COMPANY_ETC/instances/anna/instance.env"
    : > "$STUB_CALLS"
    local out calls
    out="$(bash "$tool" firewall 2>&1)" || assert_eq failed applied "firewall with INDEX=$damaged"
    assert_contains "$out" "No valid INDEX in instance.env of: anna" "names the damaged instance ($damaged)"
    calls="$(rules)"
    assert_not_contains "$calls" "-s 10.213.0.0/26" "no rule of anna ($damaged)"
    assert_contains "$calls" "iptables -w -A DISTILL-distill-F -s 10.213.0.64/26 -d 10.213.0.64/26 -j RETURN" "bob keeps his networks ($damaged)"
    assert_contains "$calls" "iptables -w -A DISTILL-distill-F -s 10.213.0.0/16 -d 10.213.0.0/16 -j DROP" "every other instance network shut ($damaged)"
    assert_contains "$calls" "iptables -w -A DISTILL-distill-I -s 10.213.0.0/16 -j DROP" "no instance reaches the host ($damaged)"
  done
)

test_a_bad_subnet_base_changes_nothing() (
  new_root
  bash "$tool" create anna anna.distill.test < /dev/null > /dev/null 2>&1
  sed -i 's/^DISTILL_SUBNET_BASE=.*/DISTILL_SUBNET_BASE=/' "$DISTILL_COMPANY_ETC/server.env"
  : > "$STUB_CALLS"
  ! bash "$tool" firewall > /dev/null 2>&1 || assert_eq applied refused "firewall without a subnet base"
  assert_eq "$(rules)" "" "no iptables call"
)

test_backup_still_waits_for_the_tool_lock_and_says_so() (
  new_root
  bash "$tool" create anna anna.distill.test < /dev/null > /dev/null 2>&1
  hold_lock "$DISTILL_COMPANY_ETC/distill-instance.lock" update
  run_waiting backup bash "$tool" backup anna manual
  release_lock update
  wait "$waiter" || assert_eq refused waited "backup after the update"
  assert_contains "$(<"$root/backup.out")" "Waiting up to 3600 seconds for another distill-instance command" "says that it waits"
)

test_the_firewall_unit_is_bounded_above_the_lock_wait_and_retried() (
  local units="$repo/company-server/systemd" wait minutes
  grep -qxE 'After=.*distill-company-firewall\.service.*' "$units/distill-company-backup.service" \
    || assert_eq unordered ordered "the backup starts after the firewall"
  wait="$(sed -n 's/^readonly firewall_lock_wait_seconds=//p' "$tool")"
  minutes="$(sed -n 's/^TimeoutStartSec=\([0-9]*\)min$/\1/p' "$units/distill-company-firewall.service")"
  if [[ -z "$minutes" || -z "$wait" ]] || (( minutes * 60 <= wait )); then
    assert_eq "${minutes:-none}min" "above ${wait}s" "the start of the firewall is bounded above its own lock wait"
  fi
  grep -qx 'Restart=on-failure' "$units/distill-company-firewall.service" \
    || assert_eq "no retry" retried "a failed firewall start is tried again"
)

test_create_applies_the_rules_of_every_instance
test_the_private_ranges_can_be_blocked
test_a_hook_that_exists_is_not_added_twice
test_firewall_remove_takes_every_rule_away
test_remove_takes_the_rules_of_the_instance_away
test_firewall_never_waits_for_the_tool_lock
test_firewall_waits_for_another_firewall_change
test_create_and_remove_change_the_rules_under_the_firewall_lock
test_a_damaged_instance_is_shut_off_and_the_others_keep_their_rules
test_a_bad_subnet_base_changes_nothing
test_backup_still_waits_for_the_tool_lock_and_says_so
test_the_firewall_unit_is_bounded_above_the_lock_wait_and_retried
finish
