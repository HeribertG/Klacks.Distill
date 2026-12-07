# Recovery way: sign-in with a recovery code

A sign-in with the password and a recovery code is for an owner who lost the device with the app or the passkey. Because a stranger who found the password and a printed code would get in the same way, such a session is restricted until the owner's own way in confirms it or a wait has passed.

What a restricted session may do at once: read and work with everything and add a new passkey.

What waits 48 hours: changing the password, replacing or removing the authenticator app, making new recovery codes, removing a passkey. Asking for one of them does not do it; Distill announces it, answers "announced, possible from <date and time>" and sends a security alert at once. After 48 hours the same request from a session signed in with a recovery code does it (within the next 72 hours; later it must be asked again).

What a restricted session cannot do at all (it gets "not possible in a session signed in with a recovery code"): change or remove the notification recipient (bot, chat, switch) or the alert language, create or delete MCP keys or change the MCP settings, add, change or delete an AI provider or model, delete or re-point a source account (delete it, replace its password or processing mode), replace a Mastodon or Slack token, renew the sign-in of an existing account (Microsoft also for the Outlook links, Telegram, Discourse, Misskey, re-linking a device), raise the daily token limit (lowering it is allowed, also through the assistant), end or restart a linked device, delete the assistant history or the profile picture, rename a passkey, lift the sign-in locks, sign out other devices, cancel announcements.

A passkey added in a restricted session waits 48 hours too: until then a sign-in with it is restricted as well, and it cannot confirm another session. After the 48 hours without a cancel it counts as the owner's own passkey (owner decision 2026-12-06); that is why reminders come.

Reminders: for every announced change and every waiting passkey Distill sends a security alert 24 hours after it began and again 2 hours before the wait ends ("cancel now"). A sign-in with a recovery code never pushes the owner's own sessions out: if every place is taken by sessions that are not restricted, it is refused.

How the owner cancels everything: sign in with a passkey he had before, or with the password and a code of the authenticator app (a stranger cannot replace the app within the wait). That sign-in at once cancels every announcement, removes the passkeys that are still waiting and signs out every restricted session. A session that is not restricted can also cancel under "My profile" (announced changes). Without any session: on the sign-in page "Cancel announced changes" with a current code of the app; it only cancels, opens nothing, and wrong codes lock that address (IPv6: its /48 network) for 15 minutes. Then change the password and make new recovery codes, so the stranger's password and codes stop working. If the owner has neither a passkey nor the app, nothing can cancel the wait; the last resort is the reset on the server.

In the local mode there are no passkeys; only a sign-in with the password and the app cancels.

Every sign-in with a recovery code, every new passkey, every announcement, reminder and cancel is a security alert of its own, never folded into a summary, so a flood of other events cannot hide it. Without a paired notification recipient no alert can reach the owner.

What a restricted session added (an account, a link, a model) stays after a cancel; the owner deletes it himself. After the reset on the server the owner checks what a stranger may have changed, because notes, mailboxes and every setting stay: the notification recipient, the AI providers and their addresses, the accounts and the MCP settings. On a server `--clear-recipient` after `--confirm` also removes the notification recipient, so a stranger's bot gets no later alert.
