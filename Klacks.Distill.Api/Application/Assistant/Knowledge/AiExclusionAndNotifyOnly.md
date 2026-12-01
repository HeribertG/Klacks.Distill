# AI exclusion and notify-only

Every source account has a mode. In Distill mode the messages of the account are summarised by a model into notes. In notify-only mode no model ever reads them: the note holds a fixed sentence such as "Anna wrote to you directly" and, if the owner allows it, a short text preview of the message.

Which kinds may use a model: mail is always in Distill mode and offers no choice. Slack, Mastodon and Telegram accounts may be set to either mode. WhatsApp and Signal accounts are always notify-only. A Telegram account starts in notify-only mode and only the owner can switch it, per account; Telegram's API terms forbid using Telegram data to train or deploy AI, and the owner carries that decision. Once an account is switched on, the new Telegram messages are summarised by the model like Slack messages: the text of the message (at most 4000 characters) and, for a direct message, the five messages before it in the same chat, or, for a reply in a group, the message it replies to. Messages that were captured before the switch stay excluded from AI and are never sent; only new messages are distilled.

A message of a notify-only source is marked as excluded from AI when it is captured, and that mark is never removed. Such messages never reach a model: not the distiller, not the bulk check, not this assistant. A preview in a note is the other person's own text; the assistant never receives it.

If the owner switches an account to notify-only later, the messages and notes it already has stay marked as they were, but the assistant stops showing the notes of that account at once: the assistant checks the current mode of the account at every question.

The assistant's counts of notes leave out notes that are excluded from AI.
