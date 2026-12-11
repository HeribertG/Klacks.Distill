# Own application ids and access keys

Some channels need an "application" at the provider: a registration that says which program reads. Who brings it differs per channel.

## Microsoft: "Erweitert", "Eigene Anwendungs-ID" (optional)

Distill ships its own registration at Microsoft ("Klacks Distill"), so the Microsoft sign-in works without any preparation. Most owners never need an own id and should leave the field empty: then "Im Moment gilt der Standard von Distill".

An own application id is only for someone who registered an own application at Microsoft, for example a professional or an organisation that wants the mailboxes to sign in through its own registration. Such a registration needs no client secret (Distill signs in with a device code) and the permissions IMAP.AccessAsUser.All and offline_access, plus Mail.ReadBasic for "Öffnen in Outlook"; the repository guide docs/microsoft-app-registration.md walks through it.

Where: Einstellungen, Konten, "Erweitert": the field "Eigene Anwendungs-ID", the icons "Speichern" and "Standard verwenden". Both need a fresh confirmation of the owner's sign-in.

Risks: after a change every Microsoft mailbox has to sign in again, because Microsoft binds a sign-in to the application id. A wrong id makes Microsoft reject the application; "Standard verwenden" goes back to Distill's id at once. Only letters, digits and hyphens are accepted.

## Telegram: api_id and api_hash (required)

Telegram demands that every program has its own access, so Distill ships none. The owner creates it once on my.telegram.org ("API development tools"; the word "Telegram" must not be in the app title) and copies "App api_id" (a number) and "App api_hash" (32 characters 0-9 and a-f). There is only one such access per phone number; if one exists, take it. Never pass the two values on or publish them. Distill stores the api_hash encrypted and the api_id as a number and never shows them again. A renewed sign-in uses the stored access; after creating a new access on my.telegram.org the owner removes the account in Distill and adds it again.

## Slack: an own small app (required)

The owner creates an own Slack app "Distill (nur lesen)" from the text Distill shows (about five minutes; see the Slack stumbles in the channel setup tips). The app belongs to the owner; Distill only gets its User OAuth Token (xoxp-) and stores it encrypted. In a company Slack somebody may have to approve the app first.

## Mastodon: an own application (required)

In the instance's settings, area "Entwicklung" (Development), the owner creates an application with only the rights read:notifications and profile and copies its access token. If the application is deleted there, Distill can no longer read: create a new one and enter its token with the icon "Schlüssel erneuern" of the account (same account, same instance).

## Discourse and Misskey: no key to copy

The owner confirms a code (Discourse) or a page (Misskey) on the forum or server, which then gives Distill a read-only access named "Klacks Distill (read-only)". It is withdrawn there: Discourse in the forum's settings under "Sicherheit", Misskey in the list of authorised applications. Distill never removes it itself.

The assistant never asks for an id, a hash, a token or a code and cannot enter one; it explains the steps.
