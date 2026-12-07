# Two-factor sign-in: authenticator app and recovery codes

Distill can ask for a 6-digit code from an authenticator app (any app for time-based codes, for example Google Authenticator, Microsoft Authenticator, Aegis or 2FAS) together with the password. In the local mode it is optional. In the internet mode the setup asks after the password for one second way, a passkey (recommended, see passkeys) or this app; the other can be added later. Distill refuses to start in the internet mode while the owner has neither.

Setting it up: "My profile", under "Sign-in and security", "Authenticator app". Distill shows a QR code and the key to type in by hand; the app is connected only after the owner enters one code from it (10 minutes, at most 5 tries, then start again). Then Distill shows 10 recovery codes once: copy or download them and keep them apart from the phone. Distill stores the key encrypted and the recovery codes only as hashes; it can never show them again. Connecting or replacing the app ends every other signed-in session. Replacing an app that is already connected, and taking new recovery codes, also ask for a current code of the app in use, except after a sign-in with a recovery code (lost phone); once that session has connected a new app, it needs the code like any other.

Signing in: password and the current code are sent together, and the answer never says which one was wrong. A code is valid 30 seconds and is also accepted from the step just before or after, so a clock a little off still works; the same code is never accepted twice. Without the phone: "Use a recovery code" instead of the app code. Each recovery code works once. Recovery codes have their own brake: after 5 wrong attempts from one address, that address is refused for 15 minutes; after 10 wrong recovery codes behind the right password within 24 hours, signing in with recovery codes is locked for 1 hour. A wrong password never counts there, so somebody guessing passwords cannot lock the owner out of the recovery way.

The setup with a passkey also shows the 10 recovery codes; such an owner sees them and can renew them under "Authenticator app" without connecting the app.

Lost phone: sign in with a recovery code, then connect the app again and take new recovery codes. New recovery codes make every earlier one useless. With no phone and no recovery code left, the reset on the server (README, "Passwort vergessen") removes the password, the app connection and the recovery codes together.

Confirming again: changing the password, the authenticator app, new recovery codes, ending sessions, the keys for external AI tools and the notification settings need a sign-in within the last 15 minutes. Otherwise Distill asks for the password and the app code (without the app: the passkey) once more and keeps the owner signed in; after 5 wrong attempts that is blocked for 15 minutes on this device. A recovery code does not count for this.

Removing the app is possible only in the local mode and needs a sign-in within the last 15 minutes and a current code; in the internet mode the app can only be replaced.

The sign-in log lists the app connected or removed, new recovery codes, sign-ins with a recovery code, confirmations, and a right password with a wrong code.

Never ask the owner for an app code, a recovery code or the key, and never repeat one.