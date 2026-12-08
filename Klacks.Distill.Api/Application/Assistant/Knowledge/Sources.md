# The sources Distill reads

- Mail: mailboxes over IMAP (with a password or, for Microsoft mailboxes, the Microsoft sign-in that is built into Distill). Always in Distill mode. Bulk mail (newsletters and similar) is detected and listed separately; it gets no note unless the relevance check or the owner promotes it.
- Slack: the owner's own Slack user token, for messages addressed to him. Distill mode or notify-only.
- Telegram: the owner's own Telegram account, for direct messages to him and mentions of him and replies to him in groups. Notify-only unless the owner switches that account to Distill mode himself (his own decision, per account; Telegram's API terms forbid using Telegram data for AI, which the warning before the switch says). In notify-only mode only a short preview is read; in Distill mode the new messages are summarised by the model.
- WhatsApp and Signal: linked devices, delivered by a helper process that the owner links in the account settings. Always notify-only. On the Distill server the release ships both helpers. On an own Windows PC or server the owner downloads the helper from its release, checks its SHA-256, puts it into a folder only administrators can write, enters path and hash in the configuration (Helpers:Signal:Path and Helpers:Signal:Sha256, or the WhatsApp pair) and restarts Distill; after every update again, because the old hash refuses the new binary. A Signal helper older than 60 days is flagged, Signal stops serving it after about 90 days. The helpers are AGPL-3.0-only and come with a third-party notices file that must stay next to the binary.
- Mastodon: the owner's own account on his instance, read with an access token of an own application, for mentions, replies and direct messages addressed to him. Distill mode or notify-only.
- Misskey: the owner's account on a Misskey server (13.14.0 or newer), connected through a confirmation on that server that allows reading only; mentions, replies, quotes of his notes, direct notes and one-to-one chat messages. Distill mode or notify-only.
- Hacker News: only the user name, no password; Distill reads through the public read-only interface the direct replies of others to his own comments and stories. Distill mode or notify-only.
- Discourse: one forum per account, connected through a code the owner confirms in the forum (read-only key); mentions, replies, quotes of his posts and private messages. Distill mode or notify-only.

For every source, Distill reads messages addressed to the owner and keeps a note per message; it never sends anything to a source.

Each account has a display name the owner chose, a last sync time and, when something is wrong, a last error code such as a missing sign-in. The list_accounts skill shows these and never shows hosts, user names or secrets.

Instagram, Facebook, LinkedIn, Reddit, Discord, TikTok, Snapchat, Quora, Pinterest, Tumblr, Teams and GitHub are not channels of their own: their notification mails arrive in a connected mailbox, and Distill recognises the service there (choose Mail in the channel setup guide).
