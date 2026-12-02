# What goes to the model

When the owner asks the assistant something, the model that answers receives:
- the owner's question and the last messages of the running conversation;
- what the read skills return: the notes (title, summary, expected action, deadline, importance, kind, reason, state), the sender name, sender address and subject of eligible messages (a subject is cut to 120 characters), account display names, counts, the state of the pipeline, the token budget.

It is never the original mail: Distill does not store message bodies, so they cannot be sent. A note whose summary is only a preview of the other person's message is sent without that summary.

Never sent at all:
- notes and messages that are excluded from AI (messages of a source in notify-only mode, such as WhatsApp, Signal and Telegram not switched on, and every message that was marked excluded from AI when it was captured);
- notes of an account that was switched to notify-only later: they disappear from the assistant's view at once;
- passwords, tokens, hosts, user names, external ids, links and other secrets of accounts.

Pseudonymisation (always on for a cloud model, nobody can switch it off): names, e-mail addresses, phone numbers, web addresses, IBAN, AHV numbers and long reference numbers are replaced by tokens such as NAME-0003 or MAIL-0001 before the text leaves the installation, and put back locally in the answer the owner sees. The tokens exist for one question only. What is not replaced: topic words, dates, and the names of verified known services such as GitHub, which are not personal data. The display names the owner gave his accounts, the user names and the hosts of the accounts are masked wherever they stand, also in the owner's question and in an earlier answer of the same conversation; an account name of one word with a capital (for example "Work") is therefore masked as a name wherever it stands as a capitalised word.

Honest limit: Distill has no register of people. Only the sender names and sender addresses, and the display names, user names and hosts of the accounts, that Distill stores are known and masked. A name that appears only inside the text of a note, and is not the sender of a message, is not masked: such names stay readable to the model. The same holds for a one-word sender name that Distill stores with a capital (for example "Post") when it stands in lower case in a sentence ("post"): everyday words are not masked, so a surname typed in lower case stays readable too. A sender beyond the newest 5000 stored references is not known, so its name in the owner's question or in an earlier answer is not masked (the sender field of a skill result still is). Never say that the data is anonymous or free of personal data.

When the default model's address looks local, nothing is masked: this is the only case. The local judgement comes first. Whether an address is local is judged by the address alone: a loopback or private network address, a name ending in ".local", and any host name without a dot (a container name such as "ollama", or a container proxy such as "litellm"). Distill cannot see where such an address really leads: a proxy on localhost or under a short name (a DNS suffix can turn it into a public server) that forwards to a cloud service sends everything unmasked. The owner is responsible that a local address really is local. To have such a connection masked, use a host name with a dot that does not end in ".local" (for example "litellm.example.org").

A separate fact the owner should know: the mail processing (the pipeline that writes the notes, chat messages included) sends the sender, subject and a part of the body of every message that is eligible for AI to the chosen model, unmasked, with a few earlier messages for a chat message. The masking of the assistant protects the assistant's conversation only, not the mail processing. Whether the mail processing is masked later is the owner's open decision.
