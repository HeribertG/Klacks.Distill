# Security alerts

Distill sends the owner a Telegram message at once when something happens to the way into Distill. It uses the same notification bot as the other notifications (Settings, card "Notifications"); there is no other channel.

What is reported, each as its own message:
- every successful sign-in, with its way (password, password and app code, password and recovery code, passkey);
- the first setup, a password change, "sign out everywhere";
- an authenticator app connected or removed, new recovery codes, a passkey added or removed, all locks lifted;
- the reset on the server;
- a lock of the password sign-in or of the recovery-code sign-in for everybody after many wrong attempts.

A single wrong password, a wrong code, a lock of one address and a confirmation of the sign-in are not reported; they stand in the sign-in log only.

The message has fixed words only: what happened, the way, the device type and browser (for example "iPhone Safari"), the IP address and the time in Distill's time zone, then "Not you? ... sign out everywhere and change the password". It never holds a name, a password, a code or text from outside.

Rules:
- at once, also at night: the quiet hours and the limit of one message every 2 hours do not apply, and an alert does not delay the other notifications;
- the message arrives within about a minute;
- at most 5 sign-ins and changes and at most 2 locks per hour; the last message of a limit sums up the rest ("N more security events"), the details are in "My Profile", "Security: sign-ins";
- the language is the owner's profile language;
- without a working bot and paired chat nothing is sent, and nothing is sent later either; the tile "Security: sign-ins" then warns that security alerts need a recipient;
- in the internet mode the switch "Notify over Telegram" cannot silence security alerts; only removing the bot or the chat stops them. In the local mode the switch stops them too;
- an alert older than 6 hours is never sent.

What to do with an alert the owner did not cause: sign out everywhere ("My Profile", "Signed-in devices"), change the password, check the passkeys and renew the recovery codes. A lock of the password sign-in means somebody tries passwords. A lock of the recovery-code sign-in counts only attempts with the right password: somebody knows the password, so change it at once.

The assistant cannot read the sign-in log or the security alerts and cannot send, mute or change them.
