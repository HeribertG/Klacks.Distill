# The sources Distill reads

- Mail: mailboxes over IMAP (with a password or, for Microsoft mailboxes, a Microsoft sign-in). Always in Distill mode. Bulk mail (newsletters and similar) is detected and listed separately; it gets no note unless the relevance check or the owner promotes it.
- Slack: the owner's own Slack user token, for messages addressed to him. Distill mode or notify-only.
- Telegram: the owner's own Telegram account. Notify-only; the owner may switch an account to Distill mode himself, but for now Telegram messages are still read as short previews only and no Telegram message goes to a model.
- WhatsApp and Signal: linked devices, delivered by a helper process that the owner links in the account settings. Always notify-only.
- Mastodon: the owner's own account on his instance, for mentions, replies and direct messages addressed to him. Distill mode or notify-only.

For every source, Distill reads messages addressed to the owner and keeps a note per message; it never sends anything to a source.

Each account has a display name the owner chose, a last sync time and, when something is wrong, a last error code such as a missing sign-in. The list_accounts skill shows these and never shows hosts, user names or secrets.
