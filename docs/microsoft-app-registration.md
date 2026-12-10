# Microsoft-Anmeldung für Distill einrichten (App-Registrierung)

> Stand 2026-11-27. **Diese Schritte wurden einmal am echten Portal durchgeführt, am 2026-11-27**, mit einem persönlichen
> Microsoft-Konto (eine hotmail.com-Adresse, Microsoft 365 Family, kein Azure-Abonnement), das schon ein Verzeichnis besass. Was
> dabei zu sehen war, trägt die Marke "am echten Portal gesehen"; alles andere ist weiter nur dokumentiert oder erwartet. Ein einzelner
> Durchlauf mit einem einzigen Konto beweist nichts über andere Konten oder neuere Verzeichnisse. Die Anleitung unterscheidet fünf
> Arten von Aussagen:
>
> - **[am echten Portal gesehen, 2026-11-27]**: so war es bei diesem einen Durchlauf im Portal und bei Microsoft zu sehen. Nur das
>   Gesehene, nicht mehr. Wo es einer Dokumentationsquelle widerspricht oder eine offene Frage klärt, steht das neben der Quelle.
> - **[geprüft]**: so steht es in Microsofts eigener Dokumentation (learn.microsoft.com, support.microsoft.com). Die Quelle und ihr
>   Datum stehen dabei ("Stand" = das Datum, das die Seite selbst nennt; "undatiert" = die Seite nennt keins). Gelesen am 2026-11-26.
>   "Geprüft" heisst: so steht es in der Dokumentation, nicht: es wurde im Portal ausprobiert.
> - **[Nebenquelle]**: kein Microsoft-Dokument, sondern zum Beispiel eine Antwort im Microsoft-Forum (Microsoft Q&A) oder eine
>   Marketingseite. Ein Hinweis, kein Beleg.
> - **[laut Plan, vor dem ersten Versuch am echten Portal zu prüfen]**: so steht es im Plan für Distill (Stufe 1a2), aber niemand hat es
>   im Portal gesehen. Menünamen, Knopfbeschriftungen und Einstellungen können abweichen. Wer die Anleitung durchgeht, korrigiert
>   sie danach (Schritt 6 im Abschnitt "Erster Versuch"). Was der Durchlauf vom 2026-11-27 abgedeckt hat, ist schon korrigiert.
> - **offen**: Die Dokumentation sagt dazu nichts oder widerspricht sich. Nicht raten, am echten Portal klären.

## Wozu das Ganze

Distill liest Microsoft-Postfächer (Outlook.com, Hotmail, Live, Microsoft 365) über IMAP mit OAuth2 (SASL XOAUTH2) statt mit
einem Passwort. Dafür muss bei Microsoft einmalig eine Anwendung registriert sein. Ihre Anwendungs-ID (englisch "Application
(client) ID" oder "Client-ID") schickt Distill bei der Anmeldung mit. Es gibt **kein Client-Geheimnis**: Distill ist ein
öffentlicher Client und meldet sich per Gerätecode an (Distill zeigt dir einen kurzen Code, den du auf einer Seite von Microsoft
eingibst).

**[geprüft]** Für das Lesen des Postfachs verlangt Distill genau diese Berechtigungen: `https://outlook.office.com/IMAP.AccessAsUser.All` (IMAP-Zugriff auf das
Postfach) und `offline_access` (damit Microsoft einen Erneuerungs-Token ausgibt, mit dem Distill nicht jedes Mal neu fragen muss).
Quelle: [Authenticate an IMAP, POP or SMTP connection using OAuth](https://learn.microsoft.com/en-us/exchange/client-developer/legacy-protocols/how-to-authenticate-an-imap-pop-smtp-application-by-using-oauth)
(Stand 2021-09-21; die Seite wurde laut Seitenkopf zuletzt 2025-10-17 aktualisiert). Dort steht: Die Anmeldung per OAuth2 für IMAP, POP
und SMTP gilt "for both Microsoft 365 ... and Outlook.com users", die Scope-Angabe muss die Outlook-Adresse enthalten, und als Ablauf ist
ausdrücklich auch der Gerätecode ("OAuth2 device authorization grant flow") genannt.

Nur wenn du «Öffnen in Outlook einrichten» wählst, kommt eine dritte Berechtigung dazu: `Mail.ReadBasic` von Microsoft Graph (Abschnitt «Öffnen in Outlook» unten).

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

## Öffnen in Outlook (zusätzliche Berechtigung `Mail.ReadBasic`, freiwillig)

- **Wozu.** Der Öffnen-Knopf einer Mail-Notiz soll die Mail direkt in Outlook im Web zeigen. Dafür muss Distill die Web-Adresse genau dieser
  Mail bei Microsoft erfragen; aus den IMAP-Daten allein lässt sie sich nicht bauen. Im Plan heisst die Einrichtung «Öffnen in Outlook einrichten»; die
  Oberfläche dafür ist beim Schreiben dieses Abschnitts noch nicht gebaut, die Namen können sich ändern.
- **[geprüft]** Microsofts Beschreibung der Berechtigung: Anzeigename «Read user basic mail», Beschreibung «Allows the app to read email in the signed-in
  user's mailbox except body, previewBody, attachments and any extended properties.», Administratorzustimmung nötig: «No»; sie steht auch für persönliche
  Konten zur Zustimmung bereit. Quelle:
  [Microsoft Graph permissions reference](https://learn.microsoft.com/en-us/graph/permissions-reference) (Stand 2026-09-14, gelesen 2026-11-28).
  Auf Deutsch: Die Berechtigung erlaubt das Lesen der Angaben deiner Mails (zum Beispiel Absender, Betreff, Datum), nicht aber den Text, die Vorschau
  und die Anhänge. Sie erlaubt damit mehr, als Distill tut (siehe nächster Punkt); wie bei IMAP ist das, was Distill abfragt, ein Versprechen des
  Programms: Der Graph-Client sendet nur die eine unten genannte Abfrage und lehnt jede andere Anfrage vor dem Senden ab.
- **Was Distill damit tut.** Nur wenn du den Knopf einer Notiz drückst: eine einzige Abfrage «welche Web-Adresse hat die Mail mit dieser Kennung (Message-ID)?»
  (`GET /me/messages` mit `$select=id,webLink`), höchstens 20 pro Minute und Postfach. Distill fragt kein weiteres Feld ab, schreibt nichts ins Postfach und speichert die Adresse nicht.
  Gespeichert wird seit dieser Stufe nur die Kennung (Message-ID) jeder neuen Mail, eine Kopfzeile wie der Betreff; bei Mails von vor dieser Stufe fehlt sie.
  Microsofts Dokumentation sagt, dass die Abfrage alle Ordner des Postfachs umfasst (**[geprüft]** «including the Deleted Items and Clutter folders»,
  [List messages](https://learn.microsoft.com/en-us/graph/api/user-list-messages?view=graph-rest-1.0)); dass eine später in einen anderen Ordner verschobene Mail
  gefunden wird, folgt daraus, ist aber **nicht getestet**.
- **Gelesen-Zustand: nicht belegt.** Microsofts Dokumentation sagt nicht, dass die Abfrage die Mail ungelesen lässt. Das wird im beaufsichtigten ersten Durchlauf
  am echten Postfach des Besitzers vor der Freigabe geprüft; bis dahin wird es nicht behauptet. Dass das Öffnen der Adresse in Outlook im Web die Mail dort als gelesen
  markieren kann, ist Verhalten von Outlook; Distill markiert nichts.
- **Kein zweites Konto.** Distill speichert weiterhin genau einen Erneuerungs-Token pro Postfach; nach der Zustimmung dient er für beide Zwecke (**[geprüft]**
  «Refresh tokens are valid for all permissions that your client has already received consent for»,
  [Authorization code flow](https://learn.microsoft.com/en-us/entra/identity-platform/v2-oauth2-auth-code-flow);
  **[am echten Konto gesehen, 2026-11-27]** an einem persönlichen Konto diente der neue Erneuerungs-Token danach für Graph und für IMAP). Das Postfach wird während
  der Einrichtung weiter gelesen. Distill ersetzt den gespeicherten Token erst, wenn die neue Anmeldung bewiesen hat, dass sie dieses Postfach bedient.
- **Eigene Anmeldung.** Die Erlaubnis wird in einer eigenen Gerätecode-Anmeldung erteilt, nicht zusammen mit dem Postfach: Mit beiden Berechtigungen in
  einer Anfrage ist die Anmeldung eines persönlichen Kontos am 2026-11-27 gescheitert (**[am echten Konto gesehen, 2026-11-27]**, ein Versuch, nicht wiederholt).
  Mit nur `Mail.ReadBasic` ging sie durch (**[am echten Konto gesehen, 2026-11-27]**, ein Konto; die IMAP-Zustimmung war am selben Tag schon erteilt).
  **Nicht getestet:** ob der schon gespeicherte, nur für IMAP ausgestellte Token ohne neue Anmeldung für Graph taugt; darum verlangt Distill die eigene Anmeldung.
  Dazu passt Microsofts Modell: Ein Zugriffs-Token gilt nur für eine Ressource (hier Outlook-IMAP `https://outlook.office.com` oder Microsoft Graph
  `https://graph.microsoft.com`); mehrere Ressourcen auf einmal erlaubt Microsoft nur über den Sammel-Scope `.default` mit vorab in der Registrierung
  eingetragenen Berechtigungen, und `.default` lässt sich nicht mit einzeln angefragten Scopes mischen (**[geprüft]**
  [Scopes and permissions](https://learn.microsoft.com/en-us/entra/identity-platform/scopes-oidc), gelesen 2026-12-10). Distill trägt in der Registrierung
  nichts ein (siehe unten), darum bleibt es bei zwei Anmeldungen. **Nicht erneut getestet** (Stand 2026-12-10): eine Anmeldung mit beiden Scopes.
- **Wie Distill die zweite Anmeldung anbietet** (seit 2026-12-10). Am Ende der Anmeldung eines neuen Microsoft-Postfachs (nur wenn der Mailserver sie
  angenommen hat) fragt der Dialog «Jetzt einrichten», «Später» oder «Nicht mehr fragen». Solange die Erlaubnis fehlt oder neu eingerichtet werden muss,
  trägt das Öffnen-Symbol einer Notiz ein kleines Zahnrad; ein Klick zeigt dieselbe Frage und öffnet nach geglückter Einrichtung gleich diese Mail.
  «Nicht mehr fragen» gilt pro Postfach: Das Symbol öffnet dann Outlook im Web beim Posteingang (`outlook.live.com` für Adressen bei outlook, hotmail, live,
  msn, sonst `outlook.office.com`; ein privates Konto mit eigener Domain bekommt damit die Firmenadresse), ohne weitere Erlaubnis. Rückgängig mit dem
  Schalter «Bei Notizen anbieten, «Öffnen in Outlook» einzurichten» unter Einstellungen › Konten.
- **Sicherung.** Distill speichert die neue Anmeldung erst, wenn sie beim Mailserver von Microsoft für genau dieses Postfach funktioniert hat. Hast du dich mit
  einem anderen Konto angemeldet, ändert sich nichts. Braucht das Postfach selbst eine neue Anmeldung («Neu anmelden»), startet die Einrichtung gar nicht.
  Grenze dieser Sicherung: Ein Exchange-Benutzer mit Vollzugriff (FullAccess) auf ein fremdes Postfach könnte die IMAP-Prüfung für dieses Postfach bestehen;
  die Öffnen-Knöpfe suchten dann im eigenen Postfach des angemeldeten Benutzers, nicht im geprüften.
- **Stolperstein.** Zeigt die Seite von Microsoft beim ersten Durchgang «invalid_request … 'redirect_uri'», lass den Dialog in Distill offen, öffne die
  Seite noch einmal und gib denselben Code noch einmal ein (bei zwei Gerätecodes so gesehen, Ursache unbekannt, siehe «Gut zu wissen»).
- **Zurückziehen.** Ziehst du die Zustimmung bei Microsoft zurück, merkt Distill das bei der nächsten Abfrage und setzt den Zustand «neu einrichten nötig»; das Postfach
  wird weiter gelesen.
- **Firmen- und Schulkonten (Microsoft 365).** Microsoft verlangt für `Mail.ReadBasic` keine Administratorzustimmung (siehe oben); eine Firma kann aber
  Zustimmungen für nicht verifizierte Anwendungen sperren. Dann braucht es die IT. **Nicht getestet.**
- **Unter «API-Berechtigungen» im Portal** muss nichts eingetragen werden (wie bei der IMAP-Berechtigung: Anforderung bei der Anmeldung). **[laut Plan, im
  ersten Durchlauf zu prüfen]**; für Firmen- und Schulkonten ebenfalls **nicht getestet**.

## Ich habe nur ein persönliches Microsoft-Konto (Hotmail, Outlook.com) und kein Azure-Konto

Das ist der Fall des Besitzers: Adressen bei hotmail.com oder hotmail.ch, angezeigt als "Outlook.com"-Konten, mit Microsoft-365-Family-Abo,
kein Azure-Abonnement, kein Firmen- oder Schulkonto.

**[am echten Portal gesehen, 2026-11-27]** In diesem einen Fall brauchte es **kein Azure-Abonnement, keine Karte und keine Handynummer.**
Das Konto (hotmail.com, Microsoft 365 Family) war im Portal `https://portal.azure.com` (deutsche Oberfläche) angemeldet; unter dem
Kontonamen stand "STANDARDVERZEICHNIS", und die Startseite sagte "Willkommen bei Azure! Sie haben kein Abonnement". Das Verzeichnis
existierte also schon (es enthielt zwei App-Registrierungen aus dem Jahr 2021), und darin liess sich die Anwendung gleich
registrieren (Abschnitt "Schritte im Portal"). **Nicht bekannt ist:** ob ein persönliches Konto, das noch nie ein Verzeichnis hatte, eines
bekommt, ohne ein Azure-Konto zu eröffnen. Für diesen Fall bleibt der Abschnitt über das kostenlose Azure-Konto unten der dokumentierte
Weg; er ist **nicht ausprobiert**. Woher das Verzeichnis dieses Kontos stammt, ist ebenfalls nicht bekannt.

**Dein Microsoft-365-Family-Abo allein hilft nicht (Erwartung, so nirgends belegt):** Es ist ein Verbraucher-Abo; keine der gelesenen Seiten
nennt es als Weg zu einem Verzeichnis (Microsoft Entra). Dass das Konto im Durchlauf trotzdem ein Verzeichnis hatte, ändert daran nichts, denn
die Herkunft ist unbekannt.

**Was Microsoft für die Registrierung verlangt.** Eine Anwendung lässt sich nur in einem **Verzeichnis (Tenant)** registrieren.

- **[geprüft]** [How to Register an App in Microsoft Entra ID](https://learn.microsoft.com/en-us/entra/identity-platform/quickstart-register-app)
  (Stand 2026-05-14), Voraussetzungen: "An Azure account that has an active subscription" (mit Link zum kostenlosen Azure-Konto),
  mindestens die Rolle "Application Developer", und ein "workforce or external tenant"; "You can use your **Default Directory**".
  **[am echten Portal gesehen, 2026-11-27]** Das Verzeichnis war da (im Portal "STANDARDVERZEICHNIS"), das Abonnement fehlte
  ("Sie haben kein Abonnement"), und die Registrierung ging trotzdem. Die Voraussetzung "Azure account that has an active subscription"
  war in diesem Fall also nicht nötig; der Verzeichnis-Teil der Voraussetzung galt.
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
  Sie verlangt ein Azure-Konto und ein Verzeichnis. Der Durchlauf vom 2026-11-27 stützt die Verzeichnis-Pflicht und widerlegt die
  Abonnement-Pflicht für den Fall eines vorhandenen Verzeichnisses (siehe oben).

**Wenn du noch kein Verzeichnis hast: ein kostenloses Azure-Konto. Dieser Weg ist nicht ausprobiert** (der Durchlauf vom 2026-11-27 hatte
schon ein Verzeichnis und brauchte ihn nicht; alles in diesem Abschnitt bis zum Ende der nummerierten Schritte ist Dokumentation, kein Gesehenes).
Du brauchst kein Azure-Abo für Dienste, nur das Konto, das ein Verzeichnis liefert.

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

**Die Schritte, der Reihe nach** (die Schritte 2 und 3 sind nicht ausprobiert; was der Durchlauf zu den anderen gezeigt hat, steht jeweils dabei):

1. Auf `https://entra.microsoft.com` mit dem Hotmail-Konto anmelden. Oben rechts steht unter dem Kontonamen entweder ein Verzeichnisname
   (dann gleich weiter mit Schritt 4) oder nur eine lange Nummer (dann gibt es noch kein Verzeichnis: Schritt 2).
   **[am echten Portal gesehen, 2026-11-27]** Der Durchlauf lief nicht über entra.microsoft.com, sondern über `https://portal.azure.com`;
   dort stand unter dem Kontonamen "STANDARDVERZEICHNIS", also der Fall "Verzeichnisname". Ob entra.microsoft.com mit demselben Konto dasselbe zeigt,
   wurde nicht geprüft.
2. Ein kostenloses Azure-Konto eröffnen (`https://azure.microsoft.com/pricing/purchase-options/azure-account`), mit demselben Microsoft-Konto.
   Handynummer und Karte bereithalten, auf der Anmeldeseite genau lesen, was Microsoft zur Karte schreibt, und nichts dazubuchen.
3. Danach wieder auf `https://entra.microsoft.com` anmelden und prüfen, ob jetzt ein Verzeichnis angezeigt wird (zum Beispiel "Default
   Directory", die Anzeige oben rechts oder das Zahnrad-Symbol "Settings" > "Directories + subscriptions"). **Erscheint keins oder verlangt das
   Portal ein bezahltes Abo: aufhören, nichts buchen, melden und mitteilen, was das Portal zeigt.**
4. **Mehrstufige Anmeldung kann verlangt werden.** [geprüft] Bei neuen Verzeichnissen sind die "Security defaults" standardmässig an
   ([Security defaults](https://learn.microsoft.com/en-us/entra/fundamentals/security-defaults), Stand 2025-07-21, Seite zuletzt geändert 2026-10-16), mit 24 Stunden Schonfrist;
   danach verlangen sie für Entra-Admin-Center und Azure-Portal eine zweite Bestätigung (Microsoft Authenticator). Ob das auch für das
   Konto gilt, das das Verzeichnis anlegt, steht dort nicht: **offen**. Halte den Authenticator auf dem Handy bereit.
   **[am echten Portal gesehen, 2026-11-27]** Im Durchlauf (vorhandenes, altes Verzeichnis) kam bei der Registrierung **keine** Aufforderung zu
   einer mehrstufigen Anmeldung. Das sagt nichts über ein frisch angelegtes Verzeichnis (dort bleibt es offen). Mehr zur Hinweisseite
   "Multi-Faktor-Authentifizierung (Phase 2)" unter "Gut zu wissen".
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
   **[am echten Portal gesehen, 2026-11-27]** Im Durchlauf lief die Gerätecode-Anmeldung mit dem Tenant `common` und einem persönlichen
   Konto **durch**: kein Fehler `AADSTS90133`, keine Sperre durch die Security defaults. Das Verzeichnis war aber ein altes (aus dem Jahr 2021 oder
   früher). Für Verzeichnisse, die nach dem 2026-07-01 angelegt wurden, sagt das **nichts**; dort bleibt die Frage offen.
7. Anwendungs-ID eintragen und weiter bei "Erster Versuch" (IMAP in Outlook.com prüfen bzw. einschalten, dann Anmeldung testen).

## Schritte im Portal

Quellen: [How to Register an App in Microsoft Entra ID](https://learn.microsoft.com/en-us/entra/identity-platform/quickstart-register-app)
(Stand 2026-05-14) und [Register an application with the Microsoft identity platform](https://learn.microsoft.com/en-us/graph/auth-register-app-v2)
(Stand 2026-01-22). **Die Menünamen weichen zwischen den beiden Seiten leicht ab** (sie nennen "Entra ID > App registrations" bzw. "Identity >
Applications > App registrations"); suche im Portal einfach nach "App registrations".

**[am echten Portal gesehen, 2026-11-27]** Der Durchlauf lief über `https://portal.azure.com` mit deutscher Oberfläche. Die Namen unten
stehen, wo sie gesehen wurden, auf Deutsch in Anführungszeichen; die englischen Namen der Dokumentation bleiben daneben stehen.

1. **[geprüft]** Das Entra-Admin-Center öffnen (`https://entra.microsoft.com`) und mit dem Konto anmelden, das das Verzeichnis besitzt
   (mindestens die Rolle "Application Developer"; wer das Verzeichnis angelegt hat, ist automatisch Global Administrator, Stand 2026-07-29).
   **[am echten Portal gesehen, 2026-11-27]** Stattdessen `https://portal.azure.com` geöffnet und mit dem persönlichen Konto angemeldet; das ging.
2. **[geprüft]** Zu "App registrations" gehen und "New registration" wählen.
   **[am echten Portal gesehen, 2026-11-27]** Im deutschen Portal: in der Suche "App-Registrierungen" eingeben, dann "Neue Registrierung".
3. Name: zum Beispiel `Klacks Distill`. **[am echten Portal gesehen, 2026-11-27]** Das Feld heisst "Name"; eingetragen wurde `Klacks Distill`.
   Das Formular hat ausserdem "Umleitungs-URI (optional)" und "Service management reference (optional)" und unten den Knopf "Registrieren" mit
   dem Satz "Indem Sie den Vorgang fortsetzen, stimmen Sie den Microsoft-Plattformrichtlinien zu."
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
   **[am echten Portal gesehen, 2026-11-27]** Das Feld heisst im deutschen Portal "Unterstützte Kontotypen" und ist ein Auswahlfeld mit vier
   Einträgen: "Nur ein Mandant – Standardverzeichnis", "Mehrere Entra ID-Mandanten", **"Alle Konten von Entra ID-Mandanten und persönliche
   Microsoft-Konten"** und "Nur persönliche Konten". Gewählt wurde der dritte (die Empfehlung oben). Die Übersichtsseite der Registrierung zeigte
   danach "Unterstützte Kontotypen: Alle Microsoft-Kontobenutzer" und die "Anwendungs-ID (Client)". Mit dieser Wahl und dem Tenant `common`
   lief die Anmeldung eines persönlichen Kontos durch. "Nur persönliche Konten" und die Tenant-Adresse `consumers` wurden nicht ausprobiert.
5. Umleitungs-URI (Redirect URI): leer lassen. **[geprüft]** Die Graph-Seite sagt: "Don't enter anything for Redirect URI (optional)" bei der ersten
   Registrierung. Dass die Gerätecode-Anmeldung keine braucht, stützt auch die Desktop-Seite ("none of which requires a redirect URI",
   [Configure desktop apps](https://learn.microsoft.com/en-us/entra/identity-platform/scenario-desktop-app-configuration), Stand 2024-04-09).
   **[am echten Portal gesehen, 2026-11-27]** "Umleitungs-URI (optional)" blieb leer, und es wurde auch später keine nachgetragen. Die Anmeldung
   ging trotzdem durch (zu einer Meldung über `redirect_uri` siehe "Gut zu wissen").
6. Registrieren. Auf der Übersichtsseite die "Application (client) ID" kopieren: das ist die Anwendungs-ID für Distill.
   **[am echten Portal gesehen, 2026-11-27]** Knopf "Registrieren"; die Übersichtsseite zeigt die "Anwendungs-ID (Client)".
7. **[geprüft]** Öffentlicher Client einschalten: "Under **Manage**, select **Authentication**. Under **Advanced settings**, for **Allow public client flows**, select **Yes**.
   Select **Save**." (Quelle: [Configure desktop apps](https://learn.microsoft.com/en-us/entra/identity-platform/scenario-desktop-app-configuration), Stand 2024-04-09).
   Eine ältere MSAL-Seite nennt die Einstellung noch "Treat application as a public client" ([MSAL.NET device code flow](https://learn.microsoft.com/entra/msal/dotnet/acquiring-tokens/desktop-mobile/device-code-flow),
   Stand 2025-05-20); heute heisst sie "Allow public client flows". Einschalten schadet nicht.
   **[am echten Portal gesehen, 2026-11-27]** Der Weg im deutschen Portal sah so aus (und weicht in den Namen von der Dokumentation ab): in der
   Registrierung unter "Verwalten" den Eintrag "Authentication (Preview)" öffnen (so, auf Englisch, stand er dort), dann den Reiter
   "Einstellungen". Dort steht "Öffentliche Clientflows zulassen", zuerst auf "Deaktiviert". Einschalten und "Speichern" wählen. Auf demselben
   Reiter steht auch "Live SDK-Unterstützung aktivieren", schon auf "Aktiviert"; das blieb unberührt.
8. **[am echten Portal gesehen, 2026-11-27]** **Unter "API-Berechtigungen" wurde nichts hinzugefügt**, auch kein Eintrag `IMAP.AccessAsUser.All`. Die
   Anmeldung eines persönlichen Kontos ging trotzdem durch: Es genügte, dass Distill die Berechtigung bei der Anmeldung anfordert. Damit ist die
   frühere offene Frage für **persönliche Konten** geklärt (der Eintrag im Portal ist nicht nötig). Für ein Firmen- oder Schulkonto (Microsoft 365) wurde
   das nicht ausprobiert. Die Dokumentationsstelle dazu, nur zur Einordnung: Delegierte Berechtigungen können auch erst bei der Anmeldung angefordert werden
   ("Dynamic: request individual permissions at sign-in", [Overview of permissions and consent](https://learn.microsoft.com/en-us/entra/identity-platform/permissions-consent-overview), Stand 2025-03-18);
   `offline_access` fordert Distill bei der Anmeldung selbst an.
   Die früheren Überlegungen zum Eintrag, jetzt für persönliche Konten überholt, aber als Quellen stehen gelassen: Microsoft beschreibt den Weg
   ("APIs my organization uses" > "Office 365 Exchange Online") nur für *Anwendungs*-Berechtigungen ohne Benutzer (Seite "Authenticate an IMAP, POP or
   SMTP connection using OAuth"). [Nebenquelle] Im Forum (Microsoft Q&A, 2023-07-24, ohne Antwort) schreibt jemand ohne Verzeichnis, er sehe "APIs my organization uses"
   nicht und könne nur `https://graph.microsoft.com/IMAP.AccessAsUser.All` hinzufügen; ein anderer Beitrag (2024-03-08, ebenfalls ohne Antwort) berichtet, Tokens mit dem
   Graph-Scope würden die IMAP-Anmeldung nicht bestehen, Tokens mit `https://outlook.office.com/IMAP.AccessAsUser.All` schon. Distill nutzt den Outlook-Scope, wie die offizielle Seite.
   Falls jemand den Eintrag dennoch von Hand anlegen will: nicht den Graph-Eintrag nehmen.
9. **Kein** Client-Geheimnis und kein Zertifikat anlegen ("Certificates & secrets" bleibt leer).
   **[am echten Portal gesehen, 2026-11-27]** Es gab weder ein Client-Geheimnis noch ein Zertifikat, und die Anmeldung ging durch.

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
  **[am echten Portal gesehen, 2026-11-27]** Im Durchlauf mit dem Tenant `common` und einem persönlichen Konto trat `AADSTS90133` **nicht** auf; die
  Anmeldung ging durch. Der Codekommentar der MSAL-Seite traf in diesem Fall also nicht zu, und die Seite, die persönliche Konten mit `/common`
  zulässt, hatte recht. Ob es mit einem anderen Kontotyp der Registrierung oder einem anderen Konto anders wäre, ist nicht geprüft.
- Was der Tenant-Wert bedeutet: `common` = persönliche **und** Firmenkonten; `consumers` = nur persönliche Konten; `organizations` = nur Firmenkonten
  (die Seite listet die drei Werte; die Erklärung folgt dem Plan, ausdrücklich erklärt wird es auf den gelesenen Seiten nicht). Welcher Kontotyp der Registrierung
  zu welchem Wert passt, ist **offen** (siehe Schritt 4 oben). Die ausgelieferte Einstellung `common` ändern wir nicht, solange nichts dagegen spricht.
- Zusätzlich [geprüft]: Die Antwort enthält kein `verification_uri_complete`; Distill braucht es nicht (es nutzt `verification_uri` und `user_code`).

## Die Anwendungs-ID in Distill eintragen

**Seit 2026-12-08 ist die Anmeldung bei Microsoft in Distill eingebaut.** Die Kennung der Registrierung «Klacks Distill» steht als
Standard in `appsettings.json`. Sie ist kein Geheimnis: Die Anwendung ist ein öffentlicher Client ohne Client-Secret. Eine eigene
Registrierung braucht nur, wer Distill mit einer eigenen Kennung betreiben will. Alles Folgende in diesem Abschnitt gilt für diese
eigene Kennung.

Eine eigene Kennung trägt man im Browser ein: Einstellungen › Konten › «Erweitert» (nur der Owner, mit frischer Bestätigung der
Anmeldung). «Standard verwenden» stellt dort die eingebaute Kennung wieder her. Auf der PC-Installation geht es auch über die
User Secrets des Api-Projekts:

Der einfache Weg: `scripts\start-distill.ps1 -MicrosoftEinrichten` starten. Das Skript fragt dann nach der ID ("Anwendungs-ID von Microsoft")
und speichert sie so wie Zeitzone und Notizsprache. Enter überspringt die Frage (zum Beispiel solange du noch keine ID hast). Ohne den
Schalter fragt das Skript nie nach der ID; fehlt sie, gilt der Standard von Distill. Ist schon eine ID gespeichert, fragt es mit dem Schalter
zuerst, ob es sie ersetzen soll (Enter = behalten); ohne den Schalter fasst es sie nicht an.

Von Hand geht es im Ordner des Repositorys (dort, wo `README.md` liegt) mit dem folgenden Befehl. Ersetze vorher
`00000000-0000-0000-0000-000000000000` durch deine Anwendungs-ID; die Anführungszeichen bleiben stehen:

```powershell
dotnet user-secrets set MicrosoftSignIn:ClientId "00000000-0000-0000-0000-000000000000" --project .\Klacks.Distill.Api
```

**[am echten Portal gesehen, 2026-11-27]** Im Durchlauf wurde die ID genau so mit `dotnet user-secrets set MicrosoftSignIn:ClientId …` gespeichert
(dasselbe Ergebnis wie `start-distill.ps1 -MicrosoftEinrichten`) und Distill danach neu gestartet. Der Tenant blieb `common`.

Eine falsch eingetragene, aber formal gültige ID merkt Distill nicht selbst; erst Microsoft lehnt sie ab. Antwortet Microsoft dabei mit `invalid_client` oder `unauthorized_client`, meldet Distill, Microsoft lehne die Anmeldung über Distill ab, und verweist auf Einstellungen › Konten › «Erweitert» (API: Status 412); bei jeder anderen Ablehnung meldet es nur, Microsoft habe die Anmeldung nicht gestartet. Dasselbe gilt für ein Postfach, das schon angemeldet ist: Lehnt Microsoft beim Erneuern der gespeicherten Anmeldung die ID so ab, zeigt die Kontenliste «Microsoft lehnt die Anwendungs-ID ab, siehe «Erweitert»» (`lastError` `MicrosoftSignInAppRejected`, Verbindungstest `SignInAppRejected`); eine neue Anmeldung verlangt Distill dafür nicht, denn die gespeicherte gilt wieder, sobald die ID stimmt. Welche Antwort Microsoft bei einer falschen ID wirklich gibt, ist **nicht geprüft**. Am einfachsten ersetzt du sie mit `start-distill.ps1 -MicrosoftEinrichten` (vorher die API mit Strg+C beenden): Das Skript fragt bei einer gespeicherten ID, ob es sie ersetzen soll. Der Befehl oben geht auch.

Eine Kennung aus `distill.env` oder den User-Secrets liest die API beim Start. Nach dem Eintragen dort die API also neu starten
(Strg+C im Fenster der API, dann `start-distill.ps1`). Eine Kennung, die im Browser unter Einstellungen › Konten › «Erweitert»
eingetragen wird, gilt sofort und hat Vorrang. Reihenfolge: Browser («Erweitert») vor `distill.env`/User-Secrets/Umgebung vor dem
Standard in `appsettings.json`. Nur wer die Kennung absichtlich leert (leerer Wert in `distill.env` oder den User-Secrets) schaltet
die Anmeldung bei Microsoft aus; dann lehnt Distill jede Microsoft-Anmeldung ab und fragt Microsoft gar nicht erst.

**Die ID oder den Tenant später ändern:** Das ist keine Kleinigkeit. Der gespeicherte Erneuerungs-Token gehört zur Anwendung, mit
der er ausgestellt wurde. Wer die ID oder den Tenant wechselt, muss mit grosser Wahrscheinlichkeit jedes Microsoft-Postfach neu
anmelden (im Skript `smoke-setup.ps1`: Postfach wählen, dann «a»; Notizen und Lesestand bleiben erhalten). Das ist eine
Erwartung, noch nicht ausprobiert. [geprüft] Die Seite [Refresh tokens](https://learn.microsoft.com/en-us/entra/identity-platform/refresh-tokens) (Stand 2025-11-05)
sagt: "Refresh tokens are bound to a combination of user and client" (Nutzer und Anwendung); das stützt die Erwartung für einen Wechsel der ID.

Der Tenant steht in `MicrosoftSignIn:Tenant` und ist `common` (so ausgeliefert). Was dazu gilt, steht im Abschnitt "Gerätecode-Anmeldung und die
Tenant-Adresse" oben. Erlaubt sind für den Tenant nur Buchstaben, Ziffern, Punkte und Bindestriche (höchstens 100 Zeichen).

## Erster Versuch (Reihenfolge)

1. Verzeichnis und Anwendung einrichten (bei nur persönlichem Konto: Abschnitt "Ich habe nur ein persönliches Microsoft-Konto", sonst Azure-Konto
   und "Schritte im Portal"). Dabei notieren, was das Portal wirklich zeigt. **[am echten Portal gesehen, 2026-11-27]** So ging es mit einem
   vorhandenen Verzeichnis: "Schritte im Portal", ohne Azure-Konto.
2. Die Anwendungs-ID eintragen und die API neu starten (siehe oben). **[am echten Portal gesehen, 2026-11-27]** So gemacht, Tenant `common`.
3. **IMAP im Postfach prüfen und einschalten.** **[geprüft]** Auf der Microsoft-Seite
   [POP, IMAP, and SMTP settings for Outlook.com](https://support.microsoft.com/en-us/office/pop-imap-and-smtp-settings-for-outlook-com-d088b986-291d-42b8-9564-9c414e2aa040)
   (undatiert) lautet der Weg: "Settings" > "Mail" > "Forwarding and IMAP"; dort unter "POP and IMAP" den Schalter "Let devices and apps use IMAP" auf
   "ON" stellen und "Save" wählen. Die Seite sagt nicht, ob der Schalter ab Werk aus ist; die frühere Aussage "ab Werk ausgeschaltet" ist damit **offen**.
   **[am echten Portal gesehen, 2026-11-27]** Der Weg in Outlook.com im Web (deutsch): "Einstellungen" > "E-Mail" > "Weiterleitung und IMAP" > Abschnitt
   "POP und IMAP" > "Geräte und Apps die Verwendung von IMAP gestatten". Bei diesem Konto stand der Schalter **schon auf "an"**; es musste nichts
   umgestellt werden. Ob er bei jedem Konto ab Werk an ist, bleibt offen (ein Konto, ein Befund).
   Bei Microsoft 365 entscheidet deine IT, ob IMAP für das Postfach erlaubt ist (**[laut Plan, vor dem ersten Versuch zu prüfen]**).
4. **Anmeldung über die Weboberfläche** (der Weg des Durchlaufs vom 2026-11-27). **[am echten Portal gesehen, 2026-11-27]**
   Seite "Postfächer" > "Postfach hinzufügen" > Mail-Adresse und einen Namen eintragen > "Weiter". Es erscheint der Dialog "Bei Microsoft anmelden: <Name>"
   mit dem Link `https://login.microsoft.com/device`, dem Code, einem Knopf "Code kopieren", der Angabe, bis wann der Code gilt, und der Zeile
   "Warte auf deine Bestätigung bei Microsoft …". Den Link öffnen, den Code eingeben und mit **genau dem Microsoft-Konto dieses Postfachs** anmelden. Danach
   zeigt Microsoft: "Geschafft! Sie sind jetzt bei "Klacks Distill" angemeldet. Sie können dieses Fenster schließen." und Distill meldet: "Fertig. Das
   Postfach ist angemeldet und die Verbindung geprüft." Den Dialog bis dahin offen lassen (siehe "Gut zu wissen", falls Microsoft zuerst eine Fehlerseite
   zeigt). [geprüft] Bei einem persönlichen Konto verlangt Microsoft dabei laut Protokollseite (Stand 2025-01-04) eine **zweite Anmeldung** auf der
   Gerätecode-Seite; das ist normal. (Ob sie im Durchlauf vorkam, wurde nicht festgehalten.)
   **Alternative ohne Browser:** `scripts\smoke-setup.ps1` kann dasselbe (Postfach hinzufügen, bei einer Microsoft-Adresse schlägt das Skript die
   Microsoft-Anmeldung vor, es zeigt Adresse und Code, wartet und testet das Postfach danach sofort). Dieser Weg wurde am 2026-11-27 nicht benutzt.
5. Ein Abruf: in der Weboberfläche die Seite "Abruf" mit "Abruf jetzt starten", oder `scripts\smoke-run.ps1`. Dieser Schritt ist im Durchlauf vom
   2026-11-27 nicht festgehalten.
6. Beim Abschluss die Anleitung korrigieren: bestätigte Aussagen als geprüft kennzeichnen, abweichende berichtigen. (Für den Durchlauf vom 2026-11-27
   ist das geschehen; Schritt 5 und alles, was dort nicht steht, bleibt zu prüfen.)

## Gut zu wissen

- **Zustimmungsseite und "nicht verifiziert".** [geprüft] Ist der Herausgeber einer Anwendung nicht von Microsoft verifiziert, zeigt die Zustimmungsseite
  statt eines Herausgebernamens "Unverified" ([Consent experience for applications](https://learn.microsoft.com/en-us/entra/identity-platform/application-consent-experience), Stand 2025-02-27).
  [geprüft] Eine Verifizierung kommt für dich nicht in Frage: Sie verlangt ein verifiziertes Konto im Microsoft AI Cloud Partner Program, ein
  Entra-Arbeits- oder Schulkonto als Registrierer und eine Domain, und "Apps that are registered by using a Microsoft account can't be publisher verified"
  ([Publisher verification overview](https://learn.microsoft.com/en-us/entra/identity-platform/publisher-verification-overview), Stand 2024-08-13). Plane also mit "Unverified".
  [geprüft] Dieselbe Seite: Ist die "risk-based step-up consent" im Verzeichnis eines Nutzers eingeschaltet, kann er neue, nicht verifizierte Multitenant-Apps nicht
  zustimmen und sieht eine Warnung; das betrifft Verzeichnisse (Firmenkonten). Allgemein gilt: "Users can consent for their data" (Seite "Overview of permissions and consent",
  Stand 2025-03-18); für ein persönliches Konto gibt es keinen Administrator, der dazwischen stehen könnte.
  **[am echten Portal gesehen, 2026-11-27]** Die Übersichtsseite der Registrierung zeigt einen orangen Hinweis: "End users cannot grant consent to newly
  registered multitenant apps without verified publishers", mit einem Link, um eine MPN-ID hinzuzufügen. Trotzdem konnte das persönliche Konto
  **selbst zustimmen**. Damit ist die Frage "kann es selbst zustimmen?" für diesen Fall geklärt. **Offen bleibt:** ob die Zustimmungsseite dabei das
  Wort "Unverified" zeigte; das wurde nicht festgehalten.
- **Hinweisseite "Multi-Faktor-Authentifizierung (Phase 2)".** **[am echten Portal gesehen, 2026-11-27]** Das Portal hat eine Informationsseite mit
  diesem Titel. Sie sagt, dass die mehrstufige Anmeldung für Azure CLI, PowerShell, die mobile Azure-App, IaC-Werkzeuge, das Azure Identity SDK und MSAL
  verlangt wird. Es ist nur eine Information: Im Durchlauf war dort nichts zu tun, und die drei nummerierten Schritte auf der Seite (erhöhter Zugriff,
  um das Startdatum zu ändern) wurden nicht gebraucht. Während der Registrierung kam keine Aufforderung zur mehrstufigen Anmeldung.
- **Meldung "invalid_request ... 'redirect_uri'" bei Microsoft.** **[am echten Portal gesehen, 2026-11-27]** Beim ersten Anmeldeversuch endete die
  Seite von Microsoft mit "Ihre Anforderung kann nicht abgeschlossen werden" und "invalid_request: The provided request must include a 'redirect_uri'
  input parameter." Der Benutzer ging danach **ein zweites Mal** durch die Seite von Microsoft, mit **demselben Code** (der Dialog in Distill war noch
  offen), und es klappte. Zwischen den beiden Versuchen wurde nichts geändert; vor allem wurde **keine Umleitungs-URI** in der Registrierung
  nachgetragen. Die Ursache ist unbekannt. Rat: Erscheint die Meldung, lass den Distill-Dialog offen, öffne den Microsoft-Link noch einmal und gib
  denselben Code noch einmal ein. Trag **wegen dieser Meldung keine Umleitungs-URI ein**.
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

- Distill liefert die Anwendungs-ID der Registrierung «Klacks Distill» mit (seit 2026-12-08, Standard in `appsettings.json`). Eine
  eigene Anwendungs-ID aus einer eigenen App-Registrierung (öffentlicher Client, kein Geheimnis, Berechtigungen wie oben) ist möglich,
  aber nicht nötig; sie wird im Browser unter Einstellungen › Konten › «Erweitert» eingetragen oder über die Konfiguration gesetzt.
- Einstellungen (Konfigurationsschlüssel `MicrosoftSignIn`): `ClientId` (ausgeliefert mit der Kennung von «Klacks Distill») und `Tenant` (`common`). Möglich sind
  User Secrets, Umgebungsvariablen (`MicrosoftSignIn__ClientId`) oder eine lokale, nicht eingecheckte Konfigurationsdatei. Achtung: User Secrets
  lädt .NET nur in der Umgebung `Development` (so startet `start-distill.ps1` die API). Wer die API anders startet, zum Beispiel als `Production`, muss
  die ID über eine Umgebungsvariable oder eine Konfigurationsdatei setzen; sonst wird sie ohne Warnung ignoriert, und Distill antwortet mit 409. Die ID gehört nie
  in eine eingecheckte Datei.
- Ohne gültige ID antwortet die API auf die Anmeldeaufrufe mit 409 und sendet nichts an Microsoft.

## Was noch offen ist (Stand 2026-11-27)

**Noch offen:**

1. **Ursache der Meldung `invalid_request ... 'redirect_uri'`** beim ersten Anmeldeversuch (siehe "Gut zu wissen"). Der zweite Versuch mit demselben Code
   klappte ohne Änderung an der Registrierung; warum der erste scheiterte, ist unbekannt.
2. **Persönliches Konto ohne vorhandenes Verzeichnis:** Bekommt es eines, ohne dass ein Azure-Konto eröffnet wird? Und wenn ein kostenloses Azure-Konto nötig
   ist: Bekommt es **automatisch ein Verzeichnis**? (Nur Forum-Hinweise; der Durchlauf hatte schon eines.)
3. Funktioniert die App-Registrierung samt Anmeldungen **nach Ablauf der 30 Tage** des Gratiskontos weiter, ohne Umstellung auf Pay-as-you-go?
   (Betrifft nur den nicht ausprobierten Azure-Konto-Weg.)
4. **Verzeichnisse, die nach dem 2026-07-01 angelegt wurden:** Greift dort die **Sperre des Gerätecodes** ("Security defaults") bei der Anmeldung eines
   persönlichen Kontos? Und verlangt das Portal vom Konto, das ein neues Verzeichnis anlegt, sofort die zweite Bestätigung (Authenticator)? Der Durchlauf
   lief in einem alten Verzeichnis und sagt dazu nichts.
5. **Zustimmungsseite:** Zeigt sie für ein persönliches Konto das Wort "Unverified"? (Nicht festgehalten.)
6. **IMAP-Schalter in Outlook.com:** Ist er bei jedem Konto ab Werk an? (Beim Konto des Durchlaufs war er schon an; ein Konto ist kein Beleg.)
7. Welche Tenant-Adresse (`common`, `consumers`) gehört zu "Nur persönliche Konten"? (`common` mit "Alle Konten von Entra ID-Mandanten und persönliche
   Microsoft-Konten" ging durch; die andere Kombination wurde nicht ausprobiert.)
8. Gelten für persönliche Konten andere Token-Laufzeiten als die 90 Tage?
9. Wo genau entzieht man Distill den Zugriff im persönlichen Konto? Und: Widerruft eine Passwortänderung auch einen per Gerätecode ausgestellten Token?
10. Ist der Eintrag unter "API-Berechtigungen" für ein **Firmen- oder Schulkonto** (Microsoft 365) nötig? Und: Gibt es bei Microsoft 365 Sperren durch die IT
    (Zustimmung, IMAP)? Beides wurde nicht ausprobiert.
11. Öffnen in Outlook mit einem Firmen- oder Schulkonto (`Mail.ReadBasic`, Host `outlook.office.com`/`outlook.office365.com`): nicht getestet.
12. Lässt die Abfrage der Web-Adresse die Mail ungelesen? Microsoft sagt dazu nichts; Prüfung im beaufsichtigten ersten Durchlauf am echten Postfach, vor der Freigabe.
13. Findet die Abfrage eine Mail, die nach dem Abruf in einen anderen Ordner verschoben wurde? Aus der Dokumentation zu erwarten, nicht getestet.

**Durch den Durchlauf vom 2026-11-27 geklärt (nur für den gesehenen Fall, ein persönliches Konto in einem alten Verzeichnis):**

- Ein Azure-Abonnement, eine Karte und eine Handynummer waren nicht nötig (Verzeichnis war vorhanden).
- Bei der Registrierung kam keine Aufforderung zur mehrstufigen Anmeldung.
- Die Einstellung "Öffentliche Clientflows zulassen" gibt es im deutschen Portal; ihr Weg ist beschrieben. Offen bleibt nur, ob das Portal bei anderen
  Konten oder zu anderen Zeiten anders aussieht.
- `IMAP.AccessAsUser.All` musste im Portal nicht eingetragen werden; die Anforderung bei der Anmeldung genügte.
- Das persönliche Konto konnte trotz des orangen Hinweises zu nicht verifizierten Herausgebern selbst zustimmen.
- Der Gerätecode mit Tenant `common` und einem persönlichen Konto ging durch, ohne `AADSTS90133`.
