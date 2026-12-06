# Security alerts

Distill sends the owner a Telegram message at once when something happens to the way into Distill. It uses the same notification bot as the other notifications (Settings, card "Notifications"); there is no other channel.

What is reported, each as its own message:
- every successful sign-in, with its way (password, password and app code, password and recovery code, passkey);
- the first setup, a password change, "sign out everywhere";
- an authenticator app connected or removed, new recovery codes, a passkey added or removed, all locks lifted;
- an AI provider added with an address of its own, or the address of a provider moved to another host (the notes go there from then on); adding or changing a provider needs a fresh sign-in;
- the reset on the server;
- the notification bot or chat replaced or removed (in the local mode also switching the notifications off): this alert goes to the old chat before the change, first on its own, then every alert still waiting, also beyond the hourly limit, so a stranger cannot silence the alert of his own sign-in by changing the recipient. If the old chat cannot be reached (for example a revoked bot), the change still happens, so a broken bot can always be replaced; the alerts then wait for the new chat. At most 20 such change messages per hour, counted apart from the other alerts. In the local mode, with the switch already off, a change warns nobody: the owner turned the notifications off on purpose, and that was warned before. A message can rarely arrive twice (a duplicate is preferred to a lost alert);
- a lock of the password sign-in or of the recovery-code sign-in for everybody after many wrong attempts.

A single wrong password, a wrong code, a lock of one address and a confirmation of the sign-in are not reported; they stand in the sign-in log only.

The message has fixed words only: what happened, the way, the device type and browser (for example "iPhone Safari"), the IP address and the time in Distill's time zone, then one line on what to do when it was not the owner. That line fits the kind: a new passkey asks to check the list under "My Profile", "Passkeys" and remove unknown passkeys; a new or removed authenticator app asks to connect the own app again; new recovery codes say that the old ones no longer work; a replaced recipient asks to set up the own bot and chat again; the reset on the server asks to check the server, the recipient, the AI providers and the accounts; a sign-in says "sign out everywhere and change the password". It never holds a name, a password, a code or text from outside.

Rules:
- at once, also at night: the quiet hours and the limit of one message every 2 hours do not apply, and an alert does not delay the other notifications;
- the message arrives within about a minute;
- at most 5 messages about sign-ins and changes and at most 2 about locks per hour (a summary counts as one message); the last message of a limit sums up the rest ("N more security events"), the details are in "My Profile", "Security: sign-ins";
- the language is the owner's profile language;
- without a working bot and paired chat nothing is sent; the alerts wait and go once a chat is paired again (alerts older than 6 hours then in one summary); the tile "Security: sign-ins" warns that security alerts need a recipient;
- in the internet mode the switch "Notify over Telegram" cannot silence security alerts; only removing the bot or the chat stops them. In the local mode the switch stops them too;
- Distill looks back 6 hours in the sign-in log, so the log from before that is never reported.

What to do with an alert the owner did not cause: sign out everywhere ("My Profile", "Signed-in devices"), change the password, check the passkeys and renew the recovery codes. A lock of the password sign-in means somebody tries passwords. A lock of the recovery-code sign-in counts only attempts with the right password: somebody knows the password, so change it at once.

The assistant cannot read the sign-in log or the security alerts and cannot send, mute or change them.
