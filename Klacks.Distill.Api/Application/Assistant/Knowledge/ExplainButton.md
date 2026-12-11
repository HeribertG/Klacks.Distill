# The explain icon ("Vom Assistenten erklären lassen")

Next to the explanations and hints in the settings, the account dialogs, the channel setup guide, the channel vault, the speech settings and "My profile" sits a small icon with a question mark. Its tooltip reads "Vom Assistenten erklären lassen" (owner decision 2026-12-10: no setting should stay unexplained).

A click sends a fixed question about that topic to the assistant, in the owner's language, for example "Was ist die eigene Anwendungs-ID bei Microsoft unter «Erweitert», und brauche ich sie?". The conversation opens and the answer appears there, also above an open dialog, so the owner does not lose what he typed in the dialog (seen and scrolled with the mouse there; a screen reader does not reach it while the dialog is open). The question names only the topic: never a value of a field, a password, a key or a code.

The question counts like a typed one: it goes to the AI model, counts against the daily token budget and stays in the assistant's history. An action card that was still open is dropped, as with any new question. While the assistant still answers, the icon waits (its tooltip says so); without a model the conversation says that a model is missing.

The assistant answers such a question from its knowledge nuggets (explain_distill). If it is not sure, it says so.
