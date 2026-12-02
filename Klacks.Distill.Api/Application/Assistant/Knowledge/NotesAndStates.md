# Notes and their states

A note is what Distill keeps of one message: a title (topic), a short summary, what is expected of the owner (expected action), a deadline if there is one, an importance from 1 to 5, a kind (request, reply or notification), a short reason for the importance, and the language. Distill never stores the original mail.

A note is in one state:
- open: the owner still has to look at it or do something;
- stepped back: the message was read in its own application (or is gone from the inbox), the account has the step-back switch on, and the note holds no expected action and no deadline; it is out of the way but not done;
- done: the owner marked it done.

The assistant can mark notes not done and keep notes open at once, and mark notes done or stop keeping them open after the owner confirms; see "assistant actions".

Done wins over everything else. A note the owner kept open stays open. A note with an expected action or a deadline does not step back just because the message was read: reading is not doing.

A higher importance means more important. A request or a reply gets at least importance 3, a chat message addressed to the owner at least 2.

Notes come from every source. A note written without a model (a source in notify-only mode) holds a fixed sentence or a short preview of the message instead of a summary.
