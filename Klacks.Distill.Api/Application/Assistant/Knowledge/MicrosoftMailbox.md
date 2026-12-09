# Microsoft mailboxes (Outlook.com, Hotmail, Live, Microsoft 365)

A Microsoft mailbox is read with a sign-in at Microsoft, not with a password. The sign-in is built in: Distill ships the application id of its own registration at Microsoft ("Klacks Distill"). The owner needs no preparation, no console and no account at the vendor of Distill.

How it goes: the owner adds a mailbox and types the address. Distill recognises a Microsoft address and does not ask for a password. It shows a short code and a link to Microsoft's own page. The owner opens the page, types the code, signs in there and agrees. The owner never types the Microsoft password into Distill, and Distill never sees it. After that Distill reads the mailbox.

The dialog's button "Code kopieren und Microsoft öffnen" copies the code and opens Microsoft's page in a new tab with one click; the link and "Code kopieren" still work on their own. Microsoft's page cannot be opened with the code already filled in: Microsoft does not offer that. A known quirk of Microsoft's page: picking the address from Microsoft's account list can fail with "Ihre Anforderung kann nicht abgeschlossen werden" (your request cannot be completed); typing the address by hand works. The help in the guide and the dialog say so.

A mailbox of a company or a school at Microsoft 365 often has an own domain, so Distill cannot recognise it from the address. In the add dialog the owner ticks "Mein Postfach liegt bei Microsoft 365 (Firmen- oder Schulkonto)". Some organisations allow outside applications only after their administrator agreed; then Microsoft says so on its page, and only that administrator can change it.

An own application id: a professional can register an own application at Microsoft and enter its id under Einstellungen, Konten, "Erweitert". "Standard verwenden" goes back to the built-in id. Both commands are icons with a tooltip. Both need a fresh confirmation of the owner's sign-in. After the id changed, every Microsoft mailbox has to sign in again, because Microsoft binds a sign-in to the application id. The change applies at once: the next pass or connection test of each Microsoft mailbox already uses the new id. The own id is a way out if Microsoft ever limits the built-in application.

"The Microsoft sign-in is switched off on this installation" appears only if somebody emptied the id on purpose in the installation's settings. "Erweitert" with an own id switches it on again.

If Microsoft rejects the application, an own id under "Erweitert" is usually wrong; check it there or use the icon "Standard verwenden". This shows in three places: when a new sign-in is started; at a mailbox that is already signed in, whose state then reads "Microsoft lehnt die Anwendungs-ID ab, siehe «Erweitert»"; and when the owner opens a mail from a note ("Öffnen in Outlook"), where Distill then says that Microsoft rejects the application id instead of "Microsoft is not reachable". Such a mailbox needs no new sign-in for that: its stored sign-in works again as soon as the id is right. That is different from "Neue Anmeldung nötig", where the owner signs in again with the sign-in icon.

The assistant cannot enter or change the id and cannot sign in for the owner. It can explain these steps and open the add dialog.
