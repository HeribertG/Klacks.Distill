# What goes to the model

When the owner asks the assistant something, the model that answers receives:
- the owner's question and the last messages of the running conversation;
- what the read skills return: the notes (title, summary, expected action, deadline, importance, kind, reason, state), the sender name, sender address and subject of eligible messages, account display names, counts, the state of the pipeline, the token budget.

It is never the original mail: Distill stores no message bodies. A note whose summary is only a preview of the other person's message is sent without that summary.

Never sent at all:
- notes and messages that are excluded from AI (messages of a source in notify-only mode, such as WhatsApp, Signal and Telegram not switched on, and every message that was marked excluded from AI when it was captured);
- notes of an account switched to notify-only later (they vanish from the assistant's view at once);
- passwords, tokens, hosts, user names, external ids, links and other secrets of accounts.

Pseudonymisation (always on for a cloud model, nobody can switch it off): names, e-mail addresses, phone numbers, web addresses, IBAN, AHV numbers and long reference numbers are replaced by tokens such as NAME-0003 or MAIL-0001 before the text leaves the installation, and put back locally in the answer the owner sees. The tokens exist for one question only. What is not replaced: topic words, dates, and the names of verified known services such as GitHub. The display names the owner gave his accounts, the user names and the hosts of the accounts are masked wherever they stand, also in the owner's question and in an earlier answer of the same conversation; a one-word account name with a capital is therefore masked as a name wherever it stands capitalised.

Honest limit: Distill has no register of people. Only the sender names and sender addresses, and the display names, user names and hosts of the accounts, that Distill stores are known and masked. A name that appears only inside the text of a note, and is not the sender of a message, is not masked: such names stay readable to the model. A one-word sender name with a capital typed in lower case is not masked either: everyday words stay readable. A sender beyond the newest 5000 stored references is not known, so its name in the owner's question or in an earlier answer is not masked (the sender field of a skill result still is). Never say that the data is anonymous or free of personal data.

When the default model's address looks local, nothing is masked: this is the only case. The local judgement comes first. Whether an address is local is judged by the address alone: a loopback or private network address, a name ending in ".local", and any host name without a dot (a container name such as "ollama" or "litellm"). Distill cannot see where such an address really leads: a proxy on localhost or under a short name (a DNS suffix can turn it into a public server) that forwards to a cloud service sends everything unmasked.

The start greeting sends only counts, the time of day and the language, never a name (see "start greeting"). In a setup-help turn the model also gets the setup playbook's key, its step and the last error codes, never a credential.

Speech never goes to the model provider: recordings and spoken replies stay with Klacks.Stt. Only text goes: the question the owner sends and, with the AI correction on, the recognised text, masked (see "speech_name_list_and_correction").

A separate fact: the mail processing (the pipeline that writes the notes, also for chat messages) sends the sender, subject and a part of the body of every message eligible for AI (never of a hidden sender, "sender_block_rules") to the chosen model, unmasked, with a few earlier messages for a chat message. The masking of the assistant protects the assistant's conversation only, not the mail processing. Whether the mail processing is masked later is the owner's open decision.
