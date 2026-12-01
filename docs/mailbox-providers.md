# Mailbox provider table

The table in `Klacks.Distill.Api/Application/Constants/KnownMailProviders.cs` backs `POST /api/mailbox-settings/proposal`. Every entry was
checked on **2026-11-27** against the provider's own current documentation (fetched page text). Distill makes no network request when it
proposes a server: the table is the only source, and an address from a domain outside it gets the guess `imap.<domain>` on port 993, marked
`source = Derived`.

All entries use implicit TLS on port 993. `appPasswordLikely` is true when the provider's own page says to use an app password (or a separate
password for mail programs) for the incoming IMAP login. Where it is false, the provider's page names the normal mailbox password; a provider
may still demand an app password once two-factor authentication is on (noted below).

| Provider | Domains in the table | IMAP host | `appPasswordLikely` | Sources (own documentation) |
|---|---|---|---|---|
| Gmail | `gmail.com`, `googlemail.com` | `imap.gmail.com` | true | Host, port and "implicit SSL/TLS": <https://developers.google.com/workspace/gmail/imap/imap-smtp>. App password for apps without "Sign in with Google" (needs 2-Step Verification; Google calls it unnecessary in most cases): <https://support.google.com/accounts/answer/185833>. `googlemail.com` is the same mailbox as `gmail.com`: <https://support.google.com/mail/answer/10313> |
| Yahoo Mail | `yahoo.com`, `yahoo.co.uk`, `yahoo.fr` | `imap.mail.yahoo.com` | true | <https://help.yahoo.com/kb/SLN4075.html> (host, 993, SSL, app password as the password); the same page on Yahoo's UK, German and French help sites: <https://uk.help.yahoo.com/kb/SLN4075.html>, <https://de.hilfe.yahoo.com/kb/SLN4075.html>, <https://fr.aide.yahoo.com/kb/SLN4075.html>. Domain extensions named by Yahoo (`yahoo.co.uk`, `yahoo.fr`): <https://help.yahoo.com/kb/SLN2153.html> |
| iCloud Mail | `icloud.com`, `me.com`, `mac.com` | `imap.mail.me.com` | true | <https://support.apple.com/en-us/102525> (host, 993, SSL, app-specific password); the three domains: <https://support.apple.com/en-us/118230> |
| GMX | `gmx.net`, `gmx.de`, `gmx.ch`, `gmx.at` | `imap.gmx.net` | false | <https://hilfe.gmx.net/pop-imap/imap/imap-serverdaten.html> (host, 993, SSL). IMAP must first be switched on in the GMX settings (<https://hilfe.gmx.net/pop-imap/einschalten.html>). With two-factor authentication on, GMX wants an app password (<https://hilfe.gmx.net/sicherheit/2fa/anwendungsspezifisches-passwort.html>, seen only as a search result, not fetched). See "Weaker evidence" below for `gmx.ch` and `gmx.at` |
| WEB.DE | `web.de` | `imap.web.de` | false | <https://hilfe.web.de/pop-imap/imap/imap-serverdaten.html> (host, 993, SSL). IMAP must first be switched on in the WEB.DE settings |
| Bluewin (Swisscom) | `bluewin.ch` | `imaps.bluewin.ch` | false | <https://www.swisscom.ch/en/residential/help/e-mail/setup.html> names `imaps.bluewin.ch (port 993)` and the separate e-mail password (not the Swisscom login). The page does not say "TLS" in words; 993 is the IANA port for IMAP over implicit TLS |
| Telekom Mail | `t-online.de`, `magenta.de` | `secureimap.t-online.de` | true | <https://www.telekom.de/hilfe/apps-dienste/e-mail/posteingang-postausgang-server> (host, 993, "Sicherheit: SSL"; "Passwort für E-Mail-Programme" needed; both domains named) |
| Posteo | `posteo.de`, `posteo.net`, `posteo.ch`, `posteo.at`, `posteo.eu`, `posteo.org`, `posteo.com`, `posteo.co.uk`, `posteo.uk` | `posteo.de` | true | <https://posteo.de/en/help/how-do-i-set-up-posteo-in-an-email-client-pop3-imap-and-smtp> (host `posteo.de`, 993 TLS, app password listed). The domain list is a selection of the domains in Posteo's own configuration file <https://autoconfig.posteo.de/mail/config-v1.1.xml> |
| mailbox.org | `mailbox.org` | `imap.mailbox.org` | false | <https://kb.mailbox.org/en/private/e-mail/e-mail-configuration/> (host, 993, SSL/TLS, mailbox password); same host in <https://mailbox.org/mail/config-v1.1.xml> |

## Removed because it could not be verified from the provider's own documentation

| Provider / domain | Why it is not in the table |
|---|---|
| AOL Mail (`aol.com`) | `help.aol.com` renders its articles with JavaScript; the page text could not be fetched. Only search-engine summaries were seen, and AOL's own pages name a second host (`export.imap.aol.com`, for downloading). An `aol.com` address now gets the derived guess `imap.aol.com` |
| `ymail.com` | No Yahoo help page found that names it |
| `yahoo.de` | Yahoo's German help site shows the server, but no page names `yahoo.de` as an address domain. A `yahoo.de` address gets the derived guess `imap.yahoo.de` |
| `myyahoo.com` | Named by Yahoo, but not part of the owner's list; not added |

## Weaker evidence (kept, stated openly)

- `gmx.ch` and `gmx.at`: the host `imap.gmx.net` is confirmed by GMX's own page for `gmx.net`. No GMX page names the Swiss and Austrian
  domains. `hilfe.gmx.ch` and `hilfe.gmx.at` answer with a permanent redirect to `hilfe.gmx.net`, and Mozilla's public configuration database
  (<https://live.mozillamessaging.com/autoconfig/v1.1/gmx.ch>, a secondary source) lists both domains under the same server.
- Bluewin: see the table (TLS implied by port 993, not worded by Swisscom).

## Known gaps of the Microsoft pattern

The Microsoft consumer domain pattern is the one of `scripts/smoke-setup.ps1` (a test compares the two), not a list of every Microsoft
domain. `windowslive.com`, for example, is a real Microsoft consumer domain that the pattern does not match; such an address gets the derived
guess `imap.windowslive.com` (wrong) and the user picks "Microsoft" by hand. A company mailbox on Microsoft 365 cannot be recognised from the
address at all.

## Webmail start pages (open links)

The table in `Klacks.Distill.Api/Application/Constants/KnownWebmails.cs` gives a mail note an open link of kind `Mailbox`: the provider's webmail
start page, **never a single message**. None of these providers documents a link to one message (research of 2026-11-27,
`docs/superpowers/specs/2026-11-27-klacks-distill-open-in-source-research.md` in the parent repository, section 3; absence of documentation is not proof
that no such link exists). The link applies to a password mailbox only. An entry needs both its address domain and its IMAP server from the table
above, because `gmx.net` and `gmx.ch` share `imap.gmx.net` but have different webmail pages. The host of every start page must also be in the
allow-list `MailOpenLinkAllowList`; a test fails when a table entry is missing there.

| Domain | IMAP server | Start page | Source |
|---|---|---|---|
| `gmx.net` | `imap.gmx.net` | `https://www.gmx.net/mail/` | footer link "E-Mail" on https://www.gmx.net/ (fetched 2026-11-27) |
| `gmx.ch` | `imap.gmx.net` | `https://www.gmx.ch/mail/` | header link "E-Mail" on https://www.gmx.ch/ (fetched 2026-11-27) |
| `web.de` | `imap.web.de` | `https://web.de/email/` | link "E-Mail & Cloud" on https://web.de/ (fetched 2026-11-27; a product page, not a login form) |
| any (customers use their own domain) | `imap.mail.hostpoint.ch` | `https://office.hostpoint.ch/` | Hostpoint support, "How do I log into Cloud Office?": the login page "can also be accessed directly at https://office.hostpoint.ch" (sign-in form with e-mail address and password, fetched 2026-12-01); IMAP server `imap.mail.hostpoint.ch`, port 993, from the Hostpoint support page on the Outlook 365 configuration (search result, 2026-12-01). A link `admin.hostpoint.ch/public/<language>/auth/cloud-office?redirect=1` was not used: it answers 200 with the same shell for every language, so neither the languages nor the target could be verified |
| `icloud.com`, `me.com`, `mac.com` | `imap.mail.me.com` | `https://www.icloud.com/mail` | Apple iCloud User Guide: "Go to icloud.com/mail and sign in to your Apple Account." (search result, 2026-11-27) |

Not in the table (no link): `gmx.de` and `gmx.at` (no page of GMX names their webmail address), Yahoo (only secondary sources), Bluewin,
Telekom, Posteo, mailbox.org and every other provider. Gmail is not in this table: a mailbox on `imap.gmail.com` gets the Gmail search
link or the Gmail start page (`docs/api.md`, "Open links of mail notes"). A Microsoft mailbox gets no webmail start page; its link comes from the
open links in Outlook.
