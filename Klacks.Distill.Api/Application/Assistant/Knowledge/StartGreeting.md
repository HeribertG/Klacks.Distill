# The start greeting

When the owner opens Distill and is signed in, a small bubble at the assistant bar may greet him: friendly, short, with a play icon when the voice can read it aloud and a close icon. The bubble goes away by itself 15 seconds after it is shown (counted again after reading aloud; never while it is read, still asks something, or the pointer or the keyboard focus is on it); the overlay keeps it as its first line. It is not part of the history, and the assistant is not told about it later.

When: the first greeting of each installation day is the full one (the server decides by the installation's day, so two tabs or browsers do not both get it). Every further greeting that day is short, "welcome back": always a fixed template, never the model, without facts. After a restart of Distill one more full greeting can come that day.

Welcome: when a fresh installation still lacks a first step and the full greeting has nothing to report, it is a welcome instead: glad you chose Distill, and the first step: connect an AI provider (Settings, section AI) while no default model was ever chosen, else, while no channel is connected, that the AI is ready and Distill can now help connect the channels one after the other. It is always the fixed template. For the AI it then asks "Shall I take you there?" and "Yes, show me" opens the AI section; for the channels it asks "Shall we start?" and "Yes, show me" opens the channel setup guide with its selection of channels, the same as after the first key is saved (see "channel setup guide"). "Later" removes only the question. A welcome that names the AI as the first step disappears (also from the overlay) as soon as the owner has saved a key and a default model exists, so it never shows an out-of-date step.

Reminder: while channels the owner chose in the channel setup guide are neither connected nor skipped and the guide is postponed or still running, every full greeting adds a separate line under the greeting naming them, with "Continue" and "Later". The line is never sent to the model and never read aloud.

The facts of the full greeting are only numbers: the notes new since the owner's last look at the dashboard (24 hours back when that mark is missing, in the future or older than seven days), the open notes, the deadlines today, tomorrow and overdue, the urgent notes (open, importance 4 or higher), how many fetch failures the owner notifications hold open, and whether an account needs a new sign-in. Notes excluded from AI and notes of notify-only accounts are not counted, so the greeting can show fewer notes than the dashboard.

The text: with the setting "Model" (the default) the default model words the greeting; with "Template only" the fixed template in the four interface languages is shown; with "Off" there is no greeting. The template is also shown when there is no usable model, when the daily budget would not hold the call, when the call takes longer than 6 seconds or fails, when the model breaks the rules, and after the third model call of a day. A model text is shown only with at most 400 characters and two lines, no number that was not sent, no pseudonym token, no link, no address and no markup.

What goes to the model: only the interface language, the time of day, the numbers that are not zero and two yes/no hints (an account fails to fetch, an account needs a new sign-in). Never a name (not even the owner's), an account, a sender, a subject or a note text. Thinking is switched off.

Budget: about 400 tokens for a full greeting with the model, normally once a day, from the same daily budget; a call that was made is paid for. It takes no turn, so a question asked at once is not refused.

Reading aloud: the play icon reads the greeting when spoken replies are on and the local voice is ready; by itself only when the browser already allowed sound.

Setting: "Start greeting" in the settings, section AI: Off, Template only or Model. The assistant cannot change it.
