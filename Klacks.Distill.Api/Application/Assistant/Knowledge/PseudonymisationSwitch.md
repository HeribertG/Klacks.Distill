# The pseudonymisation switch

In the AI settings the owner finds "Pseudonymise assistant requests". It is on by default and applies to the assistant only: the conversation with the assistant. It does not change what the mail processing sends to the model.

On: names, e-mail addresses, phone numbers, web addresses, IBAN, AHV numbers and long reference numbers go to the model as tokens (NAME-0003, MAIL-0001) and are put back locally before the answer is shown and stored. The tokens are made fresh for each question and are never stored.

Off: the same values go to the model as they are. Use it only when the owner wants it; the setting is saved at once and applies to the next question.

When the address of the default model looks local, the assistant does not mask, whatever the switch says: the switch is only asked for an address that does not look local. Whether an address is local is judged by the address alone: a loopback or private network address, "localhost", "host.docker.internal", a name ending in ".local", and any host name without a dot (a container name such as "ollama", or a container proxy such as "litellm"). Distill cannot see where it really leads: a proxy on localhost, or under a short name that a DNS suffix turns into a public server, that forwards to a cloud service sends everything unmasked, and switching the masking on does not protect against that, because the local judgement comes first. To have such a connection masked, use a host name with a dot that does not end in ".local" (for example "litellm.example.org"); an address that is only an IP number on the loopback or a private network cannot be masked this way, and a trailing dot ("litellm.") is ignored. It is the owner's responsibility that a local address is really local. A model whose address does not look local is masked while the switch is on. Only a generic OpenAI-compatible connection (an Ollama-type server) can count as local: a named cloud provider is always masked, even if its stored address looks local, and so is a model whose name ends in "cloud".

If the model writes a token the owner never saw, or a token that was not part of the question, Distill does not use it. Tell the owner to ask again if an answer shows a token instead of a name.

The limit stays: a name that occurs only inside the text of a note, and is neither a sender nor the name of an account, is not recognised and stays readable to the model.
