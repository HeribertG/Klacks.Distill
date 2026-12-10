# Known stumbles when connecting Slack, Telegram and Microsoft

These are the places where owners got stuck. The assistant explains them; it never types a token, a code or a password for the owner.

## Slack

1. Sign in to Slack in the browser first. Without a sign-in, api.slack.com/apps ("Your Apps") shows only an empty sign-in page.
2. If the app already exists (for example "Distill (nur lesen) Server" from an earlier installation), do not create a new one: open it under "Your Apps", "OAuth & Permissions", copy the "User OAuth Token" (xoxp-) and go on in Distill with "Weiter" up to "Schlüssel einfügen". Otherwise: "Create New App" opens Slack's window "Create new app". Choose "Paste a manifest". The templates "AI agent" and "Starter app" and the box for a coding agent are not needed.
3. Click the tab "YAML", delete Slack's sample text completely and paste the "Text für Slack" from Distill's dialog. Then choose the workspace and "Create and Install".
4. With more than one Distill (for example at home and on a server), give each app its own name: change the line "name:" after pasting, for example to "Distill Server (nur lesen)".
5. After creating and installing, Slack may show a window for developers with steps for the "Slack CLI". Close it; nothing has to be installed. (An older Slack shows "… is ready!" with "Go to App Settings".)
6. The key Distill needs is the "User OAuth Token"; it starts with xoxp- and stands under "OAuth & Permissions" (also under "Install App"). Never the "Bot User OAuth Token" (xoxb-). The keys under "Basic Information" and the "App-Level Tokens" are not needed: do not create an app-level token. Never switch on "Token Rotation".

## Telegram: two different codes

- The web login code: my.telegram.org (where the owner gets api_id and api_hash) sends it into the Telegram app. It is a mix of letters and digits, and the message speaks of "Web". It is only for that web page.
- The login code for Distill: digits only, usually five, in the Telegram app in the chat "Telegram" (normally not by SMS). Only this one goes into Distill's dialog; a code with letters there is the web code.
- The code step shows the last two digits of the number the code was asked for. "Nummer ändern" cancels the waiting sign-in and goes back to the number; for a new account through the entry, because Distill does not keep the api_hash and needs it again.
- When Telegram answers a new-code request with "no further delivery": no SMS will come; the code is only in the Telegram app, chat "Telegram", and a code already received stays valid. If nothing arrives, wait and try once later: Telegram slows down repeated requests. The assistant does not guess why Telegram sends nothing.

## Microsoft

Picking the address from Microsoft's account list on the code page can fail with "Ihre Anforderung kann nicht abgeschlossen werden"; typing the address works. "Code kopieren und Microsoft öffnen" copies the code and opens the page in one click (see "Microsoft mailboxes").
