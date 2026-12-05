# Running Distill on a server (native installation)

Delivery L5 of the login design (`docs/superpowers/specs/2026-12-02-klacks-distill-internet-login-design.md` in the Klacks super
repository). Owner decision 2026-12-05: **native installation, no Docker.** Distill, Klacks.Stt, PostgreSQL and Caddy run as systemd
services on one Ubuntu 26.04 server; the server never builds anything (no SDK, no Node, no Go there). Until gate L7 Caddy lets
**only the owner's address** through; everyone else gets 403.

## Layout

| What | Where | Owner, mode |
|---|---|---|
| Releases (API with UI in `wwwroot`, WhatsApp helper, Klacks.Stt) | `/opt/distill/releases/distill-<date>-<time>-<commit>` | root, read-only for the services |
| Active release | `/opt/distill/current` (symlink, switched in one rename) | root |
| API data: key ring, `setup-code.txt`, helper stores | `/var/lib/distill` (`keyring/`, `helpers/`) | `distill`, 0700 |
| Speech models | `/var/lib/distill-stt/models` | `distill-stt`, 0700 |
| Settings and secrets | `/etc/distill/distill.env` (root:distill 0640), `/etc/distill/stt.env` (root:distill-stt 0640) | root |
| Key ring certificate | `/etc/distill/keyring-certificate.pfx` (root:distill 0640), password in `distill.env` | root |
| Backups | `/srv/distill/backups/distill-<kind>-<time>.dump.age` | root, 0700 |
| Backup public key | `/etc/distill/backup-recipient.txt` | root |
| Caddy | `/etc/caddy/Caddyfile`, allowlist `/etc/caddy/distill-allowlist.caddy` | root |

Services: `distill-api` (user `distill`, `127.0.0.1:5080` only, `ProtectSystem=strict`, `ProtectHome`, `NoNewPrivileges`,
`PrivateTmp`, writes only `/var/lib/distill`, `MemoryMax=2G`), `distill-stt` (user `distill-stt`, `127.0.0.1:5095` only, with its key,
4 threads, `MemoryMax=3G`), `postgresql@19-main` (local socket and `localhost` only; Distill connects over the socket with peer
authentication, there is no database password), `caddy` (80/443, the only public ports), `distill-backup.timer` (nightly). Docker is
installed on the server but stopped and disabled; it is not used.

Distill runs in the internet mode: `Distill__Deployment__Mode=Internet`, `PublicOrigin=https://<host>`,
`TrustedProxyNetwork=127.0.0.1/32` (Caddy on the same server; accepted only because the API listens on loopback alone, see
`docs/api.md`, "Deployment mode"), `Security__KeyRingPath=/var/lib/distill/keyring` with the certificate. The WhatsApp helper is a
child process of the API and runs in its sandbox; its path and SHA-256 come from the release (`release.env`).

## First installation

1. DNS: A and AAAA of the host name point to the server. UFW allows 22, 80, 443.
2. Copy the `deploy` folder to the server and run, as root:
   `bash deploy/server-setup.sh distill.klacks-software.ch 19`
   It adds the PGDG and Caddy package sources (unattended-upgrades covers them too), installs PostgreSQL 19, Caddy,
   `aspnetcore-runtime-10.0` and `age`, creates users, folders, the database, the settings with a generated speech key, the key ring
   certificate and the backup key pair, installs the units and the Caddyfile with an **empty** allowlist, and disables Docker. It never
   overwrites an existing secret.
3. Store in the password manager, then delete from the server: `/root/distill-backup-identity.txt` (the private backup key). Store
   also a copy of `/etc/distill/keyring-certificate.pfx` and the line `Security__KeyRingCertificatePassword` of
   `/etc/distill/distill.env` (never in the same place as the backups).
4. Deploy a release from the development PC (next section).
5. Install the speech models once (Supertonic is under the BigScience OpenRAIL-M licence; the owner accepts it by installing):
   ```
   key=$(sed -n 's/^Stt__ApiKey=//p' /etc/distill/stt.env)
   curl -fsS -X POST -H "Authorization: Bearer $key" http://127.0.0.1:5095/v1/models/parakeet-tdt-0.6b-v3-int8
   curl -fsS -X POST -H "Authorization: Bearer $key" http://127.0.0.1:5095/v1/models/supertonic-3-int8
   unset key
   ```
6. First setup: the setup code is written once to the journal (`journalctl -u distill-api`) and to
   **`/var/lib/distill/setup-code.txt`** (0600, user `distill`). Open `https://<host>` from an allowed address, enter the code, set
   the password and the authenticator, note the recovery codes.

## Deploying a release (update)

From the development PC (PowerShell 7), in the Distill repository:

```
pwsh deploy/deploy.ps1                 # builds HEAD
pwsh deploy/deploy.ps1 -Ref origin/main
pwsh deploy/deploy.ps1 -SkipInstall    # only build and fetch the archive
```

The script bundles the commit (`git bundle`, also for local branches), builds on the Hostinger runner under
`/srv/klacks-ci/heavy.lock` in `/srv/klacks-ci/work/distill-release` (`deploy/build-release.sh`: UI production build, `dotnet publish`
linux-x64 framework-dependent, the WhatsApp helper with the Go toolchain pinned in `Klacks.Distill.Helpers/go.mod` and its official
SHA-256, Klacks.Stt at the tag in `deploy/stt-version`), copies the archive to this PC (`%USERPROFILE%\Klacks.Distill.Releases`, the
last 3 are kept) and from there to the server. The runner never gets the server's key. On the server `distill-install-release`
checks the SHA-256, **writes an encrypted dump first**, unpacks into a new release folder, writes `release.env`, switches `current`,
restarts `distill-stt` and `distill-api` and checks both on 127.0.0.1 (the API with the public `Host` header, otherwise the host filter
answers 400). A failed check switches back to the previous release. The three newest releases stay.

Rollback by hand: `distill-install-release --rollback` (the newest other release). A database migration is not rolled back; restore
the pre-deploy dump for that (see "Restore").

## Allowing the owner's address (until gate L7)

Edit `/etc/caddy/distill-allowlist.caddy` (format: `deploy/caddy-allowlist.caddy.example`): one `remote_ip` line with the owner's
IPv4 address as `/32` and his IPv6 prefix (`/64` or the prefix of his provider), and the `handle` block. Then:

```
caddy validate --config /etc/caddy/Caddyfile && systemctl reload caddy
```

An empty file (comments only) means every client gets 403. Use `remote_ip`, never `client_ip`. **Opening Distill for everybody**
(removing the allowlist so that every address reaches the `handle` with the upstream) happens only after gate L7 and the owner's
release; not before.

## Resetting every way in

```
distill-reset-owner            # only says whether an owner exists, and which database it would touch
distill-reset-owner --confirm  # removes password, authenticator, recovery codes, sessions; lifts every lock
systemctl restart distill-api  # the start writes a new setup code to the journal and /var/lib/distill/setup-code.txt
```

It runs the API's own command `--reset-owner` as the service user with the service's environment. Notes, mailboxes and settings stay.

## Backups and restore

- Nightly at about 02:30 UTC (`distill-backup.timer`) and before every deployment: `pg_dump` (custom format) encrypted with `age` to
  the public key in `/etc/distill/backup-recipient.txt`, written to a temporary name and renamed when complete, 14 days kept. The
  server cannot open its own dumps. The key ring certificate and `setup-code.txt` are files, never part of a dump.
- Fetch daily to the owner's PC: `deploy/fetch-backup.ps1` (newest dump only, size checked, 60 days kept locally in
  `%USERPROFILE%\Klacks.Distill.Backups`). Register it as a scheduled task (not done automatically):
  ```
  $action  = New-ScheduledTaskAction -Execute 'pwsh.exe' -Argument '-NoProfile -File "C:\SourceCode\Klacks.Distill\deploy\fetch-backup.ps1"'
  $trigger = New-ScheduledTaskTrigger -Daily -At 09:00
  Register-ScheduledTask -TaskName 'Distill backup fetch' -Action $action -Trigger $trigger -Settings (New-ScheduledTaskSettingsSet -StartWhenAvailable)
  ```
- Restore (on the server, as root, with the private key brought from the password manager into a temporary file):
  ```
  systemctl stop distill-api
  age --decrypt --identity /root/identity.txt /srv/distill/backups/<file>.dump.age > /root/restore.dump
  runuser -u postgres -- pg_restore --clean --if-exists --no-owner --role=distill --dbname=distill /root/restore.dump
  shred -u /root/identity.txt /root/restore.dump
  systemctl start distill-api
  ```
  The stored secrets of a restored database open only with the same key ring folder and certificate.

## Certificate of the key ring

`deploy/create-keyring-certificate.sh` (run by `server-setup.sh`) makes a self-signed RSA 4096 certificate (20 years; Data Protection
does not check the period), PKCS#12 with a random password, and writes path and password into `distill.env`. It never replaces an
existing certificate: a new one would leave every stored secret (mailbox passwords, provider keys, authenticator) unreadable.
Distill does not start in the internet mode without it, or with a key in the key ring folder that no certificate protects.

## Measuring speech

On the server (inside, with the key):

```
key=$(sed -n 's/^Stt__ApiKey=//p' /etc/distill/stt.env)
time curl -fsS -o /tmp/s.wav -H "Authorization: Bearer $key" -H 'Content-Type: application/json' \
  -d '{"input":"Guten Morgen, hier ist deine Zusammenfassung.","voice":"supertonic:F1","language":"de"}' http://127.0.0.1:5095/v1/audio/speech
time curl -fsS -H "Authorization: Bearer $key" -F file=@/tmp/s.wav -F language=de http://127.0.0.1:5095/v1/audio/transcriptions
unset key
```

The first call after a start or after `Stt:IdleUnloadSeconds` (300 s) also loads the model; measure twice.

## Checking from outside

From any computer that is not on the allowlist: `curl -sS -o /dev/null -w '%{http_code}\n' https://<host>/` gives 403 (also with
`-4`, `-6` and against the bare addresses, where no certificate matches). On the server `ss -tlnp` shows only 22, 80 and 443 on
public addresses; 5080, 5095, 5432 and 2019 (Caddy admin) listen on loopback only.
