# Pseudonymisation of the assistant

The assistant masks personal data in everything it sends to a model, and nobody can switch that off: there is no setting for it. It applies to the assistant only (the conversation with the assistant); it does not change what the mail processing sends to the model.

Cloud model: names, e-mail addresses, phone numbers, web addresses, IBAN, AHV numbers and long reference numbers go to the model as tokens (NAME-0003, MAIL-0001) and are put back locally before the answer is shown and stored. The tokens are made fresh for each question and are never stored.

Local model: when the address of the default model looks local, the assistant does not mask, because the model is judged to stay inside the installation. This is the only case without masking, and it is decided by the address of the model, not by a setting. Whether an address is local is judged by the address alone: a loopback or private network address, "localhost", "host.docker.internal", a name ending in ".local", and any host name without a dot (a container name such as "ollama", or a container proxy such as "litellm"). Distill cannot see where it really leads: a proxy on localhost, or under a short name that a DNS suffix turns into a public server, that forwards to a cloud service sends everything unmasked, because the local judgement comes first. To have such a connection masked, use a host name with a dot that does not end in ".local" (for example "litellm.example.org"); an address that is only an IP number on the loopback or a private network cannot be masked this way, and a trailing dot ("litellm.") is ignored. It is the owner's responsibility that a local address is really local. Only a generic OpenAI-compatible connection (an Ollama-type server) can count as local: a named cloud provider is always masked, even if its stored address looks local, and so is a model whose name ends in "cloud".

If the model writes a token the owner never saw, or a token that was not part of the question, Distill does not use it. Tell the owner to ask again if an answer shows a token instead of a name.

Speech: spoken replies are read after the pseudonyms were put back, locally, by the owner's own speech service; a token that could not be put back is spoken as "unknown", never as letters and digits. The masking concerns what goes to the model, not what the owner's own computer reads aloud.

The limit stays: a name that occurs only inside the text of a note, and is neither a sender nor the name of an account, is not recognised and stays readable to the model.
