#!/usr/bin/env bash
# Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only
#
# Starts the built distill-sm, sends the shutdown line of the contract and expects exactly hello (network signal) and bye on
# stdout and exit code 0. Nothing is linked, nothing leaves the machine: the helper does not touch the network before a command.
#   $1  path of the distill-sm binary
set -uo pipefail

exe="${1:?usage: smoke.sh path-to-distill-sm}"
err="$(mktemp)"
trap 'rm -f "$err"' EXIT

out="$(printf '{"t":"shutdown"}\n' | timeout 60 "$exe" 2>"$err")"
code=$?
echo "exit code $code"
echo "stdout:"
printf '%s\n' "$out"
echo "stderr: $(wc -c <"$err") bytes"

[ "$code" -eq 0 ] || { echo "smoke: exit code $code, expected 0" >&2; exit 1; }
[ "$(printf '%s\n' "$out" | wc -l)" -eq 2 ] || { echo "smoke: expected exactly two stdout lines" >&2; exit 1; }
hello="$(printf '%s\n' "$out" | sed -n 1p)"
bye="$(printf '%s\n' "$out" | sed -n 2p)"
case "$hello" in *'"t":"hello"'*) ;; *) echo "smoke: first line is not hello" >&2; exit 1 ;; esac
case "$hello" in *'"network":"signal"'*) ;; *) echo "smoke: hello does not report network signal" >&2; exit 1 ;; esac
[ "$bye" = '{"t":"bye"}' ] || { echo "smoke: second line is not bye" >&2; exit 1; }
echo "smoke ok"
