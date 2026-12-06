# Sign-in and security

Distill has one owner and one password. The owner sets it on the very first start (12 to 128 characters). There is no e-mail to reset it; a forgotten password is reset on the computer or server where Distill runs (README "Passwort vergessen"; on a server `--reset-owner --confirm`, then restart, see docs/deployment.md). It resets every way in and lifts every lock; notes, mailboxes and every setting stay. What to check afterwards: recovery_way. A code from an authenticator app and recovery codes are a topic of their own (two_factor_sign_in). Wrong passwords are braked, and the brake survives a restart: after 5 wrong passwords from one address, that address is refused for 15 minutes, also with the right password. After 10 wrong passwords within 24 hours from anywhere, the password sign-in is locked for everybody for 15 minutes; in the internet mode every further wrong password then locks it again, twice as long, at most 24 hours, until a successful sign-in or the reset script. Changing the password in "My profile" has its own brake per signed-in device, so a lock from outside never blocks it.

Two ways to run Distill (the installation's configuration decides, not a setting):

- Local mode (the default): Distill runs on the owner's own computer and answers only there, at 127.0.0.1.
- Internet mode: Distill runs on a server behind a reverse proxy with HTTPS, under one public address. It is being prepared and not opened to the public until the final check of the server is done. It refuses to start until its settings are complete and safe (https address with a full host name, a named private proxy network) and names the missing setting. It answers only under that host name, trusts the forwarded client address only from the proxy and refuses changes sent from other web pages. It also refuses more than 30 sign-in requests per minute from one address (a flood brake, not a lock). An encrypted database copy is made nightly and kept 14 days.

First setup in the internet mode: while no owner exists, the setup also needs a one-time setup code, which Distill writes once to its log and to the file setup-code.txt in its data folder on the server, readable only by the server account, so nobody without access to the server can take over a fresh installation. After 6 wrong codes the setup is blocked for 15 minutes, also for the right code. After the setup the file is deleted. The file should be left out of backups.

Sign-in log: "My profile", "Security: sign-ins" lists sign-ins (also failed ones), the setup, password changes, sign-outs, locks and server resets, newest first, with time, address, device and browser. It holds no password, code or cookie and is kept 180 days. For a sign-in the owner did not make: sign out everywhere and change the password. The assistant cannot read this log.

Signed-in devices: every sign-in is its own session, one per device and browser. A session ends after 48 hours without use and at the latest 7 days after the sign-in. "Sign out" ends only the session of this device. Under "My profile", "Signed-in devices" the owner sees every active session and ends one or all of them ("Sign out everywhere"). A password change ends every other session and keeps this one. At most 10 sessions are active; a new sign-in ends the one unused the longest.

External AI tools (MCP) are switched off in the internet mode: existing keys are silent there, new ones cannot be made.

Passkeys (fingerprint, face or device PIN) are the main way in on a server and a topic of their own (passkeys). A Telegram message at every sign-in, change of a way in and lock is a topic of its own (security_alerts).

Never ask the owner for the password or the setup code, and never repeat one.