# Recovery way: sign-in with a recovery code

A sign-in with the password and a recovery code is for an owner who lost the phone with the authenticator app. Because a stranger who found the password and a printed code would get in the same way, such a session is restricted until the owner's own way in confirms it or a wait has passed.

What a restricted session may do at once: read and work with everything and add a new passkey.

What waits 48 hours: changing the password, replacing or removing the authenticator app, making new recovery codes, removing a passkey. Asking for one of them does not do it; Distill announces it, answers "announced, possible from <date and time>" and sends a security alert at once. After 48 hours the same request from a session signed in with a recovery code does it (within the next 72 hours; later it must be asked again).

What a restricted session cannot do at all: change or remove the notification recipient (bot, chat, switch), create MCP keys or change the MCP settings, add an AI provider or change its address, lift the sign-in locks, sign out other devices, cancel announcements.

A passkey added in a restricted session waits 48 hours too: until then a sign-in with it is restricted as well, and it cannot confirm another session.

How the owner cancels everything: sign in with a passkey he had before, or with the password and a code of the authenticator app (a stranger cannot replace the app within the wait). That sign-in at once cancels every announcement, removes the passkeys that are still waiting and signs out every restricted session. A session that is not restricted can also cancel under "My profile" (announced changes). Then change the password and make new recovery codes, so the stranger's password and codes stop working. If the owner has neither a passkey nor the app, nothing can cancel the wait; the last resort is the reset on the server.

In the local mode there are no passkeys; only a sign-in with the password and the app cancels.

Every sign-in with a recovery code, every new passkey and every announcement is a security alert of its own, never folded into a summary, so a flood of other events cannot hide it. Without a paired notification recipient no alert can reach the owner.

After the reset on the server the owner checks what a stranger may have changed, because notes, mailboxes and every setting stay: the notification recipient, the AI providers and their addresses, the accounts and the MCP settings. On a server `--clear-recipient` after `--confirm` also removes the notification recipient, so a stranger's bot gets no later alert.
