# Adding and changing a mailbox with a password

How Distill finds the server: the owner types the mail address. Distill first looks in its own table of known providers (Gmail, Yahoo Mail, iCloud Mail, GMX, WEB.DE, Bluewin, Telekom Mail, Posteo, mailbox.org) and at the Microsoft consumer domains (they go to the Microsoft sign-in, never a password). For any other domain Distill asks the DNS only for the domain's mail exchanger records (MX); the address itself never leaves Distill. When those records name a known provider, the dialog says it was recognised from the mail records: Hostpoint (imap.mail.hostpoint.ch), Google Workspace (imap.gmail.com), iCloud Mail on an own domain (imap.mail.me.com), Zoho Mail (imappro.zoho.com), Infomaniak (mail.infomaniak.com); Microsoft 365 goes to the Microsoft sign-in. Proton Mail cannot be read: it lets mail programs in only through Proton Mail Bridge on the owner's own computer. Otherwise Distill only guesses imap.<domain> and marks it as a guess to check with the provider; a wrong guess usually ends in "server not reachable".

Which password IMAP needs (the dialog shows this next to the password field and again after a rejected sign-in, with links to the provider's own help; for these providers the red text of a rejected password and the state of the mailbox under Konten name the provider's own rule instead of the general sentence about app passwords, which stays only for other providers):
- Gmail and Google Workspace: an app password from Google, not the Google password; Google gives app passwords only with 2-Step Verification on.
- Yahoo Mail: a generated app password.
- iCloud Mail: an app-specific password from Apple (needs two-factor authentication), made at account.apple.com.
- GMX and WEB.DE: first switch on POP3/IMAP access in the provider's settings (it is off by default); then the normal password works; only with two-factor authentication on, an app password is needed.
- Hostpoint: the password set for this address in the Hostpoint Control Panel; the user name is the full address.
- Zoho Mail: switch on IMAP access in the Zoho settings; with two-factor authentication an application-specific password.
- Infomaniak: a separate mail password generated at Infomaniak, shown only once, not the Infomaniak login.
- Bluewin: the separate e-mail password, not the Swisscom login.
- Outlook, Hotmail and Microsoft 365: no password at all, the Microsoft sign-in.

Changing an existing mailbox: the action "Verbindung bearbeiten" changes server, port, encryption and user name, and optionally the password. Distill tests the new settings first and stores them only when the test connects; a failed test changes nothing. Without a new password the stored one is kept and used for the test, but only on the same server: a changed server needs the password typed again, because Distill never sends the stored password to another server. A changed server or user name starts reading that mailbox fresh. The Passwort ändern action still changes only the password. Deleting and adding the mailbox again is not needed.
