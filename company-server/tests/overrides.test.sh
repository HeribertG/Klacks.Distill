#!/usr/bin/env bash
# Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only
# The test overrides of distill-instance (paths, docker, Compose project, health pause) count only in test mode; the health pause is digits only; test mode needs
# all three paths and refuses /etc, /opt and the real backup folder (also through .. or //);
# a folder under instances/ whose name is no instance name is ignored.
# shellcheck source=company-server/tests/lib.sh
source "$(dirname "$0")/lib.sh"
tool="$repo/company-server/distill-instance"

test_overrides_are_ignored_outside_test_mode() (
  new_root
  [[ $EUID -eq 0 ]] || { echo "skipped: the real-path check needs root (setup-link checks root first)"; return 0; }
  [[ ! -e /etc/distill-company ]] || { echo "skipped: /etc/distill-company exists on this machine"; return 0; }
  mkdir -p "$DISTILL_COMPANY_ETC/instances/anna"
  printf 'INDEX=0\nHOST=anna.distill.test\nLOCKED=true\n' > "$DISTILL_COMPANY_ETC/instances/anna/instance.env"
  local out; out="$(env -u DISTILL_TEST_MODE bash "$tool" setup-link anna 2>&1)" && assert_eq found refused "override honoured"
  assert_contains "$out" "No instance 'anna'" "the real path was used"
  assert_eq "$(<"$STUB_CALLS")" "" "the docker stub was not used"
)

test_test_mode_refuses_paths_under_etc_and_opt() (
  new_root
  ! DISTILL_COMPANY_ETC=/etc/distill-x bash "$tool" list > /dev/null 2>&1 || assert_eq accepted refused "/etc"
  ! DISTILL_COMPANY_OPT=/opt/distill-x bash "$tool" list > /dev/null 2>&1 || assert_eq accepted refused "/opt"
)

test_test_mode_needs_every_path_and_refuses_system_paths() (
  new_root
  ! env -u DISTILL_COMPANY_BACKUPS bash "$tool" list > /dev/null 2>&1 || assert_eq accepted refused "backups unset"
  ! env -u DISTILL_COMPANY_ETC bash "$tool" list > /dev/null 2>&1 || assert_eq accepted refused "etc unset"
  ! env -u DISTILL_COMPANY_OPT bash "$tool" list > /dev/null 2>&1 || assert_eq accepted refused "opt unset"
  local moved
  for moved in /etc /opt //etc/x "$root/../../../../../../etc/x" relative/etc /srv/distill-company/backups /srv/distill-company; do
    ! DISTILL_COMPANY_BACKUPS="$moved" bash "$tool" list > /dev/null 2>&1 || assert_eq accepted refused "backups at $moved"
    ! DISTILL_COMPANY_ETC="$moved" bash "$tool" list > /dev/null 2>&1 || assert_eq accepted refused "etc at $moved"
  done
  bash "$tool" list > /dev/null 2>&1 || assert_eq refused accepted "the paths of the test root"
)

test_a_folder_with_a_bad_name_is_no_instance() (
  new_root
  mkdir -p "$DISTILL_COMPANY_ETC/instances/a'b"
  printf 'INDEX=0\nHOST=x.distill.test\nLOCKED=true\n' > "$DISTILL_COMPANY_ETC/instances/a'b/instance.env"
  # shellcheck source=company-server/distill-instance
  source "$tool"
  assert_eq "$(instance_names)" "" "bad name ignored"
)

test_the_project_name_moves_compose_volumes_and_networks() (
  new_root
  export DISTILL_PROJECT=distill-t1
  bash "$tool" create anna anna.distill.test < /dev/null > /dev/null 2>&1
  DISTILL_CONFIRM=anna bash "$tool" remove anna --discard < /dev/null > /dev/null 2>&1
  local calls; calls="$(<"$STUB_CALLS")"
  assert_contains "$calls" "compose --project-name distill-t1 " "compose project"
  assert_not_contains "$calls" "--project-name distill " "never the default project"
  assert_contains "$calls" "volume rm distill-t1_data_anna" "volume of the project"
  assert_contains "$calls" "network rm distill-t1_anna_proxy" "network of the project"
)

test_the_health_pause_must_be_digits() (
  new_root
  local injected="a[\$(touch $root/pwned)]"
  ! DISTILL_HEALTH_PAUSE_SECONDS="$injected" bash "$tool" list > /dev/null 2>&1 || assert_eq accepted refused "pause with an expression"
  ! DISTILL_HEALTH_PAUSE_SECONDS=1.5 bash "$tool" list > /dev/null 2>&1 || assert_eq accepted refused "pause with a fraction"
  ! DISTILL_HEALTH_PAUSE_SECONDS=08 bash "$tool" list > /dev/null 2>&1 || assert_eq accepted refused "pause with a leading zero (octal)"
  assert_eq "$([[ -e "$root/pwned" ]] && echo evaluated || echo inert)" inert "the expression was never evaluated"
  DISTILL_HEALTH_PAUSE_SECONDS=0 bash "$tool" list > /dev/null 2>&1 || assert_eq refused accepted "pause 0"
)

test_overrides_are_ignored_outside_test_mode
test_the_health_pause_must_be_digits
test_test_mode_refuses_paths_under_etc_and_opt
test_test_mode_needs_every_path_and_refuses_system_paths
test_a_folder_with_a_bad_name_is_no_instance
test_the_project_name_moves_compose_volumes_and_networks
finish
