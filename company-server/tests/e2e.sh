#!/usr/bin/env bash
# Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only
#
# End-to-end run of a company server in real containers (Task 21), isolated from everything else on the machine: Compose project
# distill-d1e2e, every path in the work folder, its own subnet base, Caddy published only on 127.0.0.1:18080/18443, instance names
# that start with d1e2e (their container names are not project-scoped). The egress rules use chains named after the project and
# match only the e2e subnet base. Everything is torn down on every exit (also Ctrl-C), and the teardown is proved at the end.
#
# Usage (as root): e2e.sh <distill-image> <stt-image> <work-folder> [<subnet-base> [<client-subnet>]]
#   The work folder must not exist. age and age-keygen must be in PATH. Set E2E_BIG_DATABASE_MB (for example 1024) to time the
#   in-cluster copy of a database of that size (the [check] of Task 19); 0 (default) skips it.
set -uo pipefail

readonly image="${1:?distill image}" stt_image="${2:?stt image}" work_given="${3:?work folder}"
readonly base="${4:-10.247.0.0}" client_subnet="${5:-10.248.0.0/24}"
readonly project="distill-d1e2e"
here="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
repo="$(cd "$here/../.." && pwd)"
readonly here repo
readonly anna="d1e2eanna" bob="d1e2ebob" carol="d1e2ecarol"
readonly domain="distill.test"
readonly label="com.docker.compose.project=$project"
readonly own_label="distill-d1e2e.test=1"
readonly client_network="${project}_client"
client_prefix="${client_subnet%/*}"
readonly caddy_client_ip="${client_prefix%.*}.10"
readonly big_database_mb="${E2E_BIG_DATABASE_MB:-0}"
passed=0
failed=0

note() { printf '%s\n' "$*"; }
pass() { passed=$(( passed + 1 )); note "PASS $1"; }
fail() { failed=$(( failed + 1 )); note "FAIL $1"; }
expect() { local what="$1"; shift; if "$@"; then pass "$what"; else fail "$what"; fi; }
expect_not() { local what="$1"; shift; if "$@"; then fail "$what"; else pass "$what"; fi; }

[[ $EUID -eq 0 ]] || { note "Run as root."; exit 2; }
[[ "$work_given" == /* && "$work_given" != *..* ]] || { note "The work folder must be an absolute path without '..'."; exit 2; }
work="$(realpath -m -- "$work_given")"
readonly work
[[ "$work" == /*/* ]] || { note "The work folder must not be / or a folder right below it."; exit 2; }
for system_dir in /etc /opt /root /usr /srv/distill-company; do
  [[ "$work" != "$system_dir" && "$work" != "$system_dir"/* ]] || { note "The work folder must not be $system_dir or below."; exit 2; }
done
[[ ! -e "$work" && ! -L "$work" ]] || { note "$work exists; give a new work folder."; exit 2; }
[[ "$big_database_mb" =~ ^(0|[1-9][0-9]{0,4})$ ]] || { note "E2E_BIG_DATABASE_MB must be whole megabytes."; exit 2; }
for command in docker jq age age-keygen openssl curl iptables flock ip ss realpath; do
  command -v "$command" > /dev/null || { note "$command is missing."; exit 2; }
done
[[ -z "$(docker ps -aq --filter "label=$label")$(docker volume ls -q --filter "label=$label")$(docker network ls -q --filter "label=$label")$(docker ps -aq --filter "label=$own_label")$(docker network ls -q --filter "label=$own_label")" ]] \
  || { note "Something of the project $project exists already; nothing was started."; exit 2; }
for name in "$anna" "$bob" "$carol"; do
  ! docker inspect "distill-$name" > /dev/null 2>&1 || { note "A container distill-$name exists already."; exit 2; }
done
! grep -qE "^(${base%.*.*}\.|${client_subnet%.*.*}\.)" <<< "$(ip -4 route)" || { note "$base or $client_subnet is routed already."; exit 2; }
! grep -qE ':(18080|18443) ' <<< "$(ss -ltn)" || { note "18080 or 18443 is in use."; exit 2; }

export DISTILL_TEST_MODE=1 DISTILL_PROJECT="$project" DISTILL_DOCKER=docker DISTILL_IPTABLES=iptables
export DISTILL_COMPANY_ETC="$work/etc" DISTILL_COMPANY_OPT="$work/opt" DISTILL_COMPANY_BACKUPS="$work/backups"
export DISTILL_BACKUP_IDENTITY="$work/backup-identity.txt" DISTILL_INSTALL_HOST_INTEGRATION=0 DISTILL_RELEASE_DIR="$work/releases"
export DISTILL_HEALTH_PAUSE_SECONDS=2 DISTILL_PUBLISH_PREFIX="127.0.0.1:" DISTILL_HTTP_PORT=18080 DISTILL_HTTPS_PORT=18443 DISTILL_API_MEMORY=768m DISTILL_STT_MEMORY=1g
tool="$work/opt/current/distill-instance"

teardown() {
  set +e
  trap '' INT TERM HUP
  note "== Teardown"
  [[ -n "${caddy_attacher:-}" ]] && { kill "$caddy_attacher"; wait "$caddy_attacher"; } 2> /dev/null
  [[ -x "$tool" ]] && bash "$tool" firewall --remove > /dev/null 2>&1
  local chain hook
  for chain in "DISTILL-$project-F:DOCKER-USER" "DISTILL-$project-I:INPUT"; do
    hook="${chain#*:}"; chain="${chain%%:*}"
    while iptables -w -D "$hook" -j "$chain" 2> /dev/null; do :; done
    iptables -w -F "$chain" 2> /dev/null; iptables -w -X "$chain" 2> /dev/null
  done
  docker ps -aq --filter "label=$own_label" | xargs -r docker rm -fv > /dev/null 2>&1
  docker ps -aq --filter "label=$label" | xargs -r docker rm -fv > /dev/null 2>&1
  local name
  for name in "$anna" "$bob" "$carol"; do docker rm -fv "distill-$name" > /dev/null 2>&1; done
  docker volume ls -q --filter "label=$label" | xargs -r docker volume rm > /dev/null 2>&1
  docker network rm "$client_network" "${project}_models_egress" > /dev/null 2>&1
  docker network ls -q --filter "label=$own_label" | xargs -r docker network rm > /dev/null 2>&1
  docker network ls -q --filter "label=$label" | xargs -r docker network rm > /dev/null 2>&1
  rm -rf "$work"
  local left
  left="$(docker ps -aq --filter "label=$label"; docker ps -aq --filter "label=$own_label"; docker volume ls -q --filter "label=$label"
    docker network ls -q --filter "label=$label"; docker network ls -q --filter "label=$own_label"
    for name in "$anna" "$bob" "$carol"; do docker ps -aq --filter "name=^distill-$name$"; done
    iptables -w -S | grep -- "DISTILL-$project"; [[ ! -e "$work" ]] || echo "$work")"
  if [[ -n "$left" ]]; then note "LEFT OVER:"; note "$left"; teardown_status=1; else note "nothing of the run is left"; fi
}
teardown_status=0
finish_run() { local status=$?; teardown; (( teardown_status == 0 )) || exit 3; exit "$status"; }
trap finish_run EXIT
trap 'exit 130' INT TERM HUP

install -d -m 0700 "$work"
mkdir "$work/releases"

value_of() { sed -n "s|^$2=||p" "$1" | tail -n1; }
instance_ip() { bash -c "source '$tool'; mapfile -t v < <(instance_values $1); value_of $2 \"\${v[@]}\""; }
compose() {
  local -a files=(-f "$work/opt/current/templates/compose.base.yaml")
  local file
  for file in "$work"/opt/instances/*.yaml; do [[ -f "$file" ]] && files+=(-f "$file"); done
  docker compose --project-name "$project" --project-directory "$work/opt" --env-file "$work/etc/server.env" "${files[@]}" "$@"
}
superuser() { compose exec -T -u postgres postgres psql -tAq -v ON_ERROR_STOP=1 -d "${2:-postgres}" -c "$1"; }
ids() { local service; for service in caddy postgres distill-stt; do printf '%s=%s ' "$service" "$(compose ps -q "$service" | cut -c1-12)"; done; }
from_api() { docker exec "distill-$1" timeout 3 bash -c "exec 3<>/dev/tcp/$2/$3" > /dev/null 2>&1; }
stt_status() {
  docker exec -i "distill-$1" bash -c 'read -r key; exec 3<>/dev/tcp/distill-stt/8000 || exit 1
    printf "%s %s HTTP/1.1\r\nHost: distill-stt\r\nAuthorization: Bearer %s\r\nContent-Length: 0\r\nConnection: close\r\n\r\n" "$1" "$2" "$key" >&3
    head -n1 <&3 | cut -d" " -f2' _ "$2" "$3"
}
https_status() { docker run --rm --label "$own_label" --network "$1" --add-host "$3.$domain:$2" "$caddy_image" \
  sh -c "wget -S -q -O /dev/null -T 5 --no-check-certificate https://$3.$domain/api/session 2>&1 | sed -n 's/^ *HTTP\/[0-9.]* \([0-9]*\).*/\1/p' | head -n1"; }
client_status() { https_status "$client_network" "$caddy_client_ip" "$1"; }
check_published() {
  local lines
  lines="$(docker ps --filter "label=$label" --format '{{.Label "com.docker.compose.service"}} {{.Ports}}' | grep -- '->' || true)"
  note "$lines"
  expect "only caddy publishes ($1)" test "$(awk '$1 != "caddy"' <<< "$lines" | wc -l)" = 0
  expect "caddy publishes on 127.0.0.1:18080 and :18443 only ($1)" \
    test "$(grep -oE '[0-9.:]+->[0-9]+/[a-z]+' <<< "$lines" | sort -u | tr '\n' ' ')" = "127.0.0.1:18080->80/tcp 127.0.0.1:18443->443/tcp "
}
loopback_status() { curl -sk -o /dev/null -w '%{http_code}' --max-time 5 --resolve "$1.$domain:18443:127.0.0.1" "https://$1.$domain:18443/api/session"; }

note "== Release bundle 2027.01.1"
bundle="$work/bundle/distill-company-2027.01.1"
mkdir -p "$bundle"
cp -R "$repo/company-server/templates" "$repo/company-server/systemd" "$repo/company-server/distill-instance" "$repo/company-server/install-server.sh" "$bundle/"
chmod 0755 "$bundle/distill-instance" "$bundle/install-server.sh"
caddy_image="$(value_of "$repo/company-server/images.lock" DISTILL_CADDY_IMAGE)"
postgres_image="$(value_of "$repo/company-server/images.lock" DISTILL_POSTGRES_IMAGE)"
printf 'DISTILL_VERSION=2027.01.1\nDISTILL_IMAGE=%s\nDISTILL_STT_IMAGE=%s\nDISTILL_CADDY_IMAGE=%s\nDISTILL_POSTGRES_IMAGE=%s\n' \
  "$image" "$stt_image" "$caddy_image" "$postgres_image" > "$bundle/images.env"
openssl req -x509 -newkey rsa:2048 -sha256 -nodes -days 2 -subj "/CN=*.$domain" -addext "subjectAltName=DNS:*.$domain" \
  -keyout "$work/privkey.pem" -out "$work/fullchain.pem" 2> /dev/null

note "== Install"
started="$(date +%s)"
if bash "$bundle/install-server.sh" --base-domain "$domain" --certificate own --acme-email it@example.org \
     --own-certificate "$work/fullchain.pem" --own-key "$work/privkey.pem" --subnet-base "$base" --speech-models no > "$work/install.log" 2>&1; then
  pass "install ($(( $(date +%s) - started )) s)"
else
  fail "install"; tail -n 30 "$work/install.log"; exit 1
fi

note "== 1 only Caddy publishes"
check_published "after the install"

note "== 2 create two instances"
for name in "$anna" "$bob"; do
  before="$(ids)"; started="$(date +%s)"
  out="$(bash "$tool" create "$name" "$name.$domain" < /dev/null 2>&1)"; status=$?
  after="$(ids)"
  expect "create $name ($(( $(date +%s) - started )) s)" test "$status" = 0
  [[ $status -eq 0 ]] || { note "$out" | tail -n 40; exit 1; }
  expect "setup link of $name" grep -qE "https://$name\.$domain/setup#code=[A-Z2-9]{4}(-[A-Z2-9]{4}){3}" <<< "$out"
  note "container ids before: $before"; note "container ids after:  $after"
done

note "== 3 database isolation"
anna_db_ip="$(instance_ip "$anna" PG_DB_IP)"
password_of() { sed -n 's/.*;Password=//p' "$work/etc/instances/$1/secrets/ConnectionStrings__Default"; }
psql_from() {
  PGPASSWORD="$(password_of "$2")" docker run --rm --label "$own_label" --network "${project}_$1_db" -e PGPASSWORD "$postgres_image" \
    psql -h "$anna_db_ip" -U "distill_$2" -d "distill_$3" -tAc 'select 1' > /dev/null 2>&1
}
expect "anna's role reaches distill_anna" psql_from "$anna" "$anna" "$anna"
expect_not "anna's role does not reach distill_bob" psql_from "$anna" "$anna" "$bob"
expect_not "bob's role does not get in from anna's network" psql_from "$anna" "$bob" "$bob"

note "== 4 network isolation and egress rules"
bob_api_ip="$(instance_ip "$bob" API_PROXY_IP)"; bob_db_ip="$(instance_ip "$bob" PG_DB_IP)"; bob_stt_ip="$(instance_ip "$bob" STT_IP)"
gateway="$(docker network inspect "${project}_${anna}_egress" -f '{{range .IPAM.Config}}{{.Gateway}}{{end}}')"
expect "all addresses known ($anna_db_ip $bob_api_ip $bob_db_ip $bob_stt_ip $gateway)" test -n "$anna_db_ip" -a -n "$bob_api_ip" -a -n "$bob_db_ip" -a -n "$bob_stt_ip" -a -n "$gateway"
expect "control: bob reaches postgres on his network" from_api "$bob" "$bob_db_ip" 5432
expect "control: bob reaches the speech service on his network" from_api "$bob" "$bob_stt_ip" 8000
expect "control: bob reaches his own API port" from_api "$bob" "$bob_api_ip" 8080
forward_chain="DISTILL-$project-F"; input_chain="DISTILL-$project-I"
drops() { iptables -w -nvxL "$1" | awk '$3 == "DROP" { sum += $1 } END { print sum + 0 }'; }
blocked_by() { local chain="$1" before; shift; before="$(drops "$chain")"; ! "$@" && (( $(drops "$chain") > before )); }
expect "anna does not reach bob's API $bob_api_ip:8080 (dropped by $forward_chain)" blocked_by "$forward_chain" from_api "$anna" "$bob_api_ip" 8080
expect "anna does not reach postgres on bob's network $bob_db_ip:5432 (dropped by $forward_chain)" blocked_by "$forward_chain" from_api "$anna" "$bob_db_ip" 5432
expect "anna does not reach the speech service on bob's network $bob_stt_ip:8000 (dropped by $forward_chain)" blocked_by "$forward_chain" from_api "$anna" "$bob_stt_ip" 8000
expect "anna does not reach the host, gateway $gateway:22 (dropped by $input_chain)" blocked_by "$input_chain" from_api "$anna" "$gateway" 22
expect "anna does not reach 169.254.169.254:80 (dropped by $forward_chain)" blocked_by "$forward_chain" from_api "$anna" 169.254.169.254 80
expect "anna reaches postgres on her own network" from_api "$anna" "$anna_db_ip" 5432
iptables -w -nvL "$forward_chain"; iptables -w -nvL "$input_chain"

note "== 4b the egress rules never wait for the tool lock (a backup or an update)"
lock_held="$work/tool-lock-held"; lock_released="$work/tool-lock-released"
flock "$work/etc/distill-instance.lock" bash -c 'touch "$1"; for _ in $(seq 600); do [[ -e "$2" ]] && break; sleep 0.2; done' \
  _ "$lock_held" "$lock_released" &
lock_holder=$!
for _ in $(seq 100); do [[ -e "$lock_held" ]] && break; sleep 0.1; done
expect "another command holds the tool lock" test -e "$lock_held"
expect "rules removed while another command holds the tool lock" timeout 20 bash "$tool" firewall --remove
expect "rules applied again while another command holds the tool lock" timeout 20 bash "$tool" firewall
expect "the tool lock was held all the time" kill -0 "$lock_holder"
expect "after the new apply anna still does not reach bob's API (dropped by $forward_chain)" blocked_by "$forward_chain" from_api "$anna" "$bob_api_ip" 8080
expect "after the new apply anna still does not reach the host (dropped by $input_chain)" blocked_by "$input_chain" from_api "$anna" "$gateway" 22
touch "$lock_released"; wait "$lock_holder"

note "== 5 speech keys"
stt_key() { cat "$work/etc/instances/$1/secrets/Distill__Speech__ApiKey"; }
expect "anna's key lists the models (200)" test "$(stt_key "$anna" | stt_status "$anna" GET /v1/models)" = 200
status="$(stt_key "$anna" | stt_status "$anna" POST /v1/models/x)"
expect "anna's key cannot install a model ($status)" test "$status" = 401 -o "$status" = 403
expect "control: bob's key lists the models (200)" test "$(stt_key "$bob" | stt_status "$bob" GET /v1/models)" = 200
( umask 077; stt_key "$bob" > "$work/bob-speech-key" )

note "== 6 allowlist"
expect "loopback, closed list: 403" test "$(loopback_status "$anna")" = 403
docker network create --internal --subnet "$client_subnet" --label "$own_label" "$client_network" > /dev/null
docker network connect --ip "$caddy_client_ip" "$client_network" "$(compose ps -q caddy)"
expect "client, closed list: 403" test "$(client_status "$anna")" = 403
bash "$tool" allow "$client_subnet" > /dev/null 2>&1
expect "client, allowed range: 200" test "$(client_status "$anna")" = 200
edge_subnet="$(docker network inspect "${project}_edge" -f '{{range .IPAM.Config}}{{.Subnet}} {{end}}' | awk '{ print $1 }')"
expect "allow refuses the own base" grep -q overlaps <<< "$(bash "$tool" allow "${base%.*.*}.5.0/24" 2>&1)"
expect "allow refuses Caddy's edge network $edge_subnet" grep -q overlaps <<< "$(bash "$tool" allow "$edge_subnet" 2>&1)"
anna_caddy_ip="$(instance_ip "$anna" CADDY_PROXY_IP)"
expect "anna's network, allowed range: 403 for bob's site" test "$(https_status "${project}_${anna}_proxy" "$anna_caddy_ip" "$bob")" = 403
bash "$tool" allow --everyone > /dev/null 2>&1
expect "client, everyone: 200" test "$(client_status "$anna")" = 200
expect "anna's network, everyone: still 403 for bob's site (own networks never get in)" test "$(https_status "${project}_${anna}_proxy" "$anna_caddy_ip" "$bob")" = 403
expect "loopback, everyone: still 403 (Docker forwards 127.0.0.1 from an own network)" test "$(loopback_status "$anna")" = 403
bash "$tool" allow --nobody > /dev/null 2>&1
expect "client, nobody: 403" test "$(client_status "$anna")" = 403
bash "$tool" allow "$client_subnet" > /dev/null 2>&1

note "== 7 backup"
bash "$tool" backup "$anna" manual > /dev/null 2>&1
dump="$(find "$work/backups" -maxdepth 1 -name "$anna-manual-*.dump.age" | head -n1)"
keyring="$(find "$work/backups" -maxdepth 1 -name "$anna-manual-*.keyring.tar.age" | head -n1)"
expect "two .age files" test -s "$dump" -a -s "$keyring"
contents="$(age --decrypt --identity "$work/backup-identity.txt" "$dump" | docker run -i --rm --label "$own_label" "$postgres_image" pg_restore --list 2>/dev/null)"
entries="$(grep -cE '^[0-9]+; ' <<< "$contents")"
expect "pg_restore reads the decrypted dump ($entries entries)" test "${entries:-0}" -gt 10
expect "the dump holds the migrations table" grep -q 'TABLE DATA public __EFMigrationsHistory' <<< "$contents"
listing="$(age --decrypt --identity "$work/backup-identity.txt" "$keyring" | tar -tf - 2>/dev/null | tr '\n' ' ')"
expect "key ring tar holds key ring, certificate and password ($listing)" \
  grep -q 'data/keyring.*certificate/keyring-certificate.pfx.*certificate-password' <<< "$listing"

note "== 8 update: failure rolls back, leftover copy, success"
superuser "CREATE TABLE e2e_marker (note text); INSERT INTO e2e_marker VALUES ('written before the update');" "distill_$anna" > /dev/null
make_release() {
  local version="$1" api_image="$2" folder="$work/releases/distill-company-$1"
  cp -R "$bundle" "$folder"
  sed -i "s|^DISTILL_VERSION=.*|DISTILL_VERSION=$version|; s|^DISTILL_IMAGE=.*|DISTILL_IMAGE=$api_image|" "$folder/images.env"
  ( cd "$work/releases" && tar -czf "distill-company-$version.tar.gz" "distill-company-$version" \
      && sha256sum "distill-company-$version.tar.gz" > "SHA256SUMS-$version" && rm -rf "distill-company-$version" )
}
make_release 2027.01.2 "$caddy_image"
started="$(date +%s)"
expect_not "update to a release whose API never answers fails" bash "$tool" update 2027.01.2
note "failed update took $(( $(date +%s) - started )) s"
expect "anna runs the old image again" test "$(docker inspect "distill-$anna" -f '{{.Config.Image}}')" = "$image"
expect "bob runs the old image again" test "$(docker inspect "distill-$bob" -f '{{.Config.Image}}')" = "$image"
expect "server.env names 2027.01.1 again" grep -q '^DISTILL_VERSION=2027.01.1$' "$work/etc/server.env"
expect "anna's rows from before the update are there" test "$(superuser 'SELECT note FROM e2e_marker' "distill_$anna")" = "written before the update"
expect "no copy and no failed database left" test -z "$(superuser "SELECT datname FROM pg_database WHERE datname LIKE '%\_preupdate' OR datname LIKE '%\_failedupdate'")"
expect "no plaintext dump under the work folder" test -z "$(find "$work" -type f \( -name '*.dump' -o -name '*.sql' \))"
expect "anna answers after the rollback" bash -c "source '$tool' 2>/dev/null; healthy $anna"

compose stop "distill-$anna" > /dev/null 2>&1
superuser "CREATE DATABASE distill_${anna}_preupdate TEMPLATE distill_$anna OWNER distill_$anna;" > /dev/null
compose start "distill-$anna" > /dev/null 2>&1
out="$(bash "$tool" update 2027.01.2 2>&1)"
expect "update refuses while a copy is left" grep -q "distill_${anna}_preupdate exists" <<< "$out"
DISTILL_CONFIRM="$anna" bash "$tool" drop-preupdate "$anna" < /dev/null > /dev/null 2>&1
expect "drop-preupdate removed it" test -z "$(superuser "SELECT datname FROM pg_database WHERE datname = 'distill_${anna}_preupdate'")"

make_release 2027.01.3 "$image"
started="$(date +%s)"
expect "update to a good release" bash "$tool" update 2027.01.3
note "good update took $(( $(date +%s) - started )) s"
expect "server.env names 2027.01.3" grep -q '^DISTILL_VERSION=2027.01.3$' "$work/etc/server.env"
expect "no copy left after the good update" test -z "$(superuser "SELECT datname FROM pg_database WHERE datname LIKE '%\_preupdate'")"
expect "anna's rows survived the good update" test "$(superuser 'SELECT note FROM e2e_marker' "distill_$anna")" = "written before the update"

if (( big_database_mb > 0 )); then
  note "== 8b copy time of a ${big_database_mb} MB database"
  superuser "CREATE DATABASE e2e_big;" > /dev/null
  superuser "CREATE TABLE filler AS SELECT g AS id, repeat(md5(g::text), 30) AS payload FROM generate_series(1, $(( big_database_mb * 1024 * 1024 / 1000 ))) g;" e2e_big > /dev/null
  note "size: $(superuser "SELECT pg_size_pretty(pg_database_size('e2e_big'))")"
  for strategy in WAL_LOG FILE_COPY; do
    wal_before="$(superuser "SELECT pg_current_wal_lsn()")"
    started="$(date +%s%N)"
    superuser "CREATE DATABASE e2e_big_copy TEMPLATE e2e_big STRATEGY $strategy;" > /dev/null
    note "copy with $strategy: $(( ($(date +%s%N) - started) / 1000000 )) ms, WAL written: $(superuser "SELECT pg_size_pretty(pg_wal_lsn_diff(pg_current_wal_lsn(), '$wal_before'))")"
    superuser "DROP DATABASE e2e_big_copy;" > /dev/null
  done
  superuser "DROP DATABASE e2e_big;" > /dev/null
fi

note "== 5b a removed instance's speech key is refused"
expect "remove $bob" bash -c "DISTILL_CONFIRM='$bob' bash '$tool' remove '$bob' --discard < /dev/null > /dev/null 2>&1"
removed_key_status() {
  local status=""
  for _ in $(seq 20); do
    status="$(stt_status "$anna" GET /v1/models < "$work/bob-speech-key")"
    [[ "$status" == 401 ]] && break
    sleep 0.5
  done
  echo "$status"
}
status="$(removed_key_status)"
expect "bob's key after remove: $status" test "$status" = 401
expect "anna's key still lists the models (200)" test "$(stt_key "$anna" | stt_status "$anna" GET /v1/models)" = 200
expect "bob's container is gone" test -z "$(docker ps -aq --filter name="^distill-$bob\$")"
expect "bob's volume is gone" test -z "$(docker volume ls -q --filter name="^${project}_data_${bob}\$")"
expect "bob's networks are gone" test -z "$(docker network ls -q --filter name="^${project}_${bob}_")"
expect "bob's database and role are gone" test "$(superuser "SELECT count(*) FROM pg_database WHERE datname = 'distill_$bob'")$(superuser "SELECT count(*) FROM pg_roles WHERE rolname = 'distill_$bob'")" = 00
expect "bob's pg_hba line and site are gone" bash -c "! grep -q 'distill_$bob' '$work/etc/postgres/hba/pg_hba.conf' && [[ ! -e '$work/etc/caddy/conf/sites/$bob.caddy' ]]"

note "== 9 interruption of anna while carol is created"
note "Compose recreates Caddy when carol's network is added; the e2e client network is no Compose network, so it is attached to the new Caddy again at once; the gap through Caddy below includes that attach (polled every 0.2 s), so it is an upper bound."
( while true; do
    id="$(compose ps -q caddy 2> /dev/null)"
    if [[ -n "$id" ]] && ! grep -q "\"$client_network\"" <<< "$(docker inspect "$id" -f '{{json .NetworkSettings.Networks}}' 2> /dev/null)"; then
      docker network connect --ip "$caddy_client_ip" "$client_network" "$id" > /dev/null 2>&1
    fi
    sleep 0.2
  done ) &
caddy_attacher=$!
anna_api_ip="$(instance_ip "$anna" API_PROXY_IP)"
# shellcheck disable=SC2016
poll_loop() { printf 'while true; do if wget -q -O /dev/null -T 2 %s 2> /dev/null; then state=up; else state=down; fi; echo "$(cut -d" " -f1 /proc/uptime) $state"; sleep 0.5; done' "$1"; }
docker run -d --name "${project}-poll-api" --network "${project}_${anna}_proxy" --label "$own_label" "$caddy_image" \
  sh -c "$(poll_loop "--header 'Host: $anna.$domain' http://$anna_api_ip:8080/api/session")" > /dev/null
docker run -d --name "${project}-poll-caddy" --network "$client_network" --label "$own_label" --add-host "$anna.$domain:$caddy_client_ip" "$caddy_image" \
  sh -c "$(poll_loop "--no-check-certificate https://$anna.$domain/api/session")" > /dev/null
answered() { local _; for _ in $(seq 20); do grep -q ' up$' <<< "$(docker logs "$1" 2> /dev/null)" && return 0; sleep 0.5; done; return 1; }
expect "anna's API answers the poller before create carol" answered "${project}-poll-api"
expect "anna answers through Caddy before create carol" answered "${project}-poll-caddy"
before="$(ids)"
started="$(date +%s)"
out="$(bash "$tool" create "$carol" "$carol.$domain" < /dev/null 2>&1)"; status=$?
expect "create carol ($(( $(date +%s) - started )) s)" test "$status" = 0
[[ $status -eq 0 ]] || note "$out" | tail -n 40
sleep 3
for poller in api caddy; do
  docker logs "${project}-poll-$poller" > "$work/$poller-poll.log" 2> /dev/null
  docker rm -fv "${project}-poll-$poller" > /dev/null 2>&1
done
kill "$caddy_attacher" 2> /dev/null; wait "$caddy_attacher" 2> /dev/null; caddy_attacher=""
note "container ids before: $before"; note "container ids after:  $(ids)"
check_published "after create carol"
poll_summary() {
  awk '/^[0-9]+(\.[0-9]+)? (up|down)$/ { samples++; if (samples == 1) first = $2; final = $2
    if ($2 == "up") { if (seen && $1 - previous > longest) longest = $1 - previous; previous = $1; seen = 1 } }
    END { printf "%d %s %s %.1f\n", samples, first == "" ? "none" : first, final == "" ? "none" : final, longest }' "$1"
}
measure_gap() {
  local samples first final longest
  read -r samples first final longest < <(poll_summary "$2")
  note "longest time between two answers of $1: $longest s ($samples samples, first $first, last $final)"
  expect "$1 answers after create carol ($samples samples)" test "$samples" -ge 10 -a "$final" = up
}
measure_gap "anna's API on her proxy network" "$work/api-poll.log"
measure_gap "anna's /api/session through Caddy (client network, allowed range, 200 only)" "$work/caddy-poll.log"

note "== 10 sixty session calls in a row through the tool's path (open item 3)"
ok=0
for _ in $(seq 60); do bash -c "source '$tool' 2>/dev/null; api_session $anna" > /dev/null 2>&1 && ok=$(( ok + 1 )); done
expect "60 of 60 api_session calls answered ($ok)" test "$ok" = 60

note "== Result: $passed passed, $failed failed"
(( failed == 0 ))
