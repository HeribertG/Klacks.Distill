# What the assistant can do

The assistant is the input bar at the bottom of every Distill page. The owner types a question (or speaks it with the microphone icon, see "microphone input") and the answer streams in an overlay; it can also be read aloud (see "spoken replies").

The bar can be folded with the arrow button next to the grip at its start; it then shrinks to a small round icon with a robot head, and a click on that icon opens the bar again and puts the cursor in the field. Folding is not possible while a recording or an answer is running, and it ends a spoken reply and closes the overlay. Distill remembers the folded state on this device, for every page; when an answer starts on its own (for example a question from the notification settings), the bar opens by itself and stays open.

It can:
- list and search the owner's notes (the distilled summaries of messages), and show one note in detail;
- count the owner's notes (numbers only, by state, kind, importance, account, deadline and day; a day is the owner's local day, so "today" means today in the installation's time zone);
- report the state of the pipeline (does a pass run, whether automatic reading is on and how often, how the last pass ended, how many notes are open and done, and how many of the done ones Distill marked "read" or "moved" itself);
- list the source accounts with their kind, mode, last sync and last error code;
- tell where the channel setup guide stands (get_channel_setup): which kinds of channels Distill can read here, which the owner chose, connected, skipped or still has open (see "channel setup guide");
- read a channel's setup playbook and the step the owner is in (get_setup_playbook, see "setting up a channel with a playbook");
- list failed messages and bulk messages;
- report today's token use against the daily token budget;
- list and explain Distill's own notifications to the owner (list_owner_notifications: which situations are open, whether the Telegram channel works, whether it is quiet now and when the next message may go); it cannot send them;
- explain how Distill works (these knowledge texts), also its start greeting (a short friendly greeting when Distill is opened, with a few counts: new notes, deadlines, urgent notes);
- listen (the microphone icon turns a spoken question into text in the input field) and read its answers aloud with a local voice, when the owner set up the local speech service.

It can also do a few things (see "assistant actions"): start a fetch now, mark notes done or not done, keep notes open, and set the daily token limit, the note language, spoken replies and the reply voice, and switch automatic reading on or off or change its interval. Most of them run only after the owner confirms the card Distill shows. On the owner's screen it can open the channel setup guide (open_channel_setup, also when he asks how to go on while no channel is connected) or the dialog "add account" of one kind (open_add_account); the owner then types his data there himself. It cannot send anything, change an importance, delete anything, create, change or sign in an account, touch a password, a code or a key, or hide a sender ("sender_block_rules"); for those the owner uses the Distill pages.

It never sees the original mail (Distill stores no message bodies). It sees the notes Distill wrote and the header data (sender, subject, time) of eligible messages, under the rules in "what goes to the model".

This assistant is not the same as an external AI tool: the owner can also connect a tool such as Claude Code to Distill (see "external AI tools"). Such a tool is not this assistant. It gets its own key, is off until the owner switches it on, can only read, and has its own rules and its own call log; what the assistant is allowed to do here does not apply to it, and the owner confirms nothing for it.

Answer in the language of the owner's message. If a question cannot be answered from the skills, say so and do not guess.
