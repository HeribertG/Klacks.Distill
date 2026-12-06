#!/usr/bin/env bash
# Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only
#
# One-time (and repeatable) preparation of a Distill server for the native installation (docs/deployment.md), run as root on Ubuntu
# 26.04 with the deploy folder of the repository next to it. It never prints a secret and never overwrites one that exists.
#
#  1. Package sources: PostgreSQL (PGDG, the same major version as development), Caddy (official repository; Ubuntu's is too old);
#     unattended-upgrades also takes updates from these two and from Ubuntu's .NET packages.
#  2. Packages: postgresql-<major>, caddy, aspnetcore-runtime-10.0 (framework-dependent, Distill never bundles .NET), age.
#  3. Users and folders: distill (API), distill-stt (speech), /opt/distill/releases (root, read-only for the services),
#     /var/lib/distill and /var/lib/distill-stt (data), /etc/distill (settings), /srv/distill/backups (root only).
#  4. PostgreSQL: role and database "distill", peer authentication over the local socket only (no password; listen_addresses is
#     empty, so PostgreSQL opens no TCP port at all).
#  5. Settings: /etc/distill/distill.env and /etc/distill/stt.env with a generated speech key (0640, group of the service).
#  6. Key ring certificate (create-keyring-certificate.sh) and the age key pair of the backups: the PUBLIC key stays on the server,
#     the private key is written once to /root/distill-backup-identity.txt for the owner to move into his password manager.
#  7. systemd units, the backup timer, the reset and setup link commands, the Caddyfile with an EMPTY allowlist (every client gets 403). Caddy reaches
#     the API over the unix socket /run/distill/api.sock: distill-proxy is the primary group of distill-api and caddy its only other
#     member.
#     An older distill.env that still trusts a loopback proxy (TrustedProxyNetwork=127.0.0.1/32) loses that line.
#     The user distill-fetch (group distill-fetch) may only run distill-fetch-serve over SSH: read the encrypted backups.
#  8. Docker (not used by the native installation) is stopped and disabled, not removed.
#
# Usage (as root): server-setup.sh <public-host> [postgres-major]

set -euo pipefail
umask 022

readonly host="${1:?public host name, e.g. distill.example.ch}"
readonly pg_major="${2:-19}"
readonly here="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
readonly codename="$(. /etc/os-release && echo "$VERSION_CODENAME")"

[[ $EUID -eq 0 ]] || { echo "Run as root." >&2; exit 1; }
[[ "$host" =~ ^[a-z0-9.-]+\.[a-z]{2,}$ ]] || { echo "'$host' is not a host name." >&2; exit 2; }

echo "== 1. Package sources"
apt-get update -qq
apt-get install -y -qq ca-certificates curl gnupg postgresql-common debian-keyring debian-archive-keyring apt-transport-https >/dev/null
if [[ ! -f /etc/apt/sources.list.d/pgdg.sources && ! -f /etc/apt/sources.list.d/pgdg.list ]]; then
  /usr/share/postgresql-common/pgdg/apt.postgresql.org.sh -y >/dev/null
fi
if [[ ! -f /etc/apt/sources.list.d/caddy-stable.list ]]; then
  curl -fsSL https://dl.cloudsmith.io/public/caddy/stable/gpg.key | gpg --dearmor -o /usr/share/keyrings/caddy-stable-archive-keyring.gpg
  curl -fsSL https://dl.cloudsmith.io/public/caddy/stable/debian.deb.txt -o /etc/apt/sources.list.d/caddy-stable.list
  chmod 0644 /usr/share/keyrings/caddy-stable-archive-keyring.gpg /etc/apt/sources.list.d/caddy-stable.list
fi
install -m 0644 "$here/unattended-upgrades-distill.conf" /etc/apt/apt.conf.d/52distill-unattended-upgrades
apt-get update -qq

echo "== 2. Packages"
DEBIAN_FRONTEND=noninteractive apt-get install -y -qq "postgresql-$pg_major" caddy aspnetcore-runtime-10.0 age openssl >/dev/null

echo "== 3. Users and folders"
id distill >/dev/null 2>&1 || useradd --system --home-dir /var/lib/distill --shell /usr/sbin/nologin distill
id distill-stt >/dev/null 2>&1 || useradd --system --home-dir /var/lib/distill-stt --shell /usr/sbin/nologin distill-stt
install -d -o root -g root -m 0755 /opt/distill /opt/distill/releases
install -d -o distill -g distill -m 0700 /var/lib/distill
install -d -o distill-stt -g distill-stt -m 0700 /var/lib/distill-stt /var/lib/distill-stt/models
install -d -o root -g root -m 0755 /etc/distill
getent group distill-proxy >/dev/null || groupadd --system distill-proxy
getent group distill-fetch >/dev/null || groupadd --system distill-fetch
id distill-fetch >/dev/null 2>&1 || useradd --system --gid distill-fetch --home-dir /var/lib/distill-fetch --create-home   --shell /bin/sh distill-fetch
install -d -o root -g distill-fetch -m 0750 /srv/distill /srv/distill/backups
install -d -o root -g distill-fetch -m 0750 /var/lib/distill-fetch/.ssh
touch /var/lib/distill-fetch/.ssh/authorized_keys
chown root:distill-fetch /var/lib/distill-fetch/.ssh/authorized_keys && chmod 0640 /var/lib/distill-fetch/.ssh/authorized_keys

echo "== 4. PostgreSQL"
systemctl enable --now "postgresql@${pg_major}-main" >/dev/null 2>&1 || systemctl enable --now postgresql >/dev/null
cd /
if ! runuser -u postgres -- psql -tAqc "SELECT 1 FROM pg_roles WHERE rolname = 'distill'" | grep -q 1; then
  runuser -u postgres -- psql -qc "CREATE ROLE distill LOGIN"
fi
if ! runuser -u postgres -- psql -tAqc "SELECT 1 FROM pg_database WHERE datname = 'distill'" | grep -q 1; then
  runuser -u postgres -- psql -qc "CREATE DATABASE distill OWNER distill ENCODING 'UTF8' TEMPLATE template0"
fi
listen_addresses="$(runuser -u postgres -- psql -tAqc "SHOW listen_addresses")"   || { echo "Could not read listen_addresses from PostgreSQL." >&2; exit 1; }
if [[ "$listen_addresses" != "" ]]; then
  runuser -u postgres -- psql -qc "ALTER SYSTEM SET listen_addresses = ''"
  systemctl restart "postgresql@${pg_major}-main"
fi

echo "== 5. Settings"
if [[ ! -f /etc/distill/distill.env ]]; then
  stt_key="$(openssl rand -hex 32)"
  ( umask 027
    cat > /etc/distill/distill.env <<EOF
Distill__Deployment__Mode=Internet
Distill__Deployment__PublicOrigin=https://$host
Security__KeyRingPath=/var/lib/distill/keyring
ConnectionStrings__Default=Host=/var/run/postgresql;Database=distill;Username=distill
Distill__Speech__LocalSttUrl=http://127.0.0.1:5095/
Distill__Speech__ApiKey=$stt_key
EOF
    printf 'Stt__ApiKey=%s\n' "$stt_key" > /etc/distill/stt.env )
  unset stt_key
fi
sed -i '/^Distill__Deployment__TrustedProxyNetwork=127\.0\.0\.1\/32$/d' /etc/distill/distill.env
chown root:distill /etc/distill/distill.env && chmod 0640 /etc/distill/distill.env
chown root:distill-stt /etc/distill/stt.env && chmod 0640 /etc/distill/stt.env

echo "== 6. Key ring certificate and backup key"
[[ -f /etc/distill/keyring-certificate.pfx ]] || bash "$here/create-keyring-certificate.sh"
if [[ ! -s /etc/distill/backup-recipient.txt ]]; then
  ( umask 077; age-keygen -o /root/distill-backup-identity.txt 2>/dev/null )
  age-keygen -y /root/distill-backup-identity.txt > /etc/distill/backup-recipient.txt
  chmod 0644 /etc/distill/backup-recipient.txt
  echo "Backup private key written to /root/distill-backup-identity.txt: store it in the password manager, then: shred -u /root/distill-backup-identity.txt"
fi

echo "== 7. Units, commands, Caddy"
install -m 0755 "$here/backup.sh" /usr/local/sbin/distill-backup
install -m 0755 "$here/distill-reset-owner" /usr/local/sbin/distill-reset-owner
install -m 0755 "$here/distill-setup-link" /usr/local/sbin/distill-setup-link
install -m 0755 "$here/install-release.sh" /usr/local/sbin/distill-install-release
install -m 0755 "$here/fetch-serve.sh" /usr/local/sbin/distill-fetch-serve
install -m 0644 "$here/systemd/distill-api.service" "$here/systemd/distill-stt.service" \
  "$here/systemd/distill-backup.service" "$here/systemd/distill-backup.timer" /etc/systemd/system/
sed "s/^DISTILL_HOST {/$host {/" "$here/Caddyfile" > /etc/caddy/Caddyfile
if [[ ! -f /etc/caddy/distill-allowlist.caddy ]]; then
  printf '# Owner addresses that reach Distill until gate L7. Empty: every client gets 403.\n# Format: see caddy-allowlist.caddy.example in the repository.\n' \
    > /etc/caddy/distill-allowlist.caddy
fi
chmod 0644 /etc/caddy/Caddyfile /etc/caddy/distill-allowlist.caddy
usermod -aG distill-proxy caddy
caddy validate --config /etc/caddy/Caddyfile --adapter caddyfile >/dev/null
systemctl daemon-reload
systemctl enable distill-api distill-stt >/dev/null 2>&1
systemctl enable --now distill-backup.timer caddy >/dev/null 2>&1
systemctl restart caddy

echo "== 8. Docker off"
for unit in docker.service docker.socket containerd.service; do
  systemctl disable --now "$unit" >/dev/null 2>&1 || true
done

echo "Server prepared. Next: deploy a release with deploy/deploy.ps1; at its end it shows the setup link."
