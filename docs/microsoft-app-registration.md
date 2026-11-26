# Microsoft-Anmeldung für Distill einrichten (App-Registrierung)

> Stand 2026-11-26. **Diese Schritte hat noch niemand am echten Portal durchgeführt.** Die Anleitung unterscheidet vier Arten von
> Aussagen:
>
> - **[geprüft]**: so steht es in Microsofts eigener Dokumentation (learn.microsoft.com, support.microsoft.com). Die Quelle und ihr
>   Datum stehen dabei ("Stand" = das Datum, das die Seite selbst nennt; "undatiert" = die Seite nennt keins). Gelesen am 2026-11-26.
>   "Geprüft" heisst: so steht es in der Dokumentation, nicht: es wurde im Portal ausprobiert.
> - **[Nebenquelle]**: kein Microsoft-Dokument, sondern zum Beispiel eine Antwort im Microsoft-Forum (Microsoft Q&A) oder eine
>   Marketingseite. Ein Hinweis, kein Beleg.
> - **[laut Plan, vor dem ersten Versuch am echten Portal zu prüfen]**: so steht es im Plan für Distill (Stufe 1a2), aber niemand hat es
>   im Portal gesehen. Menünamen, Knopfbeschriftungen und Einstellungen können abweichen. Wer die Anleitung durchgeht, korrigiert
>   sie danach (Schritt 6 im Abschnitt "Erster Versuch").
> - **offen**: Die Dokumentation sagt dazu nichts oder widerspricht sich. Nicht raten, am echten Portal klären.

## Wozu das Ganze

Distill liest Microsoft-Postfächer (Outlook.com, Hotmail, Live, Microsoft 365) über IMAP mit OAuth2 (SASL XOAUTH2) statt mit
einem Passwort. Dafür muss bei Microsoft einmalig eine Anwendung registriert sein. Ihre Anwendungs-ID (englisch "Application
(client) ID" oder "Client-ID") schickt Distill bei der Anmeldung mit. Es gibt **kein Client-Geheimnis**: Distill ist ein
öffentlicher Client und meldet sich per Gerätecode an (Distill zeigt dir einen kurzen Code, den du auf einer Seite von Microsoft
eingibst).

**[geprüft]** Distill verlangt genau diese Berechtigungen: `https://outlook.office.com/IMAP.AccessAsUser.All` (IMAP-Zugriff auf das
Postfach) und `offline_access` (damit Microsoft einen Erneuerungs-Token ausgibt, mit dem Distill nicht jedes Mal neu fragen muss).
Quelle: [Authenticate an IMAP, POP or SMTP connection using OAuth](https://learn.microsoft.com/en-us/exchange/client-developer/legacy-protocols/how-to-authenticate-an-imap-pop-smtp-application-by-using-oauth)
(Stand 2021-09-21; die Seite wurde laut Seitenkopf zuletzt 2025-10-17 aktualisiert). Dort steht: Die Anmeldung per OAuth2 für IMAP, POP
und SMTP gilt "for both Microsoft 365 ... and Outlook.com users", die Scope-Angabe muss die Outlook-Adresse enthalten, und als Ablauf ist
ausdrücklich auch der Gerätecode ("OAuth2 device authorization grant flow") genannt.

**[geprüft]** Die IMAP-Angaben für Outlook.com: Server `outlook.office365.com`, Port 993, Verschlüsselung SSL/TLS, Anmeldeart
"OAuth2/Modern Auth"; die Seite sagt wörtlich "Outlook.com requires the use of Modern Auth / OAuth2". Quelle:
[POP, IMAP, and SMTP settings for Outlook.com](https://support.microsoft.com/en-us/office/pop-imap-and-smtp-settings-for-outlook-com-d088b986-291d-42b8-9564-9c414e2aa040)
(undatiert). Die Anmeldeadressen für den Gerätecode liegen unter `login.microsoftonline.com/{tenant}/oauth2/v2.0/`
([OAuth 2.0 device authorization grant](https://learn.microsoft.com/en-us/entra/identity-platform/v2-oauth2-device-code), Stand 2025-01-04).

## Was Distill mit der Berechtigung darf, und was nicht

- Distill öffnet nur den Ordner INBOX und nur **lesend**, holt neue Mails und fasst sie zusammen. Es sendet nie eine Mail und ändert
  nie etwas im Postfach (nichts löschen, verschieben, markieren, ablegen).
- Ehrlich gesagt: Die Berechtigung `IMAP.AccessAsUser.All` heisst bei Microsoft technisch "IMAP-Zugriff als der Benutzer" und ist
  **nicht auf Lesen beschränkt**. Die Zustimmungsseite von Microsoft sagt dir deshalb vermutlich nicht "nur lesen" zu (**[laut Plan, vor dem ersten Versuch am echten Portal zu prüfen]**). Dass Distill nur liest, sichert
  Distill selbst: Der Ordner wird nur lesend geöffnet, der Code enthält keine Funktion zum Senden oder Ändern, und ein
  automatischer Test (`NoSendCodeGuardTests`) schlägt bei jedem Testlauf an, wenn so etwas auftaucht. Das ist ein Versprechen des
  Programms, keine Sperre bei Microsoft.
- Eine Berechtigung zum Senden (zum Beispiel `SMTP.Send`) fordert Distill nicht an.
- Was Microsoft von Distill erfährt: dass eine Anwendung mit dieser Anwendungs-ID im Namen deines Kontos angemeldet ist, und
  wann sie sich anmeldet, ihren Token erneuert und auf das Postfach zugreift. Mail-Texte schickt Distill nicht an Microsoft; sie gehen nur an
  den KI-Anbieter, den du gewählt hast.

## Ich habe nur ein persönliches Microsoft-Konto (Hotmail, Outlook.com) und kein Azure-Konto

Das ist der Fall des Besitzers: Adressen bei hotmail.com oder hotmail.ch, angezeigt als "Outlook.com"-Konten, mit Microsoft-365-Family-Abo,
kein Azure-Konto, kein Firmen- oder Schulverzeichnis. **Dein Microsoft-365-Family-Abo hilft hier nicht:** Es ist ein Verbraucher-Abo und
bringt kein Verzeichnis (Microsoft Entra) mit; belegt ist das nirgends ausdrücklich, aber keine der gelesenen Seiten nennt es als Weg.

**Was Microsoft für die Registrierung verlangt.** Eine Anwendung lässt sich nur in einem **Verzeichnis (Tenant)** registrieren.

- **[geprüft]** [How to Register an App in Microsoft Entra ID](https://learn.microsoft.com/en-us/entra/identity-platform/quickstart-register-app)
  (Stand 2026-05-14), Voraussetzungen: "An Azure account that has an active subscription" (mit Link zum kostenlosen Azure-Konto),
  mindestens die Rolle "Application Developer", und ein "workforce or external tenant"; "You can use your **Default Directory**".
- **[geprüft]** [Create a Microsoft Entra tenant](https://learn.microsoft.com/en-us/entra/identity-platform/quickstart-create-new-tenant)
  (Stand 2025-04-16): Wer kein Verzeichnis hat, sieht im Entra-Admin-Center unter seinem Kontonamen nur eine lange Nummer (GUID) und
  "won't be able to do actions like registering apps until you create a Microsoft Entra tenant".
- **[geprüft]** [Quickstart - Access and create new tenant](https://learn.microsoft.com/en-us/entra/fundamentals/create-new-tenant) (Stand 2026-07-29):
  "Only paid customers can create a new Workforce tenant in Microsoft Entra ID"; wer nur ein kostenloses Verzeichnis oder ein Testabo hat,
  kann keine weiteren anlegen. Der Hinweis dort für alle ohne Verzeichnis: ein kostenloses Azure-Konto eröffnen.
- **[Nebenquelle]** Früher konnte man mit einem persönlichen Konto eine Anwendung "ausserhalb eines Verzeichnisses" registrieren. Das ist
  abgeschafft: Eine Microsoft-Mitarbeiterin bzw. ein Mitarbeiter (Moderator) schreibt am 2024-06-06 im Microsoft-Forum, ab **Juni 2024** müsse
  jede neue Anwendung in einem Verzeichnis liegen; das Portal habe ein Banner gezeigt: "Starting June 2024, you will be required to create
  all applications inside of a directory. Get your own directory by joining the M365 Developer Program or signing up for Azure."
  Bestehende Anwendungen seien nicht betroffen. Quelle: [Microsoft Q&A, Frage 1663127](https://learn.microsoft.com/en-us/answers/questions/1663127/question-regarding-notification-about-being-requir).
  Eine Microsoft-Dokumentationsseite mit diesem Datum habe ich nicht gefunden. Die Quickstart-Seite oben (Stand 2026-05-14) stützt es aber:
  Sie verlangt ein Azure-Konto und ein Verzeichnis.

**Der günstigste Weg: ein kostenloses Azure-Konto.** Du brauchst kein Azure-Abo für Dienste, nur das Konto, das ein Verzeichnis liefert.

- **[Nebenquelle]** Anforderungen laut Microsofts Azure-Seite (azure.microsoft.com, [Free account FAQ](https://azure.microsoft.com/en-gb/free/free-account-faq/),
  undatiert; eine Marketingseite, kein Dokumentationsartikel): "All you need is a phone number, a credit card or a debit card (non-prepaid),
  and a Microsoft account or a GitHub account." Also: **Handynummer ja, Karte ja (keine Prepaid-Karte), Microsoft-Konto (dein Hotmail-Konto
  genügt)**. Es wird nichts abgebucht, aber eine vorübergehende Prüfbuchung von etwa einem Dollar kann erscheinen. Pro neuem Kunden gibt es
  ein Gratiskonto mit 200 Dollar Guthaben für 30 Tage; wer nicht auf "Pay-as-you-go" umstellt, dessen Konto wird danach gesperrt.
  In Hongkong und Brasilien werden nur Kreditkarten akzeptiert.
- **offen:** Ob das Gratiskonto beim Anlegen **automatisch ein Verzeichnis** bekommt, steht auf keiner gelesenen Microsoft-Seite
  ausdrücklich (die Azure-FAQ äussert sich nicht dazu). Die Quickstart-Seite spricht nur vom "Default Directory". [Nebenquelle] Forum-Antworten
  sagen, das Anlegen eines Azure-Abos erzeuge für ein persönliches Konto automatisch ein Verzeichnis. Prüfe das nach der Anmeldung (Schritt 3).
- **offen, und das ist die wichtigste offene Frage:** Was passiert mit der App-Registrierung und den Anmeldungen, wenn die 30 Tage des
  Gratiskontos um sind und du nicht umstellst? Dokumentiert ist nur: "When a subscription expires, the trusted instance remains"
  ([Add an existing Azure subscription to your tenant](https://learn.microsoft.com/en-us/entra/fundamentals/how-subscriptions-associated-directory), Stand 2026-06-19),
  das Verzeichnis bleibt also; ob eine App-Registrierung darin weiter funktioniert, steht dort nicht. Bis das geklärt ist: **nicht davon
  ausgehen, dass es dauerhaft kostenlos bleibt**, und nichts auf "Pay-as-you-go" umstellen, ohne es dem Owner zu sagen.
- **[Nebenquelle]** Das "Microsoft 365 Developer Program" (ein Gratis-Testverzeichnis) wird im Portal-Banner genannt, aber Berichte im
  Microsoft-Forum sagen, die Aufnahme sei jetzt an Bedingungen geknüpft und vielen werde "You don't currently qualify for a sandbox
  subscription" angezeigt. Nicht als sicherer Weg einplanen.

**Die Schritte, der Reihe nach:**

1. Auf `https://entra.microsoft.com` mit dem Hotmail-Konto anmelden. Oben rechts steht unter dem Kontonamen entweder ein Verzeichnisname
   (dann gleich weiter mit Schritt 4) oder nur eine lange Nummer (dann gibt es noch kein Verzeichnis: Schritt 2).
2. Ein kostenloses Azure-Konto eröffnen (`https://azure.microsoft.com/pricing/purchase-options/azure-account`), mit demselben Microsoft-Konto.
   Handynummer und Karte bereithalten, auf der Anmeldeseite genau lesen, was Microsoft zur Karte schreibt, und nichts dazubuchen.
3. Danach wieder auf `https://entra.microsoft.com` anmelden und prüfen, ob jetzt ein Verzeichnis angezeigt wird (zum Beispiel "Default
   Directory", die Anzeige oben rechts oder das Zahnrad-Symbol "Settings" > "Directories + subscriptions"). **Erscheint keins oder verlangt das
   Portal ein bezahltes Abo: aufhören, nichts buchen, melden und mitteilen, was das Portal zeigt.**
4. **Mehrstufige Anmeldung kann verlangt werden.** [geprüft] Bei neuen Verzeichnissen sind die "Security defaults" standardmässig an
   ([Security defaults](https://learn.microsoft.com/en-us/entra/fundamentals/security-defaults), Stand 2025-07-21, Seite zuletzt geändert 2026-10-16), mit 24 Stunden Schonfrist;
   danach verlangen sie für Entra-Admin-Center und Azure-Portal eine zweite Bestätigung (Microsoft Authenticator). Ob das auch für das
   Konto gilt, das das Verzeichnis anlegt, steht dort nicht: **offen**. Halte den Authenticator auf dem Handy bereit.
5. Die Anwendung registrieren, wie in "Schritte im Portal" unten beschrieben. Als Kontotyp "Any Entra ID Tenant + Personal Microsoft accounts" wählen
   (siehe dort).
6. **Gerätecode kann gesperrt sein.** [geprüft] Dieselbe Seite: "Starting July 1, 2026, all new Microsoft Entra tenants block device code
   flow as part of security defaults." Dein Verzeichnis wäre neu, also betroffen. **offen**, ob diese Sperre für die Anmeldung eines
   *persönlichen* Kontos an deiner Anwendung überhaupt greift: Die Sperre gilt laut Seite für "authentication requests that use device
   code flow" in einem Verzeichnis mit aktiven Security defaults; ob sie auch Konten trifft, die nicht im Verzeichnis liegen, steht nicht da.
   Zeigt die Anmeldung bei Microsoft beim ersten Versuch eine Sperre (Hinweis auf Richtlinie, Sicherheitsstandards oder blockierten Ablauf), ist das
   die wahrscheinliche Ursache. Die dokumentierte Stelle zum Ausschalten: Entra-Admin-Center > Entra ID > Overview > Properties > "Manage
   security defaults" > "Disabled (not recommended)". **Das ist ein Sicherheitsentscheid:** Es schaltet auch die zweite Bestätigung für
   alle Konten im Verzeichnis ab (bei dir wäre das nur dein eigenes). Nicht vorab ausschalten; erst tun, wenn die Sperre sichtbar ist und
   der Owner zugestimmt hat.
7. Anwendungs-ID eintragen und weiter bei "Erster Versuch" (IMAP in Outlook.com einschalten, dann Anmeldung testen).

## Schritte im Portal

Quellen: [How to Register an App in Microsoft Entra ID](https://learn.microsoft.com/en-us/entra/identity-platform/quickstart-register-app)
(Stand 2026-05-14) und [Register an application with the Microsoft identity platform](https://learn.microsoft.com/en-us/graph/auth-register-app-v2)
(Stand 2026-01-22). **Die Menünamen weichen zwischen den beiden Seiten leicht ab** (sie nennen "Entra ID > App registrations" bzw. "Identity >
Applications > App registrations"); suche im Portal einfach nach "App registrations".

1. **[geprüft]** Das Entra-Admin-Center öffnen (`https://entra.microsoft.com`) und mit dem Konto anmelden, das das Verzeichnis besitzt
   (mindestens die Rolle "Application Developer"; wer das Verzeichnis angelegt hat, ist automatisch Global Administrator, Stand 2026-07-29).
2. **[geprüft]** Zu "App registrations" gehen und "New registration" wählen.
3. Name: zum Beispiel `Klacks Distill`.
4. **[geprüft]** Unter "Supported account types" (so heisst das Feld) gibt es laut Quickstart (Stand 2026-05-14) vier Auswahlen:
   "Single tenant only - <dein Verzeichnis>", "Multiple Entra ID tenants", **"Any Entra ID Tenant + Personal Microsoft accounts"** und
   **"Personal accounts only"**. Die Graph-Seite (Stand 2026-01-22) nennt dieselben vier anders: "Accounts in this organizational directory only",
   "Accounts in any organizational directory", **"Accounts in any organizational directory and personal Microsoft accounts"** und
   **"Personal Microsoft accounts"**. Beschreibung dort: "Personal Microsoft accounts include Skype, Xbox, Live, and Hotmail accounts".
   **Empfehlung: "Any Entra ID Tenant + Personal Microsoft accounts"** (bzw. "Accounts in any organizational directory and personal Microsoft accounts").
   Das ist die Wahl, die Microsoft ausdrücklich als "multitenant app that supports both organizational and personal Microsoft accounts" beschreibt,
   deckt Outlook.com (Hotmail) **und** Microsoft 365 ab und passt zum ausgelieferten Tenant `common` (siehe unten).
   "Personal accounts only" würde für deine Hotmail-Postfächer vermutlich auch genügen, aber **offen**: Welche Tenant-Adresse (`common`, `consumers`) dazu
   passt, steht auf keiner gelesenen Seite. Die technische Bezeichnung der vier Werte (`AzureADMyOrg`, `AzureADMultipleOrgs`,
   `AzureADandPersonalMicrosoftAccount`, `PersonalMicrosoftAccount`) steht in
   [Change the account types supported by an application](https://learn.microsoft.com/en-us/entra/identity-platform/howto-modify-supported-accounts) (Stand 2023-09-15);
   sie lässt sich dort im Manifest nachträglich ändern.
5. Umleitungs-URI (Redirect URI): leer lassen. **[geprüft]** Die Graph-Seite sagt: "Don't enter anything for Redirect URI (optional)" bei der ersten
   Registrierung. Dass die Gerätecode-Anmeldung keine braucht, stützt auch die Desktop-Seite ("none of which requires a redirect URI",
   [Configure desktop apps](https://learn.microsoft.com/en-us/entra/identity-platform/scenario-desktop-app-configuration), Stand 2024-04-09).
6. Registrieren. Auf der Übersichtsseite die "Application (client) ID" kopieren: das ist die Anwendungs-ID für Distill.
7. **[geprüft]** Öffentlicher Client einschalten: "Under **Manage**, select **Authentication**. Under **Advanced settings**, for **Allow public client flows**, select **Yes**.
   Select **Save**." (Quelle: [Configure desktop apps](https://learn.microsoft.com/en-us/entra/identity-platform/scenario-desktop-app-configuration), Stand 2024-04-09).
   Eine ältere MSAL-Seite nennt die Einstellung noch "Treat application as a public client" ([MSAL.NET device code flow](https://learn.microsoft.com/entra/msal/dotnet/acquiring-tokens/desktop-mobile/device-code-flow),
   Stand 2025-05-20); heute heisst sie "Allow public client flows". Einschalten schadet nicht. Ob das Portal im Detail so aussieht: **[laut Plan, vor dem ersten Versuch am echten Portal zu prüfen]**.
8. Unter "API permissions" die delegierte Berechtigung `IMAP.AccessAsUser.All` hinzufügen (laut Plan unter "APIs my organization uses",
   "Office 365 Exchange Online", "Delegated permissions"). **offen:** Microsoft beschreibt diesen Weg ("APIs my organization uses" > "Office 365 Exchange Online")
   nur für *Anwendungs*-Berechtigungen ohne Benutzer (Seite "Authenticate an IMAP, POP or SMTP connection using OAuth"); für die *delegierte* Berechtigung
   steht er dort nicht. Dokumentiert ist allgemein, dass delegierte Berechtigungen auch erst bei der Anmeldung angefordert werden können
   ("Dynamic: request individual permissions at sign-in", [Overview of permissions and consent](https://learn.microsoft.com/en-us/entra/identity-platform/permissions-consent-overview), Stand 2025-03-18);
   der Eintrag im Portal ist also vielleicht gar nicht nötig, für IMAP ist das aber nicht belegt. `offline_access` fordert Distill bei der Anmeldung selbst an.
   [Nebenquelle] Im Forum (Microsoft Q&A, 2023-07-24, ohne Antwort) schreibt jemand ohne Verzeichnis, er sehe "APIs my organization uses" nicht und könne nur
   `https://graph.microsoft.com/IMAP.AccessAsUser.All` hinzufügen; ein anderer Beitrag (2024-03-08, ebenfalls ohne Antwort) berichtet, Tokens mit dem
   Graph-Scope würden die IMAP-Anmeldung nicht bestehen, Tokens mit `https://outlook.office.com/IMAP.AccessAsUser.All` schon. Distill nutzt den Outlook-Scope, wie die offizielle Seite.
   **Wenn der Eintrag im Portal fehlt: nicht den Graph-Eintrag nehmen, sondern melden.**
9. **Kein** Client-Geheimnis und kein Zertifikat anlegen ("Certificates & secrets" bleibt leer).

## Gerätecode-Anmeldung und die Tenant-Adresse (`common` oder `consumers`)

- **[geprüft]** Die Protokollseite ([OAuth 2.0 device authorization grant](https://learn.microsoft.com/en-us/entra/identity-platform/v2-oauth2-device-code), Stand 2025-01-04) nennt
  als Tenant-Wert ausdrücklich `/common`, `/consumers` oder `/organizations` und beschreibt das Verhalten für persönliche Konten:
  "If the user authenticates with a personal account, using `/common` or `/consumers`, they're asked to sign in again in order to transfer
  authentication state to the device." Der Code ist 15 Minuten gültig. Ein Hinweis darauf, dass ein persönliches Konto nicht gehe, steht dort nicht.
- **[geprüft]** Die MSAL.NET-Seite (Stand 2025-05-20) bestätigt: Gerätecode gehe mit Arbeits- und Schulkonten (`/organizations`) **und** mit persönlichen
  Konten (`/common` oder `/consumers`). **Dieselbe Seite widerspricht sich aber:** Ein Codekommentar nennt den Fehler `AADSTS90133`, "Device Code flow is not supported
  under /common or /consumers endpoint", und verlangt eine "tenanted" Adresse. Der Fehlercode steht nicht in Microsofts Fehlerliste
  ([Authentication & authorization error codes](https://learn.microsoft.com/en-us/entra/identity-platform/reference-error-codes), Stand 2025-02-03). Der Kommentar
  stammt vermutlich aus der Zeit vor der Unterstützung persönlicher Konten, **belegt ist das nicht**. Zeigt Microsoft beim ersten Versuch `AADSTS90133`,
  ist das der Anhaltspunkt: dann ist `common` falsch und `consumers` (oder die Verzeichnis-ID) zu versuchen.
- Was der Tenant-Wert bedeutet: `common` = persönliche **und** Firmenkonten; `consumers` = nur persönliche Konten; `organizations` = nur Firmenkonten
  (die Seite listet die drei Werte; die Erklärung folgt dem Plan, ausdrücklich erklärt wird es auf den gelesenen Seiten nicht). Welcher Kontotyp der Registrierung
  zu welchem Wert passt, ist **offen** (siehe Schritt 4 oben). Die ausgelieferte Einstellung `common` ändern wir nicht, solange nichts dagegen spricht.
- Zusätzlich [geprüft]: Die Antwort enthält kein `verification_uri_complete`; Distill braucht es nicht (es nutzt `verification_uri` und `user_code`).

## Die Anwendungs-ID in Distill eintragen

Die ID ist **kein Geheimnis**, aber die Einstellung ist **lokal**: Sie steht nur auf diesem Rechner, in den User Secrets des
Api-Projekts, und nie in einer Datei im Repository (in `appsettings.json` steht nur ein leerer Platzhalter).

Der einfache Weg: `scripts\start-distill.ps1 -MicrosoftEinrichten` starten. Das Skript fragt dann nach der ID ("Anwendungs-ID von Microsoft")
und speichert sie so wie Zeitzone und Notizsprache. Enter überspringt die Frage (zum Beispiel solange du noch keine ID hast). Ohne den
Schalter fragt das Skript nie nach der ID; fehlt sie, zeigt es nur einen Hinweis. Ist schon eine ID gespeichert, fragt es mit dem Schalter
zuerst, ob es sie ersetzen soll (Enter = behalten); ohne den Schalter fasst es sie nicht an.

Von Hand geht es im Ordner des Repositorys (dort, wo `README.md` liegt) mit dem folgenden Befehl. Ersetze vorher
`00000000-0000-0000-0000-000000000000` durch deine Anwendungs-ID; die Anführungszeichen bleiben stehen:

```powershell
dotnet user-secrets set MicrosoftSignIn:ClientId "00000000-0000-0000-0000-000000000000" --project .\Klacks.Distill.Api
```

Eine falsch eingetragene, aber formal gültige ID merkt Distill nicht selbst; erst Microsoft lehnt sie ab. Antwortet Microsoft dabei mit `invalid_client` oder `unauthorized_client`, meldet Distill, Microsoft habe die Anwendung abgelehnt, und verweist auf diese Anleitung (API: Status 412); bei jeder anderen Ablehnung meldet es nur, Microsoft habe die Anmeldung nicht gestartet. Welche Antwort Microsoft bei einer falschen ID wirklich gibt, ist **nicht geprüft**. Am einfachsten ersetzt du sie mit `start-distill.ps1 -MicrosoftEinrichten` (vorher die API mit Strg+C beenden): Das Skript fragt bei einer gespeicherten ID, ob es sie ersetzen soll. Der Befehl oben geht auch.

Die API liest die Einstellung nur beim Start. Nach dem Eintragen die API also neu starten (Strg+C im Fenster der API, dann
`start-distill.ps1`). Ohne ID lehnt Distill jede Microsoft-Anmeldung ab und fragt Microsoft gar nicht erst.

**Die ID oder den Tenant später ändern:** Das ist keine Kleinigkeit. Der gespeicherte Erneuerungs-Token gehört zur Anwendung, mit
der er ausgestellt wurde. Wer die ID oder den Tenant wechselt, muss mit grosser Wahrscheinlichkeit jedes Microsoft-Postfach neu
anmelden (im Skript `smoke-setup.ps1`: Postfach wählen, dann «a»; Notizen und Lesestand bleiben erhalten). Das ist eine
Erwartung, noch nicht ausprobiert. [geprüft] Die Seite [Refresh tokens](https://learn.microsoft.com/en-us/entra/identity-platform/refresh-tokens) (Stand 2025-11-05)
sagt: "Refresh tokens are bound to a combination of user and client" (Nutzer und Anwendung); das stützt die Erwartung für einen Wechsel der ID.

Der Tenant steht in `MicrosoftSignIn:Tenant` und ist `common` (so ausgeliefert). Was dazu gilt, steht im Abschnitt "Gerätecode-Anmeldung und die
Tenant-Adresse" oben. Erlaubt sind für den Tenant nur Buchstaben, Ziffern, Punkte und Bindestriche (höchstens 100 Zeichen).

## Erster Versuch (Reihenfolge)

1. Verzeichnis und Anwendung einrichten (bei nur persönlichem Konto: Abschnitt "Ich habe nur ein persönliches Microsoft-Konto", sonst Azure-Konto
   und "Schritte im Portal"). Dabei notieren, was das Portal wirklich zeigt.
2. Die Anwendungs-ID eintragen und die API neu starten (siehe oben).
3. **IMAP im Postfach einschalten.** **[geprüft]** Auf der Microsoft-Seite
   [POP, IMAP, and SMTP settings for Outlook.com](https://support.microsoft.com/en-us/office/pop-imap-and-smtp-settings-for-outlook-com-d088b986-291d-42b8-9564-9c414e2aa040)
   (undatiert) lautet der Weg: "Settings" > "Mail" > "Forwarding and IMAP"; dort unter "POP and IMAP" den Schalter "Let devices and apps use IMAP" auf
   "ON" stellen und "Save" wählen. Die Seite sagt nicht, ob der Schalter ab Werk aus ist; die frühere Aussage "ab Werk ausgeschaltet" ist damit **offen**.
   Bei Microsoft 365 entscheidet deine IT, ob IMAP für das Postfach erlaubt ist (**[laut Plan, vor dem ersten Versuch zu prüfen]**).
4. `scripts\smoke-setup.ps1`: Postfach hinzufügen (bei einer Microsoft-Adresse schlägt das Skript die Microsoft-Anmeldung vor). Das
   Skript zeigt eine Adresse von Microsoft und einen Code. Adresse im Browser öffnen, Code eingeben, mit **genau dem Microsoft-Konto
   dieses Postfachs** anmelden und die Frage bestätigen. [geprüft] Bei einem persönlichen Konto verlangt Microsoft dabei laut Protokollseite
   (Stand 2025-01-04) eine **zweite Anmeldung** auf der Gerätecode-Seite; das ist normal. Das Skript wartet und testet das Postfach danach sofort.
5. `scripts\smoke-run.ps1`: ein Lauf.
6. Beim Abschluss die Anleitung korrigieren: bestätigte Aussagen als geprüft kennzeichnen, abweichende berichtigen.

## Gut zu wissen

- **Zustimmungsseite und "nicht verifiziert".** [geprüft] Ist der Herausgeber einer Anwendung nicht von Microsoft verifiziert, zeigt die Zustimmungsseite
  statt eines Herausgebernamens "Unverified" ([Consent experience for applications](https://learn.microsoft.com/en-us/entra/identity-platform/application-consent-experience), Stand 2025-02-27).
  [geprüft] Eine Verifizierung kommt für dich nicht in Frage: Sie verlangt ein verifiziertes Konto im Microsoft AI Cloud Partner Program, ein
  Entra-Arbeits- oder Schulkonto als Registrierer und eine Domain, und "Apps that are registered by using a Microsoft account can't be publisher verified"
  ([Publisher verification overview](https://learn.microsoft.com/en-us/entra/identity-platform/publisher-verification-overview), Stand 2024-08-13). Plane also mit "Unverified".
  [geprüft] Dieselbe Seite: Ist die "risk-based step-up consent" im Verzeichnis eines Nutzers eingeschaltet, kann er neue, nicht verifizierte Multitenant-Apps nicht
  zustimmen und sieht eine Warnung; das betrifft Verzeichnisse (Firmenkonten). **offen:** Was genau ein *persönliches* Konto auf der Zustimmungsseite sieht und ob es selbst
  zustimmen kann, steht nirgends. Allgemein gilt: "Users can consent for their data" (Seite "Overview of permissions and consent", Stand 2025-03-18); für ein persönliches Konto
  gibt es keinen Administrator, der dazwischen stehen könnte. Erwartung: Du stimmst selbst zu, mit einem Hinweis auf nicht verifizierten Herausgeber. Noch nicht gesehen.
- Bei Microsoft 365 kann die IT die Zustimmung für solche Anwendungen sperren oder IMAP für das Postfach ausschalten. Dann muss die
  IT die Anwendung freigeben beziehungsweise IMAP erlauben. **[laut Plan, vor dem ersten Versuch zu prüfen]**
- Meldet sich Distill mit "Der Mailserver hat die Anmeldung abgelehnt", obwohl die Anmeldung bei Microsoft geklappt hat, sind es meist
  zwei Gründe: IMAP ist im Postfach aus, oder du hast dich bei Microsoft mit einem anderen Konto angemeldet als dem der Mail-Adresse.
  In diesem Fall speichert Distill nichts.
- Der Code, den Distill anzeigt, ist kein Passwort und gilt nur kurz (höchstens 15 Minuten). Es laufen höchstens drei Anmeldungen
  gleichzeitig. Distill schreibt den Code in keine Datei und in kein Protokoll.
- Der Erneuerungs-Token liegt verschlüsselt in der Datenbank von Distill (der Schlüssel liegt ausserhalb der Datenbank), der
  Zugangs-Token nur im Arbeitsspeicher. Geht der Schlüssel verloren, kann Distill den Token nicht mehr lesen und verlangt eine neue
  Anmeldung.

## Wie oft ist eine neue Anmeldung nötig?

- **[geprüft]** Der Erneuerungs-Token ist standardmässig **90 Tage** gültig ("90 days for all other scenarios"; nur 24 Stunden für Single-Page-Anwendungen), und jeder
  Erneuerungs-Token ersetzt sich bei jeder Benutzung durch einen frischen ([Refresh tokens](https://learn.microsoft.com/en-us/entra/identity-platform/refresh-tokens), Stand 2025-11-05).
  Die Seite [Configurable token lifetimes](https://learn.microsoft.com/en-us/entra/identity-platform/configurable-token-lifetimes) (Stand 2026-04-08) nennt das als "Refresh Token Max
  Inactive Time: 90 days" (Höchstalter "Until-revoked") und sagt, dass diese Werte nicht einstellbar sind. Das heisst: **ein Token, der nie benutzt wird, läuft nach 90 Tagen ab; wer ihn
  regelmässig benutzt, bekommt jedes Mal einen neuen** (Folgerung aus diesen Sätzen, so nicht wörtlich dokumentiert). Distill erneuert bei jedem Lauf und speichert den neuen Token
  (im Code geprüft: `MailboxCredentialResolver` legt den von Microsoft zurückgegebenen neuen Erneuerungs-Token ab).
- **Nicht dokumentiert** ist, ob für **persönliche** Konten andere Werte gelten: Beide Seiten unterscheiden das nicht. Ebenso nicht dokumentiert: wie lange Distill ohne Lauf
  pausieren darf, bevor ein persönlicher Token abläuft.
- [geprüft] Microsoft kann den Token jederzeit widerrufen; eine Passwortänderung durch den Nutzer widerruft "password-based" Token (Tabelle auf der Refresh-Token-Seite). Ob das für
  per Gerätecode ausgestellte Token eines persönlichen Kontos gilt: **offen**. Distill meldet dann "NEUE ANMELDUNG NÖTIG".

## Zugriff zurückziehen

- Du kannst Distill den Zugriff jederzeit bei Microsoft entziehen, in den Einstellungen deines Microsoft-Kontos bei den Apps und
  Diensten mit Zugriff auf dein Konto. **[laut Plan, vor dem ersten Versuch am echten Portal zu prüfen: genaue Stelle und Namen]**
  [Nebenquelle] Eine Microsoft-Seite zum Trennen von LinkedIn nennt als Weg `account.microsoft.com` > "Privacy" > Übersicht > Apps mit Zugriff auf deine Daten; eine
  Seite für persönliche Konten, die das ausdrücklich beschreibt, habe ich nicht gefunden. Die Seite "My Apps portal" von Microsoft (`myapps.microsoft.com`, auch im Zustimmungsfenster
  verlinkt) gilt für Arbeits- und Schulkonten. Bei einem Firmen- oder Schulkonto kann es auch die IT tun.
- Distill merkt das beim nächsten Lauf oder Verbindungstest, überspringt das Postfach und zeigt "NEUE ANMELDUNG NÖTIG". Ob Microsoft
  den Erneuerungs-Token sofort oder erst später ablehnt, ist **nicht bekannt**.
- Löschst du ein Postfach in Distill, entfernt das nur Distills Kopie des Tokens. **Die Zustimmung bei Microsoft bleibt bestehen**,
  bis du sie dort zurückziehst.

## Für andere, die Distill selbst betreiben

- Jede Installation braucht eine eigene Anwendungs-ID aus einer eigenen App-Registrierung (öffentlicher Client, kein Geheimnis,
  Berechtigungen wie oben). Distill liefert keine eigene Anwendungs-ID mit.
- Einstellungen (Konfigurationsschlüssel `MicrosoftSignIn`): `ClientId` (leer ausgeliefert) und `Tenant` (`common`). Möglich sind
  User Secrets, Umgebungsvariablen (`MicrosoftSignIn__ClientId`) oder eine lokale, nicht eingecheckte Konfigurationsdatei. Achtung: User Secrets
  lädt .NET nur in der Umgebung `Development` (so startet `start-distill.ps1` die API). Wer die API anders startet, zum Beispiel als `Production`, muss
  die ID über eine Umgebungsvariable oder eine Konfigurationsdatei setzen; sonst wird sie ohne Warnung ignoriert, und Distill antwortet mit 409. Die ID gehört nie
  in eine eingecheckte Datei.
- Ohne gültige ID antwortet die API auf die Anmeldeaufrufe mit 409 und sendet nichts an Microsoft.

## Was noch offen ist (Stand 2026-11-26)

1. Bekommt ein kostenloses Azure-Konto eines persönlichen Kontos **automatisch ein Verzeichnis**? (Nur Forum-Hinweise.)
2. Funktioniert die App-Registrierung samt Anmeldungen **nach Ablauf der 30 Tage** des Gratiskontos weiter, ohne Umstellung auf Pay-as-you-go?
3. Greift die **Sperre des Gerätecodes** ("Security defaults", ab 2026-07-01 in neuen Verzeichnissen) bei der Anmeldung eines persönlichen Kontos?
4. Welche Tenant-Adresse (`common`, `consumers`) gehört zu "Personal accounts only"; und tritt bei `common` oder `consumers` der Fehler `AADSTS90133` auf?
5. Ist `IMAP.AccessAsUser.All` (delegiert) im Portal wählbar (und unter welcher API), oder reicht die Anforderung bei der Anmeldung?
6. Was sieht ein persönliches Konto auf der Zustimmungsseite, und kann es selbst zustimmen?
7. Gelten für persönliche Konten andere Token-Laufzeiten als die 90 Tage?
8. Ist der IMAP-Schalter in Outlook.com ab Werk aus? Wo genau entzieht man Distill den Zugriff im persönlichen Konto?
9. Verlangt das Entra-Admin-Center vom Konto, das das Verzeichnis anlegt, sofort die zweite Bestätigung (Authenticator)?
