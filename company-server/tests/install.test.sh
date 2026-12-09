#!/usr/bin/env bash
# Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only
# Argument checks of install-server.sh (it stops before touching the system); its test mode needs every path and refuses system paths.
# shellcheck source=company-server/tests/lib.sh
source "$(dirname "$0")/lib.sh"
installer="$repo/company-server/install-server.sh"

test_refuses_missing_or_bad_arguments() (
  new_root
  local cert="$root/fullchain.pem" key="$root/privkey.pem" dns="$root/dns.env"
  touch "$cert" "$key" "$dns"
  for args in "" "--base-domain distill.firma.ch" "--base-domain bad --certificate http --acme-email it@firma.ch" \
              "--base-domain distill.firma.ch --certificate ftp --acme-email it@firma.ch" \
              "--base-domain distill.firma.ch --certificate own --acme-email it@firma.ch" \
              "--base-domain distill.firma.ch --certificate own --acme-email it@firma.ch --own-certificate $cert" \
              "--base-domain distill.firma.ch --certificate dns --acme-email it@firma.ch" \
              "--base-domain distill.firma.ch --certificate dns --acme-email it@firma.ch --caddy-image caddy:2 --dns-env $dns" \
              "--base-domain distill.firma.ch --certificate http --acme-email not-a-mail" \
              "--base-domain distill.firma.ch --certificate http --acme-email it@firma.ch --subnet-base 8.8.0.0" \
              "--base-domain distill.firma.ch --certificate http --acme-email it@firma.ch --speech-models maybe" \
              "--base-domain distill.firma.ch --certificate http --acme-email it@firma.ch --unknown x" \
              "--base-domain distill.firma.ch --certificate http --acme-email it\$(id)@firma.ch" \
              "--base-domain distill.firma.ch --certificate dns --acme-email it@firma.ch --caddy-image x}y@sha256:$(printf '%064d' 1) --dns-env $dns" \
              "--base-domain distill.firma.ch --certificate http --acme-email"; do
    # shellcheck disable=SC2086
    ! DISTILL_INSTALL_CHECK_ONLY=1 bash "$installer" $args > /dev/null 2>&1 || assert_eq accepted refused "args: $args"
  done
  DISTILL_INSTALL_CHECK_ONLY=1 bash "$installer" --base-domain distill.firma.ch --certificate http --acme-email it@firma.ch > /dev/null 2>&1 \
    || assert_eq refused accepted "good arguments (http)"
  DISTILL_INSTALL_CHECK_ONLY=1 bash "$installer" --base-domain distill.firma.ch --certificate own --acme-email it@firma.ch \
    --own-certificate "$cert" --own-key "$key" --speech-models no > /dev/null 2>&1 || assert_eq refused accepted "good arguments (own)"
  DISTILL_INSTALL_CHECK_ONLY=1 bash "$installer" --base-domain distill.firma.ch --certificate dns --acme-email it@firma.ch \
    --caddy-image "caddy@sha256:$(printf '%064d' 1)" --dns-env "$dns" > /dev/null 2>&1 || assert_eq refused accepted "good arguments (dns)"
)

test_the_check_only_mode_writes_nothing() (
  new_root
  DISTILL_INSTALL_CHECK_ONLY=1 bash "$installer" --base-domain distill.firma.ch --certificate http --acme-email it@firma.ch > /dev/null 2>&1
  assert_eq "$(find "$root" -newer "$STUB_CALLS" -type f | wc -l)" "0" "no file written"
  assert_eq "$(<"$STUB_CALLS")" "" "no docker call"
)

test_test_mode_needs_every_path_and_refuses_system_paths() (
  new_root
  local -a good=(--base-domain distill.firma.ch --certificate http --acme-email it@firma.ch)
  local variable moved
  for variable in DISTILL_COMPANY_ETC DISTILL_COMPANY_OPT DISTILL_BACKUP_IDENTITY; do
    ! env -u "$variable" DISTILL_INSTALL_CHECK_ONLY=1 bash "$installer" "${good[@]}" > /dev/null 2>&1 || assert_eq accepted refused "$variable unset"
    for moved in /etc/distill-company /opt/x //etc/x "$root/../../../../../../etc/x" relative/x /root/distill-company-backup-identity.txt /usr/local/sbin/x; do
      ! env "$variable=$moved" DISTILL_INSTALL_CHECK_ONLY=1 bash "$installer" "${good[@]}" > /dev/null 2>&1 || assert_eq accepted refused "$variable at $moved"
    done
  done
  ! DISTILL_INSTALL_HOST_INTEGRATION=yes DISTILL_INSTALL_CHECK_ONLY=1 bash "$installer" "${good[@]}" > /dev/null 2>&1 \
    || assert_eq accepted refused "host integration must be 0 or 1"
  env -u DISTILL_INSTALL_HOST_INTEGRATION DISTILL_INSTALL_CHECK_ONLY=1 bash "$installer" "${good[@]}" > /dev/null 2>&1 \
    || assert_eq refused accepted "the paths of the test root"
)

test_refuses_missing_or_bad_arguments
test_the_check_only_mode_writes_nothing
test_test_mode_needs_every_path_and_refuses_system_paths
finish
