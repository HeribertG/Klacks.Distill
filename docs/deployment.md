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
| Backups | `/srv/distill/backups/distill-<kind>-<time>.dump.age` and `.keyring.tar.age` | root, group `distill-fetch` read-only (0750/0640) |
| Backup fetch (SSH, read-only) | user `distill-fetch`, `/var/lib/distill-fetch/.ssh/authorized_keys` (root-owned), forced command `/usr/local/sbin/distill-fetch-serve` | root |
| Backup public key | `/etc/distill/backup-recipient.txt` | root |
| Caddy | `/etc/caddy/Caddyfile`, allowlist `/etc/caddy/distill-allowlist.caddy`, admin socket `/var/lib/caddy/admin.sock` (caddy, 0600) | root |

Services: `distill-api` (user `distill`, the unix socket `/run/distill/api.sock` only and no TCP port; the primary group of the
service is `distill-proxy` (`distill` stays a supplementary group), whose only other member is `caddy`, so `/run/distill` (`0750`) and
the socket belong to it, and Distill gives the socket `0660` once it listens: only Caddy, Distill and root can open it; `ProtectSystem=strict`, `ProtectHome`, `NoNewPrivileges`,
`PrivateTmp`, `SystemCallFilter=@system-service`, `ProtectProc=invisible`, writes only `/var/lib/distill`, `MemoryMax=2G`),
`distill-stt` (user `distill-stt`, `127.0.0.1:5095` only, with its key, 4 threads, the same sandbox, `MemoryMax=3G`),
`postgresql@19-main` (unix socket only: `listen_addresses = ''`, no TCP port at all; Distill connects over the socket with peer
authentication, there is no database password), `caddy` (80/443 TCP, the only public ports; HTTP/3 is off and UDP 443 is closed in
UFW; its admin API is a unix socket only the caddy user can open, so no other process on the server can change the proxy),
`distill-backup.timer` (nightly). Docker is installed on the server but stopped and disabled; it is not used.

Distill runs in the internet mode: `Distill__Deployment__Mode=Internet`, `PublicOrigin=https://<host>`,
no `TrustedProxyNetwork` (Caddy on the same server reaches the API over the unix socket, which is the trusted proxy; `Urls` is set
in the unit; see `docs/api.md`, "Deployment mode"; loopback is no longer trusted), `Security__KeyRingPath=/var/lib/distill/keyring` with the certificate. The WhatsApp helper is a
child process of the API and runs in its sandbox; its path and SHA-256 come from the release (`release.env`).

## First installation

**SSH keys on Windows:** every private key this guide creates or uses (the server key `-ServerKey`, the runner key, the backup
fetch key) must be readable by your own Windows user only, otherwise the Windows OpenSSH refuses it with
"UNPROTECTED PRIVATE KEY FILE" and the connection fails. Right after creating or copying a key, run once:

```
icacls <key> /inheritance:r /grant:r "%USERNAME%:R"      # cmd
icacls <key> /inheritance:r /grant:r "$($env:USERNAME):R"  # PowerShell
```

(`deploy.ps1` and `fetch-backup.ps1` prefer the OpenSSH of Git for Windows, which does not check the ACL; a plain `ssh` or `scp`
of Windows does, and so do both scripts on a PC without Git for Windows.)

1. DNS: A and AAAA of the host name point to the server. UFW allows 22/tcp, 80/tcp and 443/tcp (no 443/udp: HTTP/3 is off).
2. Copy the `deploy` folder to the server and run, as root:
   `bash deploy/server-setup.sh distill.klacks-software.ch 19`
   It adds the PGDG and Caddy package sources (unattended-upgrades covers them too), installs PostgreSQL 19, Caddy,
   `aspnetcore-runtime-10.0` and `age`, creates users, folders, the database, the settings with a generated speech key, the key ring
   certificate and the backup key pair, installs the units and the Caddyfile with an **empty** allowlist, and disables Docker. It never
   overwrites an existing secret.
3. Store in the password manager: `/root/distill-backup-identity.txt` (the private backup key); **only after it is stored**, delete it
   on the server with `shred -u /root/distill-backup-identity.txt` (until then the server can open its own backups). Store
   also a copy of `/etc/distill/keyring-certificate.pfx` and the line `Security__KeyRingCertificatePassword` of
   `/etc/distill/distill.env` (never in the same place as the backups).
4. Deploy a release from the development PC (next section). While no account exists, its last lines show the **setup link**
   (`https://<host>/setup#code=XXXX-XXXX-XXXX-XXXX`); keep it for step 6. **Agents and automation** deploy with
   `deploy.ps1 -HideSetupLink`: their output is logged, so the install then only names `sudo distill-setup-link`.
   Authorise the backup fetch key of the owner's PC (made there once with
   `ssh-keygen -t ed25519 -N "" -C distill-fetch -f C:\SourceCode\Hetzner\distill_fetch_ed25519`, then the key protection at the top of this section):
   copy only the `.pub` file to the server and write, as root,
   `printf 'restrict,command="/usr/local/sbin/distill-fetch-serve" %s\n' "$(cat fetch.pub)" > /var/lib/distill-fetch/.ssh/authorized_keys`.
5. Speech models: **nothing to do** (owner decision 2026-12-09). After its start Distill asks Klacks.Stt which models it has and has
   it download the missing ones (Parakeet first, then Supertonic), with its own key; without internet or while Klacks.Stt is not up
   yet it tries again by itself (30 seconds, doubling up to 6 hours; a restart of `distill-api` tries at once). The first download takes a few minutes; meanwhile the UI
   says "Sprachmodelle werden geladen …". `journalctl -u distill-api` shows "Installing the speech model …" and "… is installed".
   Running Distill with speech means using the models under their licences: Parakeet TDT 0.6B v3 (NVIDIA, CC-BY-4.0) and
   Supertonic 3 (Supertone, BigScience OpenRAIL-M, with use-based restrictions); the UI lists both on the page of third-party
   licences. Fallback by hand (for example to install before the first start of the API):
   ```
   key=$(sed -n 's/^Stt__ApiKey=//p' /etc/distill/stt.env)
   curl -fsS -X POST -H "Authorization: Bearer $key" http://127.0.0.1:5095/v1/models/parakeet-tdt-0.6b-v3-int8
   curl -fsS -X POST -H "Authorization: Bearer $key" http://127.0.0.1:5095/v1/models/supertonic-3-int8
   unset key
   ```
6. First setup: open the setup link from step 4 from an allowed address. The page takes the one-time setup code from the link
   (the part after `#` never reaches the server, so it is in no Caddy or API log), removes it from the address bar and asks only for
   the password, then for one second way, a passkey (recommended; Windows or the browser opens its own window, on a PC without a
   fingerprint reader the phone works by QR code) or the authenticator app, and shows the recovery codes. The other way can be
   added later in "Mein Profil". A browser without passkey support is offered only the app. Lost the link? `sudo distill-setup-link` on the server shows it again (it
   reads `PublicOrigin` and `SetupCodePath` from `/etc/distill/distill.env`, default **`/var/lib/distill/setup-code.txt`**, 0600, user
   `distill`, and first asks the API over its socket whether the setup is still open, so it never shows a dead link). Opening the link
   checks the code silently (`POST /api/session/setup/code`) and goes straight on to the password; the code window appears only when
   the link brought no code or a wrong one, and then tells the user to open the setup link again (the server command is only a small
   hint for administrators). The code is never written to the journal; the
   journal only says that the setup is open and names `distill-setup-link`. Without the code file the command says whether Distill is
   set up already, not running (`systemctl status distill-api`), or needs a restart (after `distill-reset-owner`).
   **Servers prepared before 2026-12-06:** run `bash deploy/server-setup.sh <host>` once more (it never overwrites a secret); it
   installs `distill-setup-link` and the `distill-install-release` that calls it.
   A restart of Distill before the setup (a reboot, another deploy) **keeps** the code: the start reuses the code still in the file
   (and sets the file back to 0600), so the link from the installation stays valid until the setup is done, for at most **7 days**
   (`SetupCodeRules.MaxAgeDays`). The age counts from the file's last write time, which Distill sets when it writes a new code and
   never touches for a kept one, so a restart keeps the age too. An older code is replaced at the next start, the next setup step and
   the next read of the session state; `sudo distill-setup-link` asks that state first, so it always shows the current link (after
   7 days a new one: open the link it shows, not the old one). A missing or damaged file also makes a new code, and
   `distill-reset-owner --confirm` deletes the file, so the next start after a reset makes a new one with a new age. The count of
   wrong codes lives in memory: a restart lifts a running block, the code stays.

## Deploying a release (update)

From the development PC (PowerShell 7), in the Distill repository:

```
pwsh deploy/deploy.ps1                 # builds HEAD
pwsh deploy/deploy.ps1 -Ref origin/main
pwsh deploy/deploy.ps1 -SkipInstall    # only build and fetch the archive
pwsh deploy/deploy.ps1 -HideSetupLink  # agents/automation: never print the setup link
```

The script bundles the commit (`git bundle`, also for local branches), takes `deploy/build-release.sh` from that commit, builds on the Hostinger runner under
`/srv/klacks-ci/heavy.lock` in `/srv/klacks-ci/work/distill-release` (`deploy/build-release.sh`: UI production build, `dotnet publish`
linux-x64 framework-dependent, the WhatsApp helper with the Go toolchain pinned in `Klacks.Distill.Helpers/go.mod` and its official
SHA-256, Klacks.Stt at the tag in `deploy/stt-version`, and the channel vault's browser extension packed as
`api/vault-extension/distill-vault-extension.zip`, its SHA-256 in `RELEASE`), copies the archive to this PC (`%USERPROFILE%\Klacks.Distill.Releases`, the
last 3 are kept) and from there to the server. The runner never gets the server's key. The runner is still a trust boundary: the checksum and the commit line in `RELEASE` come from it too, so they catch
mistakes, not a compromised runner (whoever controls the runner can ship code that runs on the server). On the server `distill-install-release`
checks the SHA-256, **writes an encrypted dump first**, unpacks into a new release folder, writes `release.env`, switches `current`,
restarts `distill-stt` and `distill-api` and checks both (Stt on 127.0.0.1, the API as the user `caddy` with `curl --unix-socket
/run/distill/api.sock` and the public `Host` header, otherwise the host filter answers 400). A failed check switches back to the previous release. The three newest releases stay.

Rollback by hand: `distill-install-release --rollback` (the newest other release). A release from before the unix socket (2026-12-05) does not start with the later settings, and a later one not with the earlier: switching across that change
needs the unit `/etc/systemd/system/distill-api.service`, `/etc/distill/distill.env` (with `TrustedProxyNetwork=127.0.0.1/32`, which only a release from before the unix socket needs; every
current release refuses to start with it), the
Caddyfile and `/usr/local/sbin/distill-install-release` of the same time restored first (`systemctl daemon-reload`, `systemctl restart
caddy`), then `--rollback`. A database migration is not rolled back; restore
the pre-deploy dump for that (see "Restore").

## Supply chain of a release

- Klacks.Stt: the tag `v<deploy/stt-version>` must be exactly the commit in `deploy/stt-commit`; a moved tag stops the build.
- UI: `npm ci --ignore-scripts` from the lock file (no install script of a dependency runs on the runner).
- Vault extension: the same, `npm ci --ignore-scripts` in `Klacks.Distill.Extension`, then `npm run build`; the built folder is packed
  with `python3` (zipfile) next to the API, outside `wwwroot`. The owner downloads it in the settings (`GET /api/vault/extension`, owner
  session only); a release from before this change has no zip, and the route answers 404 after a rollback to it.
- Go: the toolchain pinned in `go.mod` is checked against the SHA-256 that go.dev lists for it at download time; this trusts go.dev
  (TLS), it is not a hash pinned in the repository.
- `deploy.ps1` accepts only a release file name `distill-<date>-<time>-<commit10>.tar.gz` of the commit it sent, checks the SHA-256
  after the copy and that `RELEASE` in the archive names that commit.
- Signal helper `distill-sm`: not built by `build-release.sh`. The workflow `sm-build` builds it twice per target and, with
  `release_tag`, puts the identical binaries, `SHA256SUMS` and `THIRD-PARTY-NOTICES.txt` into a release draft.
  `deploy/distill-sm.pin` names that tag and the SHA-256 of `distill-sm-linux-amd64` and of the notices. `deploy.ps1` downloads both
  with the owner's `gh` (a draft is enough), checks them against the pin of the commit it builds and sends them to the runner;
  `build-release.sh` checks them again, puts them into `helpers/` (`distill-sm`, `THIRD-PARTY-NOTICES-distill-sm.txt`) and
  names tag and hash in `RELEASE`; `distill-install-release` checks the hash and writes `Helpers__Signal__Path` and
  `Helpers__Signal__Sha256` into `release.env`. Only the check on this PC binds the binary to the pin; the checks on the runner
  and the server catch transfer and packing mistakes. Never delete or replace a release that a pin names: a commit with that pin
  can then no longer be built (the deploy stops). A new helper version: new draft in `sm-build`, then a new pin (see
  `Klacks.Distill.Helpers/docs/bump.md`). A commit from before `deploy/distill-sm.pin` (2026-12-07) builds without the Signal
  helper.
  **Servers whose `distill-install-release` is older than 2026-12-07** do not write the Signal lines (the helper stays off):
  run `bash deploy/server-setup.sh <host>` once more, as for the setup link.
  The pin also names `sums-sha256` (the SHA-256 of `SHA256SUMS` of that release); `deploy.ps1` and `build-release.sh` ignore it,
  Distill uses it for «Hilfsprogramm einspielen». The server sets `Helpers__Signal__Path`, so the command is not offered there; the
  server stays on the pinned helper of its release.
- «Hilfsprogramm einspielen» (own PC or server without `Helpers:Signal:Path`): `POST /api/linked-device-helpers/signal/install`
  downloads the Signal helper for the running OS/architecture from the GitHub release into `<HelperDataPath>/bin/<tag>/` (next to
  it `THIRD-PARTY-NOTICES.txt`). Trust: the pinned tag through `sums-sha256` of the pin compiled into Distill; every newer tag
  through `manifest.json` + `manifest.json.sig`, signed in CI with the secret `DISTILL_SM_SIGNING_KEY` of the GitHub environment
  `distill-sm-signing` (runs of `main` only, each approved by the owner; ECDSA P-256) and checked
  with the public key `deploy/distill-sm-signing.pub` compiled into Distill. While that file is empty (before the owner ran
  `scripts/new-sm-signing-key.ps1`), only the pinned tag can be installed. Never older than the installed release or the pin.
  Outgoing: `api.github.com` (release list, at most daily, no credentials), `github.com` and its release download hosts; no proxy (`Helpers:HttpsProxy` is passed only to the helpers: Distill's download
  refuses private addresses at connect time, which a proxy in the own network would be).
- Mail servers and AI providers in a private network (since 2026-12-11): in the internet mode Distill connects to a mail server
  (IMAP) and to the stored endpoint of an AI provider on the internet. An address on the server itself or in a private network
  is refused **unless the owner approved it** in the settings, section "Konten", card "Freigegebene private Ziele"
  (`docs/api.md`, "Approved private destinations"). The list is empty after an installation, so a mail server in the office
  network, Proton Mail Bridge or an Ollama on the server work only after their address is approved there: a private address or
  network (10/8, 172.16/12, 192.168/16, 100.64/10, fc00::/7), with a port if wanted; an address of the server itself (127.0.0.1,
  ::1, an own interface address) only as a single address **with** its port, so that an approved Ollama (127.0.0.1, port 11434)
  does not open another service on the server's own addresses. This cap covers loopback and the addresses of the machine or
  container Distill itself runs in. In a Docker or company-server installation it also covers the container's own network: the
  neighbouring containers (the database, the speech service, the reverse proxy) and the host as gateway are reached only through
  an entry for that single address with its port, never through a network entry. So in a plain Docker installation an Ollama on
  the Docker host is approved as the gateway address with port 11434 (on a company server the host stays unreachable from an
  instance whatever is approved, see the egress rules), and approving the office network does not open the database beside Distill. Only the
  gateway address of the container network is capped this way: the host's own address in the office network is an ordinary
  address of that network, so an approved office network also reaches host services that listen there. With host
  networking the same holds for every host in the host's private networks. The server's own public address (when it is on a
  network interface of the machine or container Distill runs in: not when the cloud maps it from outside, and not the host's
  address seen from a container without host networking) is refused too until it is approved with its port: a connection to
  it stays on the server. A mail server on the same machine therefore needs its address approved with port 993. Link-local addresses (169.254/16 with the cloud metadata service,
  fe80::/10) can never be approved. A change needs a fresh sign-in, is written to the sign-in log and reported to the owner's
  notification recipient; it applies at once.
- Outgoing proxy for the AI calls: the AI clients follow `HTTPS_PROXY`, `HTTP_PROXY`, `ALL_PROXY` and `NO_PROXY` of the service's
  environment (`/etc/distill/distill.env`; read once at start, so restart the service after a change). The proxy itself may have
  a private address and needs no approval: it is the operator's configuration. What Distill checks with a proxy: it resolves the
  destination of every AI request itself and refuses a private address that is not approved before anything is sent to the
  proxy. What it cannot check: the proxy resolves the name again and opens the connection itself, so a name that the proxy
  resolves differently than the server (split DNS, a name only the proxy knows) goes where the proxy sends it. Whoever needs
  that last check sets it in the proxy's own rules (no private destinations, or only the approved ones). An approved private
  destination also follows the proxy configuration: unless `NO_PROXY` names it, the request goes to the proxy, and the proxy
  connects from its own place (an approved `127.0.0.1` would then be the proxy's own machine, not this server). List every
  approved private destination that Distill must reach directly in `NO_PROXY`. The provider discovery follows the proxy too;
  it never reaches a private address, approved or not, and refuses a name the server itself cannot resolve (so on a server
  whose own DNS resolves no public names it finds nothing, and providers are added by hand). Mail (IMAP), the
  Mastodon, Discourse and Misskey clients, the Telegram bot client and the helper download never use a proxy.
- After removing an approval, an AI connection that is already open can still be reused for up to two minutes; a new connection
  is refused at once.
- Channel vault: a pairing code that waits while the service restarts (also by a deploy) stops working; the owner makes a new one
  (the code is stored as a keyed hash whose key lives only in the memory of the running service).

## Allowing the owner's address (until gate L7)

Edit `/etc/caddy/distill-allowlist.caddy` (format: `deploy/caddy-allowlist.caddy.example`): one `remote_ip` line with the owner's
IPv4 address as `/32` and his IPv6 prefix (`/64` or the prefix of his provider), and the `handle` block. Then:

```
caddy validate --config /etc/caddy/Caddyfile && systemctl reload caddy
```

`systemctl reload caddy` runs `caddy reload` as the caddy user over the admin socket. When the admin address itself changes (as
with the move from `localhost:2019` to the socket), use `systemctl restart caddy` once instead.

An empty file (comments only) means every client gets 403. Use `remote_ip`, never `client_ip`. **Opening Distill for everybody**
(removing the allowlist so that every address reaches the `handle` with the upstream) happens only after gate L7 and the owner's
release; not before.

## Resetting every way in

```
distill-reset-owner            # only says whether an owner exists, and which database it would touch
distill-reset-owner --confirm  # removes password, authenticator, recovery codes, passkeys, sessions, MCP tokens, announced changes; lifts every lock
distill-reset-owner --confirm --clear-recipient  # the same, and removes the notification recipient (bot and paired chat)
systemctl restart distill-api  # --confirm deleted the old setup code file; the start writes a new code to /var/lib/distill/setup-code.txt
distill-setup-link             # shows the new setup link
```

It runs the API's own command `--reset-owner` as the service user with the service's environment. Notes, mailboxes and **every
setting stay**, also those a stranger who was signed in may have changed. After the new setup check: the notification recipient
(Settings, "Notifications"; a stranger's bot would receive every later alert, so after a takeover use `--clear-recipient`, which
removes it before the reset is logged, and pair your own again), the AI providers and their addresses (Settings, "AI"; an address
of a stranger receives the notes), the accounts and the MCP settings. In the internet mode the link address of the messages is
always the public origin; in the local mode it is the address Distill listens on; the web UI has no field for it.

A sign-in with a recovery code is restricted (see "Recovery restriction" in `docs/api.md`): it can add a passkey, but it can change
the password, the authenticator, the recovery codes or remove a passkey only 48 hours after announcing it, and it cannot touch the
recipient, the AI providers, MCP or the other sessions. A sign-in with an older passkey or with the password and an app code cancels
every announcement and then shows, in that session only, what it cancelled until the owner confirms it; a session that was already open shows them in a banner with "Das war ich nicht, alle abbrechen"; without any session
the page `/cancel-changes`, linked from every announcement and reminder alert, cancels with a current app code (the sign-in page has no
such button since 2026-12-11). Reminders come 24 hours after an announcement and 2 hours before its wait ends. Only when the owner has neither a passkey nor the app is the reset above the way back. An owner who set up with a passkey has no
app: he cancels by signing in with that passkey, and the last passkey cannot be removed while no app is connected (409).

## Backups and restore

- Nightly at about 02:30 UTC (`distill-backup.timer`) and before every deployment: `pg_dump` (custom format) encrypted with `age` to
  the public key in `/etc/distill/backup-recipient.txt`, written to a temporary name and renamed when complete, 14 days kept. Next
  to each dump the key ring folder goes into `<name>.keyring.tar.age` (same key). Once the private key is gone from the server, the
  server cannot open its own backups. The key ring certificate, its password and `setup-code.txt` are never part of a backup.
- Fetch daily to the owner's PC: `deploy/fetch-backup.ps1` as the server user `distill-fetch` (its key can only run
  `distill-fetch-serve`: `newest`, `dump <name>`, `keyring <name>`; no shell, no forwarding, no write access), newest backup only,
  sizes checked, 60 days kept locally in `%USERPROFILE%\Klacks.Distill.Backups`. Register it as a scheduled task (not done automatically):
  ```
  $action  = New-ScheduledTaskAction -Execute 'pwsh.exe' -Argument '-NoProfile -File "C:\SourceCode\Klacks.Distill\deploy\fetch-backup.ps1"'
  $trigger = New-ScheduledTaskTrigger -Daily -At 09:00
  Register-ScheduledTask -TaskName 'Distill backup fetch' -Action $action -Trigger $trigger -Settings (New-ScheduledTaskSettingsSet -StartWhenAvailable)
  ```
- Restore (on the server, as root, with the private key brought from the password manager into a temporary file):
  ```
  systemctl stop distill-api
  age --decrypt --identity /root/identity.txt /srv/distill/backups/<name>.dump.age > /root/restore.dump
  runuser -u postgres -- pg_restore --clean --if-exists --no-owner --role=distill --dbname=distill /root/restore.dump
  rm -rf /var/lib/distill/keyring
  age --decrypt --identity /root/identity.txt /srv/distill/backups/<name>.keyring.tar.age | tar -xf - -C /var/lib/distill
  chown -R distill:distill /var/lib/distill/keyring
  shred -u /root/identity.txt /root/restore.dump
  systemctl start distill-api
  ```
  The stored secrets of a restored database open only with the key ring of the same backup and the certificate (on a new server from
  the password manager: `/etc/distill/keyring-certificate.pfx` and its password line in `distill.env`).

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
public addresses (TCP; no UDP 443); 5095 (Stt) listens on loopback only and the API on no TCP port at all; the API, PostgreSQL and
the Caddy admin API listen on unix sockets only. Through the socket:
`curl -sS -o /dev/null -w '%{http_code}\n' --unix-socket /run/distill/api.sock -H 'Host: <host>' http://distill/api/session` gives 200 as
root or as `caddy` (`runuser -u caddy -- curl ...`) and "Permission denied" for any other user (`runuser -u distill-stt -- curl ...`).
