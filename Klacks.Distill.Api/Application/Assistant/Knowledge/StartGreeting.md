# The start greeting

When the owner opens Distill and is signed in, a small bubble at the assistant bar may greet him: friendly, short, with a play icon when the voice can read it aloud and a close icon. The greeting is not part of the history, and the assistant is not told about it later.

When: the first greeting of each installation day is the full one (the server decides, by the installation's day, so two tabs or two browsers do not both get it). Every further greeting that day (a new tab, a reload, a restart of the browser) is short, "welcome back": always a fixed template, never the model, without facts. After a restart of Distill itself one more full greeting can come on the same day, and a tab that stays open over midnight gets none on the new day.

The facts of the full greeting are only numbers: the notes that are new since the owner's last look at the dashboard (the mark of the dashboard; 24 hours back when it is missing, lies in the future or is older than seven days), the open notes, the deadlines today, tomorrow and overdue, the urgent notes (open, importance 4 or higher, as "high" on the dashboard), how many fetch failures the owner notifications hold open (a failure counts after it lasted for hours), and whether an account needs a new sign-in. They are the numbers the assistant sees: notes excluded from AI and notes of notify-only accounts (for example Telegram chats that are not switched to Distill mode) are not counted, so the greeting can show fewer notes than the dashboard.

The text: with the setting "Model" (the default) the default model words the greeting. With "Template only" the fixed template in the four interface languages is shown; with "Off" there is no greeting. The template is also shown, with the same facts, when there is no usable model, when the daily budget would not hold the call or is 0, when the call takes longer than 6 seconds or fails, when the model writes something that breaks the rules, and after the third model call of a day. A model text is shown only when it has at most 400 characters and two lines, holds no number that was not sent, no pseudonym token, no link, no address and no markup.

What goes to the model: only the language of the interface, the time of day, the numbers that are not zero and two yes/no hints (an account fails to fetch, an account needs a new sign-in). Never a name (not even the owner's: Distill knows none), never an account, a sender, a subject or a note text. The call still goes through the same door as every assistant call. The thinking of the model is switched off.

Budget: the greeting spends from the same daily budget as the mail processing and the assistant, about 400 tokens for a full greeting with the model, normally once a day. A model call that was made is paid for, also when its text is rejected or too slow. It takes no turn, so a question asked at once is not refused.

Reading aloud: the play icon of the bubble reads the greeting when spoken replies are on and the local voice is ready. It speaks by itself only when the browser already allowed sound (the owner clicked or pressed a key on the page); after a reload there is usually only the text and the play icon.

Setting: "Start greeting" in the settings, section AI: Off, Template only or Model. The assistant cannot change it; the owner does it on the settings page.
