# How long notes are kept

A note is kept for 90 days. After that the retention purge deletes it, together with the reference of its message; a mail reference may stay for a while without text until the mailbox position has passed it. The purge runs at the end of every pass of the pipeline and can be switched off in the configuration.

While the purge is on, a note whose 90 days are over is no longer shown, also in the short time before the next pass deletes it. The assistant sees the same: it does not see expired notes. With the purge switched off, every note stays and the assistant sees it.

The assistant's own conversation is kept for 30 days, a different and shorter time. Marking a note done does not delete it.
