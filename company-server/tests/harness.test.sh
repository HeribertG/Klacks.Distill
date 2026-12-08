#!/usr/bin/env bash
# Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only
# The harness itself: a failing assertion inside a subshell test must make finish exit 1; a passing one must exit 0.
here="$(cd "$(dirname "$0")" && pwd)"
probe="$(mktemp)"
printf 'source "%s/lib.sh"\nt() ( assert_eq a b "deliberate" )\nt\nfinish\n' "$here" > "$probe"
if bash "$probe" > /dev/null 2>&1; then echo "FAIL harness: a failed assertion did not fail the file"; rm -f "$probe"; exit 1; fi
printf 'source "%s/lib.sh"\nt() ( assert_eq a a "same" )\nt\nfinish\n' "$here" > "$probe"
if ! bash "$probe" > /dev/null 2>&1; then echo "FAIL harness: a passing assertion failed the file"; rm -f "$probe"; exit 1; fi
rm -f "$probe"
echo "ok harness.test.sh"
