#!/usr/bin/env bash
# Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only
#
# Creates the certificate that protects Distill's Data Protection key ring (login design §10.4): a self-signed RSA 4096 certificate,
# valid 20 years (Data Protection does not check the validity period), written as PKCS#12 to /etc/distill/keyring-certificate.pfx
# (root:distill 0640) with a random password that goes into /etc/distill/distill.env as Security__KeyRingCertificatePassword. Never
# prints the password or the key. Refuses to overwrite an existing certificate: a new one would make every stored secret unreadable.
# The owner keeps a copy of the .pfx file AND its password in his password manager; the database backups never contain it.
#
# Usage (as root): create-keyring-certificate.sh [certificate-path] [env-file]

set -euo pipefail
umask 077

readonly certificate="${1:-/etc/distill/keyring-certificate.pfx}"
readonly env_file="${2:-/etc/distill/distill.env}"
readonly password_key="Security__KeyRingCertificatePassword"
readonly path_key="Security__KeyRingCertificatePath"
readonly subject="/CN=Klacks Distill key ring"
readonly valid_days=7300

[[ $EUID -eq 0 ]] || { echo "Run as root." >&2; exit 1; }
[[ ! -e "$certificate" ]] || { echo "$certificate exists already; it is never replaced (the key ring depends on it)." >&2; exit 1; }
[[ -f "$env_file" ]] || { echo "$env_file does not exist; run server-setup.sh first." >&2; exit 1; }
! grep -q "^${password_key}=" "$env_file" || { echo "$env_file names a certificate password already." >&2; exit 1; }

work="$(mktemp -d)"
trap 'rm -rf "$work"' EXIT
password="$(openssl rand -hex 32)"

openssl req -x509 -newkey rsa:4096 -sha256 -nodes -days "$valid_days" -subj "$subject" \
  -keyout "$work/key.pem" -out "$work/cert.pem" 2>/dev/null
PASSWORD="$password" openssl pkcs12 -export -inkey "$work/key.pem" -in "$work/cert.pem" \
  -out "$work/keyring.pfx" -passout env:PASSWORD -certpbe AES-256-CBC -keypbe AES-256-CBC -macalg sha256

install -o root -g distill -m 0640 "$work/keyring.pfx" "$certificate"
{
  printf '%s=%s\n' "$path_key" "$certificate"
  printf '%s=%s\n' "$password_key" "$password"
} >> "$env_file"
unset password

echo "Key ring certificate written to $certificate; its password is in $env_file."
echo "Copy both into the password manager now; without them no stored secret of a restored database can be read."
