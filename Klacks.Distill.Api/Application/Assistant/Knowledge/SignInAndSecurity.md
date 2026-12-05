# Sign-in and security

Distill has one owner and one password. The owner sets it on the very first start (12 to 128 characters). There is no e-mail to reset it; a forgotten password is reset on the computer or server where Distill runs (see the README, "Passwort vergessen"). Wrong passwords are braked, and the brake survives a restart: after 5 wrong passwords from one address, that address is refused for 15 minutes, also with the right password. After 10 wrong passwords within 24 hours from anywhere, the password sign-in is locked for everybody for 15 minutes; in the internet mode every further wrong password then locks it again, twice as long, at most 24 hours, until a successful sign-in or the reset script. Changing the password in "My profile" has its own brake per signed-in device, so a lock from outside never blocks it.

Two ways to run Distill (the installation's configuration decides, the owner does not switch it in the settings):

- Local mode (the default): Distill runs on the owner's own computer and answers only there, at 127.0.0.1. This is how it runs today.
- Internet mode: Distill runs on a server behind a reverse proxy with HTTPS, under one public address (for example https://distill.example.ch). It is being prepared and is not open to the public yet. It starts only when its settings are complete and safe: the public address must be https with a full host name only (not localhost), and the network of the proxy must be named and private; otherwise Distill refuses to start and names the missing setting. It answers only under the public host name, uses HTTPS only, trusts the forwarded client address only from the proxy and refuses changes sent from other web pages.

First setup in the internet mode: while no owner exists, the setup also needs a one-time setup code. Distill writes it once to its log and to the file setup-code.txt in its data folder on the server, readable only by the server account. So nobody without access to the server can take over a fresh installation from the internet. The setup page has a field for it. The code stays the same until the setup is done. After 6 wrong codes the setup is blocked for 15 minutes, also for the right code, then it works again; after the setup the file is deleted, and the setup is no longer offered. The file should be left out of backups.

Sign-in log: "My profile", "Security: sign-ins" lists sign-ins (also failed ones), the setup, password changes, sign-outs, locks and server resets, newest first, with time, address, device and browser; attempts refused during a lock are not listed one by one. It holds no password, code or cookie and is kept 180 days. For a sign-in the owner did not make: sign out everywhere and change the password. The assistant cannot read this log.

Signed-in devices: every sign-in is its own session on the server, one per device and browser. A session ends after 48 hours without use and at the latest 7 days after the sign-in; then the owner signs in again. "Sign out" ends only the session of this device. Under "My profile", "Signed-in devices" the owner sees every active session (device, browser, sign-in, last use, address; this device marked) and ends a single one or all of them ("Sign out everywhere"). A password change ends every other session and keeps this one. At most 10 sessions are active; a new sign-in ends the one unused the longest.

External AI tools (MCP) are switched off in the internet mode until their own sign-in over the internet exists; existing keys are silent there and new ones cannot be made.

Planned, not there yet: passkeys (fingerprint or face), a code from an authenticator app together with the password, recovery codes, and a message to the owner at every sign-in or lock. Until these exist the internet mode is not opened to the public, because a password alone must never be enough there. Do not describe these as available.

Never ask the owner for the password or the setup code, and never repeat one.
