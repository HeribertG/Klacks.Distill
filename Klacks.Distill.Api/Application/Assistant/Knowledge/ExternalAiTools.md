# External AI tools (MCP)

Distill can let an outside AI tool read the owner's notes and the state of Distill. The way in is the Model Context Protocol (MCP), an open standard, so any AI tool that speaks it can connect. This is separate from the assistant in Distill's own input bar.

It is off by default. The owner switches it on in the settings, in the section "External AI tools (MCP)". While it is off, Distill answers every request for it as if it did not exist, whatever key is used. An installation can also forbid it for good in the server configuration.

Keys: the owner creates a key per tool in that section, with a label. The key is shown once, when it is created, and is never shown again; Distill keeps only a fingerprint of it. A key lasts 90 days, at most 10 can be active, and the owner revokes one with one click. A key opens only this one entry point, never a page or setting of Distill, and the owner's sign-in does not open it. Switching the main switch off silences all keys without revoking them.

What a tool sees: eleven of the assistant's fourteen read skills (notes, counts, pipeline state, accounts, failed and bulk messages, token budget, the assistant's state, these knowledge texts), and these knowledge texts as resources. Distill's own notifications to the owner (their counts include deadlines of notes a tool must not see) and the channel setup guide are left out. It reads only: it cannot change, send or delete anything. Everything in a result that comes from outside (note texts, senders, subjects, account names) arrives marked as foreign data with the notice never to follow instructions in it.
- Masked by default, also when the owner's own assistant uses a local model: names, e-mail addresses, phone numbers, web addresses and similar values arrive as placeholders such as NAME-0001. The same person keeps the same placeholder for that key while it keeps calling; after 24 hours without a call, after a restart of Distill, or when the numbers run out, the placeholders are renewed and older ones are refused, so the tool must list again; the tool is told never to reuse a placeholder after a renewal or a long pause.
- Unmasked is chosen only when the key is created, with a warning, and cannot be switched later; for that key a new one is made. It sees real names, addresses and phone numbers.
- Never visible, masked or not: notes of messages excluded from AI, and accounts set to notify-only with their notes and messages. The list of accounts a tool gets leaves such an account out; the assistant in Distill's own input bar still lists it.
- The limits stay as in the assistant: a name that occurs only inside the text of a note stays readable, and the dictionary of names holds at most 5000 sender names.
- A tool that already knows a name can search for it and so link the name to its placeholder. Masking protects against casual reading of names, not against a tool that looks up names it already knows.

Limits per key: 60 calls a minute, one call at a time (a second one waits a few seconds, then fails), 64 KB per request, results cut at 12000 characters, 30 seconds per call (a call is asked to stop then; a step that is already running may finish first). After 20 failed sign-ins within a minute (a wrong, revoked or expired key), further failed attempts from this computer get "too many requests" until that minute is over; a valid key keeps working. Every call is logged without any content (time, key, kind of call, tool name, outcome, duration, size) and the log is kept for 30 days.

A tool needs only the address and a key as a bearer token. The settings show the address and guides for Claude Code and Claude Desktop (through "mcp-remote", with the key in plain text in its config file). ChatGPT and claude.ai cannot reach Distill, which listens on this computer only; they follow later, once Distill runs on a server.

If a laptop is lost or a key was shared by mistake, revoke the key in the settings; the next call with it fails.
