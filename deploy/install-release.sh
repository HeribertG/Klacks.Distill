#!/usr/bin/env bash
# Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only
#
# Installs one release on the Distill server (installed as /usr/local/sbin/distill-install-release, run as root by deploy/deploy.ps1):
# checks the archive against its .sha256 (a failed check removes the unpacked folder again), writes an encrypted dump first (distill-backup pre-deploy), unpacks into
# /opt/distill/releases/<version> (root-owned, read-only for the services), writes release.env (path and SHA-256 of the WhatsApp
# helper and, when RELEASE names it, of the Signal helper distill-sm; Distill checks them before it starts a helper), switches the symlink /opt/distill/current in one rename, restarts
# distill-stt and distill-api and checks both (Stt on 127.0.0.1, the API on its unix socket as the user caddy, so a socket Caddy
# cannot open fails the check, with the public Host header). A failed
# check switches back to the previous release and restarts it. While the first setup is open (the setup code file exists), the end of a
# successful install shows the setup link (distill-setup-link); with DISTILL_HIDE_SETUP_LINK=1 (deploy.ps1 -HideSetupLink) it only
# names the command. A release from before the unix socket does not start with the settings
# of a later one (systemd unit, distill.env, Caddyfile); switching back across that change needs those files restored first. The three newest releases are kept for a manual rollback (distill-install-release --rollback).
#
# Usage (as root): distill-install-release <archive.tar.gz> | --rollback

set -euo pipefail
umask 022

readonly releases="/opt/distill/releases"
readonly current="/opt/distill/current"
readonly keep=3
readonly api_socket="/run/distill/api.sock"
readonly api_health="http://distill/api/session"
readonly stt_health="http://127.0.0.1:5095/health"
readonly health_attempts=60
readonly default_setup_code_file="/var/lib/distill/setup-code.txt"
readonly setup_link="/usr/local/sbin/distill-setup-link"

[[ $EUID -eq 0 ]] || { echo "Run as root." >&2; exit 1; }
public_host="$(sed -n 's|^Distill__Deployment__PublicOrigin=https://||p' /etc/distill/distill.env | cut -d/ -f1 | cut -d: -f1)"
[[ -n "$public_host" ]] || { echo "No public origin in /etc/distill/distill.env." >&2; exit 1; }
setup_code_file="$(sed -n 's|^Distill__Deployment__SetupCodePath=||p' /etc/distill/distill.env | tail -n1 | tr -d '\r')"
setup_code_file="${setup_code_file:-$default_setup_code_file}"

switch_to() {
  ln -sfn "$1" "$current.next"
  mv -T "$current.next" "$current"
}

healthy() {
  for _ in $(seq "$health_attempts"); do
    if curl -fs -o /dev/null --max-time 3 "$stt_health" \
       && runuser -u caddy -- curl -fs -o /dev/null --max-time 3 --unix-socket "$api_socket" -H "Host: $public_host" "$api_health"; then
      return 0
    fi
    sleep 2
  done
  return 1
}

restart_services() {
  systemctl restart distill-stt
  systemctl restart distill-api
}

previous="$(readlink -f "$current" 2>/dev/null || true)"

if [[ "${1:-}" == "--rollback" ]]; then
  target="$(for folder in $(ls -1dt "$releases"/distill-*); do if [[ "$folder" != "$previous" && -f "$folder/release.env" ]]; then echo "$folder"; break; fi; done)"
  [[ -n "$target" ]] || { echo "No other release to roll back to." >&2; exit 1; }
  switch_to "$target"
  restart_services
  healthy || { echo "Rolled back to $(basename "$target"), but the health check fails." >&2; exit 1; }
  echo "Rolled back to $(basename "$target")."
  exit 0
fi

archive="${1:?archive}"
[[ -f "$archive" && -f "$archive.sha256" ]] || { echo "Archive or its .sha256 is missing." >&2; exit 1; }
( cd "$(dirname "$archive")" && sha256sum --check --quiet "$(basename "$archive").sha256" )
name="$(basename "$archive" .tar.gz)"
[[ "$name" =~ ^distill-[0-9]{8}-[0-9]{6}-[0-9a-f]{10}$ ]] || { echo "Unexpected archive name $name." >&2; exit 1; }
target="$releases/$name"
[[ ! -e "$target" ]] || { echo "$name is installed already." >&2; exit 1; }
trap 'rm -rf -- "$target"' EXIT

if runuser -u postgres -- psql -tAqc "SELECT 1 FROM pg_database WHERE datname = 'distill'" 2>/dev/null | grep -q 1; then
  /usr/local/sbin/distill-backup pre-deploy
fi

tar -xzf "$archive" -C "$releases" --no-same-owner
chown -R root:root "$target"
chmod -R go-w "$target"
helper_sha="$(awk '/^distill-wa-sha256 /{print $2}' "$target/RELEASE")"
[[ "$(sha256sum "$target/helpers/distill-wa" | cut -d' ' -f1)" == "$helper_sha" ]] || { echo "Helper hash differs from RELEASE." >&2; exit 1; }
sm_sha="$(awk '/^distill-sm-sha256 /{print $2}' "$target/RELEASE")"
if [[ -n "$sm_sha" ]]; then
  [[ "$(sha256sum "$target/helpers/distill-sm" | cut -d' ' -f1)" == "$sm_sha" ]] || { echo "Signal helper hash differs from RELEASE." >&2; exit 1; }
fi
{
  echo "Helpers__WhatsApp__Path=$target/helpers/distill-wa"
  echo "Helpers__WhatsApp__Sha256=$helper_sha"
  if [[ -n "$sm_sha" ]]; then
    echo "Helpers__Signal__Path=$target/helpers/distill-sm"
    echo "Helpers__Signal__Sha256=$sm_sha"
  fi
} > "$target/release.env"
chmod 0644 "$target/release.env"

trap - EXIT
switch_to "$target"
restart_services
if ! healthy; then
  echo "Health check failed for $name." >&2
  if [[ -n "$previous" && -d "$previous" ]]; then
    switch_to "$previous"
    restart_services
    echo "Switched back to $(basename "$previous")." >&2
  fi
  exit 1
fi

ls -1dt "$releases"/distill-* | tail -n +"$((keep + 1))" | { grep -v -x "$target" || true; } | xargs -r rm -rf
rm -f "$archive" "$archive.sha256"
echo "Installed $name."
if [[ -f "$setup_code_file" && -x "$setup_link" ]]; then
  if [[ "${DISTILL_HIDE_SETUP_LINK:-}" == "1" ]]; then
    echo "Distill is ready for its first setup: run sudo distill-setup-link on the server to show the setup link."
  else
    "$setup_link" || echo "The setup link could not be shown; run: sudo distill-setup-link" >&2
  fi
fi
