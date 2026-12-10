# The assistant's history

The assistant keeps one running conversation. It is stored for 30 days and deleted automatically every day; older messages are gone even before the daily deletion has run, because they are no longer read.

The transcript shows the conversation as chat bubbles: the assistant's messages on one side with a robot, the owner's messages on the other side in the accent colour with a person. Each message shows the date and time it was written; the start greeting shows when it arrived. The assistant's answers show simple formatting: paragraphs, bold and italic text, short code and bulleted or numbered lists; a heading shows as a bold line. A link in an answer shows only its text and cannot be clicked, and no HTML in an answer is ever run. The owner's own messages and the start greeting show exactly as written. Read aloud, an answer is spoken without its formatting characters.

The owner can delete the whole history at any time with the delete icon in the transcript, after a confirmation.

What is stored: the owner's questions and the assistant's final answers, as plain text (a message is limited to 8000 characters). The pseudonyms of a question live in memory for that question only, so they cannot be used to restore an old text later; this is why the history is stored as it was shown, in plain text. Tool calls, tool results, pseudonym tables and answers of failed or cancelled questions are never stored.

The assistant sees at most the last ten stored messages as context for a new question.

The start greeting is never stored in the history.

The history lives in the same database as the notes. Everything in it can be deleted with the delete command.
