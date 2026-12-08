#!/usr/bin/env bash
# Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only
# Core of distill-instance: names, host names, subnets, rendering. Each test starts from a fresh server root.
# shellcheck source=company-server/tests/lib.sh
source "$(dirname "$0")/lib.sh"
tool="$repo/company-server/distill-instance"

test_names_and_hosts() (
  new_root
  # shellcheck source=company-server/distill-instance
  source "$tool"
  { valid_name anna && valid_name a1; } || assert_eq no yes "good names"
  for bad in a Anna 1anna anna-b anna_b "$(printf 'a%.0s' {1..21})"; do ! valid_name "$bad" || assert_eq "$bad" refused "bad name"; done
  valid_host anna.distill.firma.ch || assert_eq no yes "good host"
  for bad in localhost anna 'anna.distill.firma.ch/x' 'ANNA.firma.ch' '-a.firma.ch' 'anna..firma.ch'; do ! valid_host "$bad" || assert_eq "$bad" refused "bad host"; done
)

test_subnets() (
  new_root
  # shellcheck source=company-server/distill-instance
  source "$tool"
  assert_eq "$(subnet_of 10.213.0.0 0 0)" "10.213.0.0/28" "index 0 proxy"
  assert_eq "$(subnet_of 10.213.0.0 0 3)" "10.213.0.48/28" "index 0 egress"
  assert_eq "$(subnet_of 10.213.0.0 5 1)" "10.213.1.80/28" "index 5 db"
  assert_eq "$(subnet_of 10.213.0.0 1023 3)" "10.213.255.240/28" "last index egress"
  assert_eq "$(address_in 10.213.1.80/28 3)" "10.213.1.83" "api address"
)

test_render_instance() (
  new_root
  # shellcheck source=company-server/distill-instance
  source "$tool"
  mkdir -p "$DISTILL_COMPANY_ETC/instances/anna"
  printf 'INDEX=1\nHOST=anna.distill.test\nLOCKED=true\n' > "$DISTILL_COMPANY_ETC/instances/anna/instance.env"
  render_instance anna
  local yaml site; yaml="$(<"$DISTILL_COMPANY_OPT/instances/anna.yaml")"; site="$(<"$DISTILL_COMPANY_ETC/caddy/conf/sites/anna.caddy")"
  assert_not_contains "$yaml" "@@" "no placeholder left"
  assert_contains "$yaml" "Distill__Deployment__TrustedProxyNetwork: 10.213.0.66/32" "caddy /32"
  assert_contains "$yaml" "Urls: http://10.213.0.67:8080" "api listens on its proxy address"
  assert_contains "$yaml" "subnet: 10.213.0.80/28" "db subnet"
  assert_contains "$yaml" 'Distill__Administration__ProviderSettingsLocked: "true"' "lock"
  assert_contains "$site" "anna.distill.test {" "site host"
  assert_contains "$site" "import distill_site 10.213.0.67:8080" "site upstream"
)

test_free_index_skips_used_slots() (
  new_root
  # shellcheck source=company-server/distill-instance
  source "$tool"
  mkdir -p "$DISTILL_COMPANY_ETC/instances/a1" "$DISTILL_COMPANY_ETC/instances/b2"
  printf 'INDEX=0\nHOST=a.x.ch\nLOCKED=true\n' > "$DISTILL_COMPANY_ETC/instances/a1/instance.env"
  printf 'INDEX=2\nHOST=b.x.ch\nLOCKED=true\n' > "$DISTILL_COMPANY_ETC/instances/b2/instance.env"
  assert_eq "$(free_index)" "1" "lowest free slot"
)

test_names_and_hosts; test_subnets; test_render_instance; test_free_index_skips_used_slots
finish
