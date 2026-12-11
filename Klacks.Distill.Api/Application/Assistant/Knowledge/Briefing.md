# Briefing ("Seit deinem letzten Besuch")

The briefing is a short secretary-style overview of what came in while the owner was away, so he does not have to read every card after a pause (in the morning, after lunch).

How it is offered: when the owner opens Distill and at least the pause has passed since his last look at the briefing (default 3 hours, settable from 1 to 24), and there are new open notes, a banner at the top says "Seit deinem letzten Besuch: N neue Notizen" with an icon to open the overview and an icon to close it. Closing it, or "Alle gesehen" in the overview, counts as a look: the next banner comes only after the pause again, and only for notes written after that look. The last look is stored on the server, not in the browser, so it is the same on every device. Without any look yet, the notes of the last 24 hours count; a look older than seven days counts as seven days back. The overview can also be opened any time with the icon next to the title of the notes page.

What it shows: at most seven points, the urgent ones first (importance 4 or 5, or a deadline today or earlier), then the others, grouped by sender; a line says how many more new notes there are. A click on a point opens the notes page (Open tab, newest first) and puts the focus on that card. The speaker icon reads the points aloud with the local voice (when it is set up), and "Alle gesehen" ends the overview.

Where a point's sentence comes from: Distill stores no original messages, so each note gets one extra short sentence when it is written ("Anna fragt, ob der Termin am Freitag steht."), in the note language. It is an extra field of the same model call that writes the note: no extra call and no message text beyond what that call already gets. A sentence that is missing, too long, more than one line, contains a link or no letter is dropped; the note itself is never lost for it. Without a sentence (older notes, notes without AI, or the switch off) the point shows the note's title. Building the overview calls no model at all.

What never appears: notes that are excluded from AI (notify-only sources and every message marked excluded when it was captured), notes of hidden senders (they get no note) and bulk mail held back, notes already done or taken out of Open by their source (read, moved, answered), and expired notes.

Settings: on the settings page, card "Überblick": the switch "Überblick-Satz beim Verdichten schreiben" (default on; off saves a few output tokens per note and the overview then uses the note titles) and "Überblick anbieten nach (Stunden)".

The assistant cannot open the overview and does not read the briefing sentences. Asked "Was ist seit heute Morgen gekommen?", it lists the notes received since then (list_notes) with their titles and summaries, under the rules in "what goes to the model".
