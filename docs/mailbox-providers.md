# Mailbox provider table

The table in `Klacks.Distill.Api/Application/Constants/KnownMailProviders.cs` backs `POST /api/mailbox-settings/proposal`. Every entry was
checked on **2026-11-27** against the provider's own current documentation (fetched page text). For a domain in this table (and for the
Microsoft consumer domains) Distill makes no network request. For any other domain it reads the domain's MX records (see "Recognised from
the mail exchanger records" below; since 2026-12-10, owner finding F19); only when they name no known provider does the address get the guess
`imap.<domain>` on port 993, marked `source = Derived`.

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

## Recognised from the mail exchanger records (since 2026-12-10)

`Klacks.Distill.Api/Application/Constants/KnownMailExchangers.cs`. Why: a wildcard DNS entry made the guess `imap.klacks-software.ch`
point at an unrelated server ("server not reachable") although the domain's mail is at Hostpoint. The lookup asks the system's DNS
resolvers only for the domain's MX records (DnsClient.NET 1.8.0, Apache-2.0; 2 s per try, one retry, at most 10 records); the address never
leaves Distill and neither the address nor the domain is logged. The exchanger names are matched exactly or by an ending at a label
boundary, and only the fixed server of the table goes into the proposal (`source = MailExchanger`). All entries checked **2026-12-10** on
the provider's own pages (fetched page text):

| Provider | Exchanger hosts | Proposal | Sources |
|---|---|---|---|
| Hostpoint | `mx1.mail.hostpoint.ch`, `mx2.mail.hostpoint.ch` | `imap.mail.hostpoint.ch`, 993 TLS; password set for the address in the Control Panel; user name = full address | MX: <https://support.hostpoint.ch/de/technisches/e-mail/allgemeines-zu-e-mail/wie-kann-ich-das-cloud-office-angebot-mit-einer-externen-domain-nutzen>; IMAP, password, user name: <https://support.hostpoint.ch/en/technical/e-mail/frequently-asked-questions/e-mail-settings-at-a-glance> |
| Microsoft 365 | ending `.mail.protection.outlook.com`; ending `.mx.microsoft` | Microsoft sign-in | <https://learn.microsoft.com/en-us/microsoft-365/enterprise/external-domain-name-system-records?view=o365-worldwide> ("&lt;MX token&gt;.mail.protection.outlook.com"); `*.mx.microsoft` only with DNSSEC/DANE: <https://learn.microsoft.com/en-us/exchange/security-and-compliance/how-dane-secures-email> |
| Google Workspace | `smtp.google.com`; `aspmx.l.google.com` and endings `.aspmx.l.google.com` | `imap.gmail.com`, 993 TLS | MX `smtp.google.com`: <https://knowledge.workspace.google.com/admin/domains/set-up-mx-records-for-google-workspace>; IMAP: <https://knowledge.workspace.google.com/admin/sync/set-up-gmail-with-a-third-party-email-client>. Weaker evidence: the MX page only says older setups have values "that start with 'aspmx'" (still supported); `aspmx.l.google.com` and `alt1`..`alt4` are not listed by name |
| iCloud Mail (own domain, iCloud+) | `mx01.mail.icloud.com`, `mx02.mail.icloud.com` | `imap.mail.me.com`, 993 TLS | MX: <https://support.apple.com/en-us/102374>; IMAP: <https://support.apple.com/en-us/102525> |
| Zoho Mail | `mx.zoho.com`, `mx2.zoho.com`, `mx3.zoho.com` | `imappro.zoho.com`, 993 TLS | MX: <https://www.zoho.com/mail/help/adminconsole/configure-email-delivery.html>; IMAP: <https://www.zoho.com/mail/help/imap-access.html> |
| Infomaniak | `mta-gw.infomaniak.ch` | `mail.infomaniak.com`, 993 TLS; `appPasswordLikely` true (a separate generated mail password) | MX: <https://www.infomaniak.com/en/support/faq/2110/manage-mx-records>; IMAP and password: <https://www.infomaniak.com/en/support/faq/2427/sync-your-emails-across-all-your-devices> |
| Proton Mail | `mail.protonmail.ch`, `mailsec.protonmail.ch` | `kind = Unsupported`: IMAP only through Proton Mail Bridge, a local server on the user's own computer, paid plans only | MX: <https://proton.me/support/custom-domain-hostpoint>; Bridge: <https://proton.me/mail/bridge> |

Left out (2026-12-10): the regional Zoho exchangers (`mx.zoho.eu` and others; Zoho only says "the TLD will vary based on the DC",
although `imappro.zoho.eu` is documented), and GMX and WEB.DE (they document no MX hosts for customer-owned domains).

## Password hints in the dialog (since 2026-12-10)

The add dialog, the connection dialog and the password dialog show, by the IMAP server, what password the provider wants, next to the
password field and again after a rejected sign-in (owner finding F17). Checked **2026-12-10** on the provider's own pages:

| IMAP server | Hint | Sources (also shown as links) |
|---|---|---|
| `imap.gmail.com` | an app password from Google; Google gives app passwords only with 2-Step Verification on | <https://support.google.com/accounts/answer/185833> ("App passwords can only be used with accounts that have 2-Step Verification turned on"; it links <https://myaccount.google.com/apppasswords>). The page does not name IMAP; the Workspace page says plain user name and password is not offered, use OAuth or 2-Step Verification with an app password |
| `imap.mail.yahoo.com` | a generated app password | <https://help.yahoo.com/kb/SLN4075.html> ("Password - Generate App Password"), <https://help.yahoo.com/kb/SLN15241.html> |
| `imap.mail.me.com` | an app-specific password (needs two-factor authentication), made at account.apple.com | <https://support.apple.com/en-us/102525>, <https://support.apple.com/en-us/102654> |
| `imap.gmx.net` | switch on "POP3- und IMAP-Zugriff erlauben"; then the normal password; an app password only with two-factor authentication | <https://hilfe.gmx.net/pop-imap/einschalten.html>, <https://hilfe.gmx.net/sicherheit/2fa/einrichten.html> ("Zudem müssen Sie ein App-Passwort anlegen ..."), <https://hilfe.gmx.net/sicherheit/2fa/anwendungsspezifisches-passwort.html>. The help pages do not say outright that the normal password works without two-factor authentication; the owner connected GMX with his normal password on 2026-12-10 |
| `imap.web.de` | the same as GMX (IMAP is off by default) | <https://hilfe.web.de/pop-imap/einschalten.html> ("standardmäßig ausgeschaltet"), <https://hilfe.web.de/sicherheit/2fa/einrichten.html>, <https://hilfe.web.de/sicherheit/2fa/anwendungsspezifisches-passwort.html> |
| `imap.mail.hostpoint.ch` | the password set for the address in the Control Panel | see the Hostpoint row above |
| `imappro.zoho.com` | switch on IMAP access; with two-factor authentication an application-specific password | <https://www.zoho.com/mail/help/imap-access.html> |
| `mail.infomaniak.com` | a separate mail password generated at Infomaniak, shown only once, not the login password | <https://www.infomaniak.com/en/support/faq/2427/sync-your-emails-across-all-your-devices> |
| `imaps.bluewin.ch` | the separate e-mail password, not the Swisscom login | <https://www.swisscom.ch/en/residential/help/e-mail/setup.html> (checked 2026-11-27) |

Outlook.com, Hotmail and Microsoft 365 take no password: "Basic Authentication no longer available to access any Outlook account" since
16 September 2024 (<https://support.microsoft.com/en-us/office/modern-authentication-methods-now-needed-to-continue-syncing-outlook-email-in-non-microsoft-email-apps-c5d65390-9676-4763-b41f-d7986499a90d>);
Distill uses its Microsoft sign-in. No hint for Posteo and Telekom: their pages could not be fetched on 2026-12-10 (Posteo 403, Telekom
behind a login).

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
address; since 2026-12-10 it is recognised from its MX records when they point to Microsoft (see above).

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
