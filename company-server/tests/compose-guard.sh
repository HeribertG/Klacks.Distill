#!/usr/bin/env bash
# Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only
#
# Guard on the rendered Compose project of a company server with two instances (docker compose config, merged as Docker sees it):
# only caddy publishes ports (80, 443, TCP); no two API services share a network; every API network but egress is internal; every
# service drops all capabilities, forbids new privileges and has a process limit; no environment value of an API looks like a secret.
# Needs the Docker CLI with Compose and jq; starts nothing.
set -euo pipefail
real_docker="$(command -v docker)"
# shellcheck source=company-server/tests/lib.sh
source "$(dirname "$0")/lib.sh"
new_root
export DISTILL_DOCKER="$real_docker" DISTILL_IPTABLES=false
tool="$repo/company-server/distill-instance"
printf 'DISTILL_STT_IMAGE=stt@sha256:%064d\nDISTILL_CADDY_IMAGE=caddy@sha256:%064d\nDISTILL_POSTGRES_IMAGE=postgres@sha256:%064d\nDISTILL_ACME_EMAIL=it@example.org\nDISTILL_COMPANY_ETC=%s\n' \
  1 2 3 "$DISTILL_COMPANY_ETC" >> "$DISTILL_COMPANY_ETC/server.env"
touch "$DISTILL_COMPANY_ETC/stt/stt.env"
(
  # shellcheck source=company-server/distill-instance
  source "$tool"
  for spec in "anna 0" "bob 1"; do
    read -r name index <<< "$spec"
    mkdir -p "$DISTILL_COMPANY_ETC/instances/$name"
    printf 'INDEX=%s\nHOST=%s.distill.test\nLOCKED=true\n' "$index" "$name" > "$DISTILL_COMPANY_ETC/instances/$name/instance.env"
    render_instance "$name"
  done
  compose config --format json > "$root/config.json"
)
config="$root/config.json"
api='select(.key | startswith("distill-") and . != "distill-stt")'
check() (
  assert_eq "$(jq -r '[.services | to_entries[] | select(.value.ports != null) | .key] | join(",")' "$config")" "caddy" "only caddy publishes"
  assert_eq "$(jq -r '[.services.caddy.ports[] | "\(.target)/\(.protocol)"] | join(",")' "$config")" "80/tcp,443/tcp" "caddy ports"
  assert_eq "$(jq -r "[.services | to_entries[] | $api | .value.networks | keys[]] | group_by(.) | map(select(length > 1)) | length" "$config")" "0" "no shared API network"
  assert_eq "$(jq -r '[.networks | to_entries[] | select((.key | test("_(proxy|db|stt)$")) and (.value.internal != true)) | .key] | length' "$config")" "0" "internal networks"
  assert_eq "$(jq -r '[.services | to_entries[] | select((.value.cap_drop // []) | index("ALL") | not) | .key] | join(",")' "$config")" "" "cap_drop ALL everywhere"
  assert_eq "$(jq -r '[.services | to_entries[] | select((.value.security_opt // []) | index("no-new-privileges:true") | not) | .key] | join(",")' "$config")" "" "no-new-privileges everywhere"
  assert_eq "$(jq -r '[.services | to_entries[] | select(.value.pids_limit == null) | .key] | join(",")' "$config")" "" "a process limit everywhere"
  assert_eq "$(jq -r "[.services | to_entries[] | $api | .value.environment | to_entries[] | select(.key != \"DISTILL_SECRETS_DIRECTORY\" and (.key | test(\"(?i)password|secret|apikey|connectionstrings\")))] | length" "$config")" "0" "no secret in an API environment"
  assert_eq "$(jq -r "[.services | to_entries[] | $api | .key] | length" "$config")" "2" "two API services rendered"
)
check
finish
