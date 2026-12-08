# Distill never sends

Distill never sends anything through your accounts. Its only sending path is its own notification channel to you.

Every source account (mail, Slack, the Telegram reading account, Mastodon, Hacker News, WhatsApp, Signal) is only ever read from. Distill never sends mail or messages to others: no reply, no draft that goes out, no forward, no post. There is no code path in Distill that sends a message through a mail server or through the chat service of a source account.

The one exception is Distill's own notification bot (see "owner notifications"): a separate Telegram bot that the owner creates at BotFather. It writes only short fixed messages with counts, only to the owner's own chat, and only when the owner has set it up. It never writes to anybody else and never uses a source account.

The assistant sends nothing, not even a notification. Its actions (see "assistant actions") change Distill's own data only, most of them only after the owner confirms; it deletes nothing.

Distill answers the requests of a connected external AI tool (see "external AI tools"), but it never sends anything through the owner's accounts for it either: such a tool can only read.

Open links in a note take the owner to the original message in his own application; for a mail Distill verified as really from a known service (GitHub, Instagram and so on) the link opens the service's entry page, and the envelope icon "Mail öffnen" opens the mail. Distill does not open or send anything on its own; with the browser extension of the channel vault (see "channel vault") only the owner's click on that link opens the service, and a login is filled but never submitted.

Do not promise features that do not exist yet. If the owner asks whether Distill will draft replies or answer messages for him, say that this is not part of this version.
