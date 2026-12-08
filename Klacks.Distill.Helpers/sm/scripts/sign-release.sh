#!/usr/bin/env bash
# Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only
#
# Writes manifest.json and manifest.json.sig for a distill-sm release: checks the four binaries against SHA256SUMS, writes the
# manifest (helper, tag, version, built date, the SHA-256 of every binary and of THIRD-PARTY-NOTICES.txt) and signs its exact bytes
# with ECDSA P-256 over SHA-256 (openssl dgst -sign, DER). The private key comes only from the environment variable
# DISTILL_SM_SIGNING_KEY (PEM, the GitHub Actions secret of the same name); it lives in a private temp folder that is removed on exit
# and is never printed. The signature is checked with the public key compiled into Distill (deploy/distill-sm-signing.pub, base64
# SubjectPublicKeyInfo), so a secret that does not belong to that key stops here instead of producing releases Distill refuses.
#   $1  folder with the release files (the four binaries, SHA256SUMS, THIRD-PARTY-NOTICES.txt); the manifest is written there
#   $2  release tag, distill-sm-vYYYY.MM.N
#   $3  built date of the release, YYYY-MM-DD
#   $4  path of deploy/distill-sm-signing.pub
# Needs: openssl, jq, sha256sum, base64.
set -euo pipefail

dir="${1:?release folder}"
tag="${2:?release tag}"
built="${3:?built date}"
pub_file="${4:?public key file}"
[[ "$tag" =~ ^distill-sm-v[0-9]{4}\.[0-9]{2}\.[0-9]+$ ]] || { echo "bad release tag" >&2; exit 1; }
[[ "$built" =~ ^[0-9]{4}-[0-9]{2}-[0-9]{2}$ ]] || { echo "bad built date" >&2; exit 1; }
[[ -n "${DISTILL_SM_SIGNING_KEY:-}" ]] || { echo "DISTILL_SM_SIGNING_KEY is not set." >&2; exit 1; }
pub="$(tr -d '[:space:]' < "$pub_file")"
[[ -n "$pub" ]] || { echo "$pub_file is empty: run scripts/new-sm-signing-key.ps1 first." >&2; exit 1; }

work="$(mktemp -d)"
trap 'rm -rf "$work"' EXIT
chmod 700 "$work"
( umask 077; printf '%s\n' "$DISTILL_SM_SIGNING_KEY" > "$work/key.pem" )
printf '%s' "$pub" | base64 -d > "$work/pub.der"
openssl pkey -pubin -inform DER -in "$work/pub.der" -out "$work/pub.pem"

cd "$dir"
assets=(distill-sm-linux-amd64 distill-sm-linux-arm64 distill-sm-windows-amd64.exe distill-sm-windows-arm64.exe)
for file in "${assets[@]}" SHA256SUMS THIRD-PARTY-NOTICES.txt; do
  [[ -f "$file" ]] || { echo "$file is missing." >&2; exit 1; }
done
sha256sum --check --quiet SHA256SUMS

hashes='{}'
for file in "${assets[@]}"; do
  hashes="$(jq -c --arg name "$file" --arg hash "$(sha256sum "$file" | cut -d' ' -f1)" '. + {($name): $hash}' <<< "$hashes")"
done
jq -n -c --arg tag "$tag" --arg version "${tag#distill-sm-v}" --arg built "$built" \
  --arg notices "$(sha256sum THIRD-PARTY-NOTICES.txt | cut -d' ' -f1)" --argjson assets "$hashes" \
  '{helper: "distill-sm", tag: $tag, version: $version, built: $built, assets: $assets, notices: $notices}' > manifest.json

openssl dgst -sha256 -sign "$work/key.pem" -out manifest.json.sig manifest.json
openssl dgst -sha256 -verify "$work/pub.pem" -signature manifest.json.sig manifest.json > /dev/null \
  || { echo "The signing key does not belong to deploy/distill-sm-signing.pub." >&2; rm -f manifest.json manifest.json.sig; exit 1; }
cat manifest.json
echo
