# Notes and their states

A note is what Distill keeps of one message: a title (topic), a short summary, what is expected of the owner (expected action), a deadline if there is one, an importance from 1 to 5, a kind (request, reply or notification), a short reason for the importance, and the language. Distill never stores the original mail.

A note is in one state:
- open: the owner still has to look at it or do something;
- stepped back: the message was read in its own application (or is gone from the inbox), the account has the step-back switch on, and the note holds no expected action and no deadline; it is out of the way but not done;
- done: the owner marked it done.

The assistant can mark notes not done and keep notes open at once, and mark notes done or stop keeping them open after the owner confirms; see "assistant actions".

Done wins over everything else. A note the owner kept open stays open. A note with an expected action or a deadline does not step back just because the message was read: reading is not doing.

How Distill learns that a mail was read: at every fetch it asks the mail server, read-only and in the same connection, whether the owner has read the new mails and the mails of the notes of the last 14 days, or moved them out of the inbox. It never marks anything as read, never moves or deletes a mail and never changes anything in the mailbox. A note whose mail was read steps back ("read in your mailbox"); one whose mail was moved or deleted steps back as "no longer in the inbox"; a mail marked unread again makes its note open again. This happens at the next fetch, not at once. A note with an expected action or a deadline stays open even when its mail is read or gone, until the owner marks it done, at most until it is deleted after 90 days. Its badge then reads "Read, task open" or "Read, deadline open"; when its mail was moved or deleted, "No longer in the inbox, task open" or "No longer in the inbox, deadline open". Every mail account has the switch "Let read notes step back" in the settings, section "Accounts", on by default; switched off, Distill asks the mailbox nothing about read mail and no note of that account steps back. A mail can also count as read when a mail rule, a phone preview, another program or a shared mailbox marked it; the note is then under "Stepped back", never deleted, and can be kept open. For Slack, Telegram and the other chat sources Distill does not look yet: their notes stay open until the owner marks them done.

A higher importance means more important. A request or a reply gets at least importance 3, a chat message addressed to the owner at least 2.

Notes come from every source. A note written without a model (a source in notify-only mode) holds a fixed sentence or a short preview of the message instead of a summary.
