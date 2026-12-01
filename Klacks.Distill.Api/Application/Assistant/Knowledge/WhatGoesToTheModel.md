# What goes to the model

When the owner asks the assistant something, the model that answers receives:
- the owner's question and the last messages of the running conversation;
- what the read skills return: the notes (title, summary, expected action, deadline, importance, kind, reason, state), the sender name, sender address and subject of eligible messages (a subject is cut to 120 characters), account display names, counts, the state of the pipeline, the token budget.

It is never the original mail: Distill does not store message bodies, so they cannot be sent. A note whose summary is only a preview of the other person's message is sent without that summary.

Never sent at all:
- notes and messages that are excluded from AI (messages of a source in notify-only mode, such as Telegram, WhatsApp and Signal, and every message that was marked excluded from AI when it was captured);
- notes of an account that was switched to notify-only later: they disappear from the assistant's view at once;
- passwords, tokens, hosts, user names, external ids, links and other secrets of accounts.

Pseudonymisation (switch on, the default): names, e-mail addresses, phone numbers, web addresses, IBAN, AHV numbers and long reference numbers are replaced by tokens such as NAME-0003 or MAIL-0001 before the text leaves the installation, and put back locally in the answer the owner sees. The tokens exist for one question only. What is not replaced: topic words, dates, the display names the owner gave his accounts, and the names of verified known services such as GitHub, which are not personal data.

Honest limit: Distill has no register of people. Only the sender names, sender addresses and account user names that Distill stores are known and masked. A name that appears only inside the text of a note, and is not the sender of a message, is not masked: such names stay readable to the model. Never say that the data is anonymous or free of personal data.

When the default model runs locally (a local base URL), nothing is masked, because nothing leaves the house.

A separate fact the owner should know: the mail processing (the pipeline that writes the notes) sends the sender, subject and a part of the body of every message that is eligible for AI to the chosen model, unmasked. The masking of the assistant protects the assistant's conversation only, not the mail processing. Whether the mail processing is masked later is the owner's open decision.
