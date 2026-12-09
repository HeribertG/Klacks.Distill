#!/usr/bin/env bash
# Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only
#
# First installation of a Distill company server (docs/company-server.md), run as root from the unpacked, checked release bundle
# distill-company-<version>/. Checks Docker (Compose >= 2.24), age, openssl, curl; refuses a subnet base the server already routes;
# creates /etc/distill-company, the server settings, the PostgreSQL superuser password, the speech admin key and sizing, the backup key
# pair (private key written once to /root/distill-company-backup-identity.txt for the company's password manager), the Caddy files
# (allowlist closed until gate L7; certificate way http, own or dns); installs the release under /opt/distill-company/releases, the
# commands distill-instance and distill-update, the nightly backup timer and the egress rules (DOCKER-USER/INPUT, applied at boot); starts Caddy, PostgreSQL and the speech service; installs
# the speech models when asked. Never prints a secret and never overwrites one.
#
# Usage: install-server.sh --base-domain <distill.firma.ch> --certificate http|own|dns --acme-email <it@firma.ch>
#          [--own-certificate <fullchain.pem> --own-key <privkey.pem>] [--caddy-image <image@sha256:...> --dns-env <file>]
#          [--subnet-base 10.213.0.0] [--speech-models yes|no]
#
# Tests only (DISTILL_TEST_MODE=1): DISTILL_COMPANY_ETC, DISTILL_COMPANY_OPT, DISTILL_PROJECT and DISTILL_BACKUP_IDENTITY move the
# paths and the Compose project (all paths required, never /etc, /opt, /root, /usr or the real folders); DISTILL_INSTALL_HOST_INTEGRATION=1
# installs the commands in /usr/local/sbin and the systemd units also in test mode (default 0).
# DISTILL_INSTALL_CHECK_ONLY=1 checks the arguments and stops.

set -euo pipefail
shopt -s inherit_errexit
umask 077

here="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
readonly here
etc_dir="/etc/distill-company"
opt_dir="/opt/distill-company"
project="distill"
identity="/root/distill-company-backup-identity.txt"
host_integration=1
if [[ "${DISTILL_TEST_MODE:-0}" == "1" ]]; then
  system_dirs=(/etc /opt /root /usr /srv/distill-company "$etc_dir" "$opt_dir")
  etc_dir="${DISTILL_COMPANY_ETC:?test mode needs DISTILL_COMPANY_ETC}"
  opt_dir="${DISTILL_COMPANY_OPT:?test mode needs DISTILL_COMPANY_OPT}"
  project="${DISTILL_PROJECT:-$project}"
  identity="${DISTILL_BACKUP_IDENTITY:?test mode needs DISTILL_BACKUP_IDENTITY}"
  host_integration="${DISTILL_INSTALL_HOST_INTEGRATION:-0}"
  [[ "$host_integration" =~ ^[01]$ ]] || { echo "DISTILL_INSTALL_HOST_INTEGRATION must be 0 or 1." >&2; exit 1; }
  for moved in "$etc_dir" "$opt_dir" "$identity"; do
    [[ "$moved" == /* ]] || { echo "Test mode needs an absolute path, not $moved." >&2; exit 1; }
    resolved="$(realpath -m -- "$moved")"
    while [[ "$resolved" == //* ]]; do resolved="${resolved#/}"; done
    for system_dir in "${system_dirs[@]}"; do
      [[ "$resolved" != "$system_dir" && "$resolved" != "$system_dir"/* ]] || { echo "Test mode refuses $moved (it is $system_dir or below)." >&2; exit 1; }
    done
  done
fi
readonly etc_dir opt_dir project identity host_integration
readonly app_uid=1654
readonly host_shape='^([a-z0-9]([a-z0-9-]{0,61}[a-z0-9])?\.)+[a-z]{2,63}$'
readonly mail_shape='^[A-Za-z0-9._%+-]+@([a-z0-9]([a-z0-9-]{0,61}[a-z0-9])?\.)+[a-z]{2,63}$'
readonly digest_shape='^[a-z0-9._/:-]+@sha256:[0-9a-f]{64}$'
readonly image_shape='^[A-Za-z0-9._:/@-]+$'
readonly stt_wait_seconds=300
readonly model_timeout_seconds=1800
readonly subnet_shape='^(10\.[0-9]{1,3}|172\.(1[6-9]|2[0-9]|3[01])|192\.168)\.0\.0$'
readonly compose_minimum="2.24"
readonly models=("parakeet-tdt-0.6b-v3-int8" "supertonic-3-int8")

die() { echo "$*" >&2; exit 1; }
value() { (( $2 >= 2 )) || die "$1 needs a value."; }

base_domain="" certificate="" acme_email="" own_certificate="" own_key="" caddy_image="" dns_env="" subnet_base="10.213.0.0" speech_models="ask"
while (( $# )); do
  case "$1" in
    --base-domain) value "$1" $#; base_domain="$2"; shift 2 ;;
    --certificate) value "$1" $#; certificate="$2"; shift 2 ;;
    --acme-email) value "$1" $#; acme_email="$2"; shift 2 ;;
    --own-certificate) value "$1" $#; own_certificate="$2"; shift 2 ;;
    --own-key) value "$1" $#; own_key="$2"; shift 2 ;;
    --caddy-image) value "$1" $#; caddy_image="$2"; shift 2 ;;
    --dns-env) value "$1" $#; dns_env="$2"; shift 2 ;;
    --subnet-base) value "$1" $#; subnet_base="$2"; shift 2 ;;
    --speech-models) value "$1" $#; speech_models="$2"; shift 2 ;;
    *) die "Unknown argument $1." ;;
  esac
done
[[ "$base_domain" =~ $host_shape ]] || die "--base-domain: a host name such as distill.firma.ch."
[[ "$acme_email" =~ $mail_shape ]] || die "--acme-email: the address Let's Encrypt writes to about certificates."
[[ "$subnet_base" =~ $subnet_shape ]] || die "--subnet-base: a private a.b.0.0 base (default 10.213.0.0)."
case "$certificate" in
  http) ;;
  own) [[ -f "$own_certificate" && -f "$own_key" ]] || die "--certificate own needs --own-certificate and --own-key (a wildcard certificate for *.$base_domain)." ;;
  dns) [[ "$caddy_image" =~ $digest_shape && -f "$dns_env" ]] || die "--certificate dns needs --caddy-image <image@sha256:...> with the DNS module of your provider and --dns-env <file with its token>." ;;
  *) die "--certificate: http, own or dns." ;;
esac
case "$speech_models" in ask|yes|no) ;; *) die "--speech-models: yes or no." ;; esac
[[ "${DISTILL_INSTALL_CHECK_ONLY:-0}" != "1" ]] || exit 0

[[ $EUID -eq 0 ]] || die "Run as root."
for command in docker age age-keygen openssl curl sha256sum systemctl ip; do
  command -v "$command" > /dev/null || die "$command is missing (Debian/Ubuntu: apt-get install age openssl curl iproute2; Docker: docs.docker.com/engine/install)."
done
compose_version="$(docker compose version --short 2>/dev/null | sed 's/^v//')" || die "Docker Compose v2 is missing."
[[ "$(printf '%s\n%s\n' "$compose_minimum" "$compose_version" | sort -V | head -n1)" == "$compose_minimum" ]] \
  || die "Docker Compose $compose_version is older than $compose_minimum."
routes="$(ip -4 route | awk '{ print $1 }')"
[[ $'\n'"$routes" != *$'\n'"${subnet_base%.*.*}."* ]] || die "The server already routes ${subnet_base%.*.*}.x.x; choose another --subnet-base."
[[ ! -e "$etc_dir/server.env" ]] || die "$etc_dir/server.env exists: this server is installed already (updates: distill-update <version>)."
[[ -f "$here/images.env" && -x "$here/distill-instance" ]] || die "Run this script from the unpacked release bundle."
[[ -z "$(find "$here" -type l -print -quit)" ]] || die "The release bundle holds links; unpack a fresh, checked bundle."

version="$(sed -n 's/^DISTILL_VERSION=//p' "$here/images.env")"
[[ "$version" =~ ^[0-9]{4}\.[0-9]{2}\.[0-9]+$ ]] || die "images.env names no release version."
for key in DISTILL_IMAGE DISTILL_STT_IMAGE DISTILL_CADDY_IMAGE DISTILL_POSTGRES_IMAGE; do
  [[ "$(sed -n "s/^$key=//p" "$here/images.env")" =~ $image_shape ]] || die "images.env has no valid $key."
done
[[ ! -e "$identity" && ! -L "$identity" ]] || die "$identity exists; move it into the password manager first. Nothing was changed."
[[ ! -e "$opt_dir/releases/$version" ]] || die "$opt_dir/releases/$version exists (an earlier, interrupted installation?). Nothing was changed."
for volume in postgres_data stt_models caddy_data; do
  ! docker volume inspect "${project}_$volume" > /dev/null 2>&1 \
    || die "The Docker volume ${project}_$volume exists (an earlier installation?); remove it after checking it. Nothing was changed."
done

started=0
explain_failure() {
  local status=$?
  (( status != 0 && started == 1 )) || return 0
  echo "The installation stopped halfway. Before a new attempt remove: $etc_dir, $opt_dir, $identity (if written)," \
    "the containers and volumes of the Compose project $project (docker compose -p $project down -v)." >&2
}
trap explain_failure EXIT
started=1

echo "== Release $version"
install -d -m 0755 "$opt_dir" "$opt_dir/releases"
install -d -m 0700 "$opt_dir/instances"
cp -a "$here" "$opt_dir/releases/$version"
chown -R root:root "$opt_dir/releases/$version"; chmod -R go-w,ug-s "$opt_dir/releases/$version"
ln -sfn "$opt_dir/releases/$version" "$opt_dir/current"

echo "== Settings and secrets"
install -d -m 0700 "$etc_dir" "$etc_dir/instances" "$etc_dir/postgres" "$etc_dir/postgres/superuser" "$etc_dir/stt" "$etc_dir/caddy" \
  "$etc_dir/caddy/certificates"
install -d -m 0755 "$etc_dir/postgres/hba" "$etc_dir/caddy/conf" "$etc_dir/caddy/conf/sites"
install -d -m 0500 -o "$app_uid" -g "$app_uid" "$etc_dir/stt/clients"
{
  cat "$here/images.env"
  echo "DISTILL_COMPANY_ETC=$etc_dir"
  echo "DISTILL_SUBNET_BASE=$subnet_base"
  echo "DISTILL_ACME_EMAIL=$acme_email"
  echo "DISTILL_BASE_DOMAIN=$base_domain"
  [[ -z "$caddy_image" ]] || printf 'DISTILL_CADDY_IMAGE=%s\nDISTILL_CADDY_OWN_IMAGE=true\n' "$caddy_image"
} > "$etc_dir/server.env"
( umask 077; openssl rand -hex 32 | tr -d '\n' > "$etc_dir/postgres/superuser/password" )
chmod 0400 "$etc_dir/postgres/superuser/password"
cores="$(nproc)"
threads=$(( cores >= 4 ? cores / 2 : 1 ))
( umask 077; printf 'Stt__ApiKey=%s\nStt__NumThreads=%s\nStt__MaxConcurrentTranscriptions=2\nStt__MaxConcurrentSpeeches=2\n' \
    "$(openssl rand -hex 32)" "$threads" > "$etc_dir/stt/stt.env" )
printf '# Generated by install-server.sh: no instance yet.\n' > "$etc_dir/stt/clients/client-keys"
chown "$app_uid:$app_uid" "$etc_dir/stt/clients/client-keys"; chmod 0400 "$etc_dir/stt/clients/client-keys"
printf '# Generated by distill-instance; do not edit.\nlocal all postgres peer\nhost all all 0.0.0.0/0 reject\nhost all all ::/0 reject\n' \
  > "$etc_dir/postgres/hba/pg_hba.conf"
chmod 0644 "$etc_dir/postgres/hba/pg_hba.conf"

echo "== Backup key"
( umask 077; age-keygen -o "$identity" 2>/dev/null )
age-keygen -y "$identity" > "$etc_dir/backup-recipient.txt"
chmod 0644 "$etc_dir/backup-recipient.txt"

echo "== Caddy ($certificate)"
install -m 0644 "$here/templates/Caddyfile" "$etc_dir/caddy/conf/Caddyfile"
install -m 0644 "$here/templates/allowlist-closed.caddy" "$etc_dir/caddy/conf/allowlist.caddy"
case "$certificate" in
  http) printf '# Certificates by the HTTP challenge of Let'"'"'s Encrypt (port 80 must be reachable from the internet).\n' > "$etc_dir/caddy/conf/tls.caddy" ;;
  own)
    install -m 0600 "$own_certificate" "$etc_dir/caddy/certificates/fullchain.pem"
    install -m 0600 "$own_key" "$etc_dir/caddy/certificates/privkey.pem"
    printf 'tls /etc/caddy-certificates/fullchain.pem /etc/caddy-certificates/privkey.pem\n' > "$etc_dir/caddy/conf/tls.caddy" ;;
  dns)
    install -m 0600 "$dns_env" "$etc_dir/caddy/dns.env"
    printf '# DNS challenge: write the tls block of your DNS module here (docs/company-server.md), then: distill-instance allow --nobody\n' \
      > "$etc_dir/caddy/conf/tls.caddy" ;;
esac
chmod 0644 "$etc_dir/caddy/conf/tls.caddy"

if [[ "$host_integration" == "1" ]]; then
  echo "== Commands and timer"
  ln -sfn "$opt_dir/current/distill-instance" /usr/local/sbin/distill-instance
  printf '#!/usr/bin/env bash\nexec /usr/local/sbin/distill-instance update "$@"\n' > /usr/local/sbin/distill-update
  chmod 0755 /usr/local/sbin/distill-update
  install -m 0644 "$here/systemd/distill-company-backup.service" "$here/systemd/distill-company-backup.timer" \
    "$here/systemd/distill-company-firewall.service" /etc/systemd/system/
  systemctl daemon-reload
  systemctl enable --now distill-company-backup.timer > /dev/null
  systemctl enable --now distill-company-firewall.service > /dev/null
fi

echo "== Containers"
compose() {
  DISTILL_COMPANY_ETC="$etc_dir" docker compose --project-name "$project" --project-directory "$opt_dir" \
    --env-file "$etc_dir/server.env" -f "$opt_dir/current/templates/compose.base.yaml" "$@"
}
compose up -d caddy postgres distill-stt > /dev/null
ready=0
for _ in $(seq 60); do
  if compose exec -T -u postgres postgres pg_isready -q -h 127.0.0.1 -U postgres 2>/dev/null; then ready=1; break; fi
  sleep 2
done
(( ready == 1 )) || die "PostgreSQL does not start (docker compose -p $project logs postgres)."
printf '%s\n' "REVOKE ALL ON DATABASE postgres FROM PUBLIC;" "REVOKE ALL ON DATABASE template1 FROM PUBLIC;" \
  | compose exec -T -u postgres postgres psql -q -v ON_ERROR_STOP=1 -d postgres

if [[ "$speech_models" == "ask" && -t 0 ]]; then
  read -rp "Install the speech models now (about 800 MB; Supertonic is under the BigScience OpenRAIL-M licence, installing accepts it)? [y/N] " answer
  if [[ "$answer" =~ ^[yY]$ ]]; then speech_models="yes"; else speech_models="no"; fi
fi
models_network="${project}_models_egress"
close_models_network() {
  [[ -n "${stt_container:-}" ]] && docker network disconnect "$models_network" "$stt_container" > /dev/null 2>&1
  docker network rm "$models_network" > /dev/null 2>&1
  return 0
}
if [[ "$speech_models" == "yes" ]]; then
  stt_container="$(compose ps -q distill-stt)"
  [[ -n "$stt_container" ]] || die "The speech service does not run (docker compose -p $project logs distill-stt)."
  for (( waited = 0; waited < stt_wait_seconds; waited += 5 )); do
    [[ "$(docker inspect -f '{{.State.Health.Status}}' "$stt_container")" != "healthy" ]] || break
    sleep 5
  done
  close_models_network
  trap 'close_models_network; explain_failure' EXIT
  trap 'exit 1' INT TERM HUP
  docker network create "$models_network" > /dev/null
  docker network connect "$models_network" "$stt_container"
  for model in "${models[@]}"; do
    # shellcheck disable=SC2016
    status_line="$(DISTILL_COMPANY_ETC="$etc_dir" timeout "$model_timeout_seconds" docker compose --project-name "$project" --project-directory "$opt_dir" \
      --env-file "$etc_dir/server.env" -f "$opt_dir/current/templates/compose.base.yaml" exec -T distill-stt bash -c 'exec 3<>/dev/tcp/127.0.0.1/8000 && printf "POST /v1/models/%s HTTP/1.1\r\nHost: localhost\r\nAuthorization: Bearer %s\r\nContent-Length: 0\r\nConnection: close\r\n\r\n" "$1" "$Stt__ApiKey" >&3 && head -n1 <&3' _ "$model")" || true
    [[ "$status_line" =~ \ 20[01]\  ]] || echo "The model $model could not be installed; repeat later (docs/company-server.md)." >&2
  done
  close_models_network
  trap explain_failure EXIT
  trap - INT TERM HUP
fi

cat <<DONE

Distill company server $version is installed.
- Copy $identity (the only key that opens the backups) into the company's password manager, then delete it here:
  rm $identity (snapshots or server backups made before that still hold it)
- Nobody reaches Distill yet (allowlist closed). Until the release of the internet mode: distill-instance allow <your company's ranges>
- Docker bypasses UFW for published ports: only Caddy publishes 80/443 (TCP). Keep 443/udp closed.
- First instance: distill-instance create anna anna.$base_domain --ai-provider openai
DONE
