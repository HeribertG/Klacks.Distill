#!/usr/bin/env bash
# Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only
# Runs every *.test.sh of the distill-instance tests and shellcheck (when installed); exit 1 when one fails.
set -uo pipefail
here="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
status=0
for test in "$here"/*.test.sh; do bash "$test" || { echo "FAIL $(basename "$test")"; status=1; }; done
if command -v docker > /dev/null && command -v jq > /dev/null; then
  bash "$here/compose-guard.sh" || { echo "FAIL compose-guard.sh"; status=1; }
else
  echo "docker or jq missing: compose-guard.sh skipped"
fi
if command -v shellcheck >/dev/null; then
  shellcheck -x "$here/../distill-instance" "$here/../install-server.sh" "$here"/*.sh "$here"/stubs/* || status=1
else
  echo "shellcheck not installed: skipped"
fi
exit "$status"
