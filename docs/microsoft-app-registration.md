# Microsoft-Anmeldung für Distill einrichten (App-Registrierung)

> Stand 2026-11-26. **Diese Schritte hat noch niemand am echten Portal durchgeführt.** Die Anleitung unterscheidet deshalb zwei
> Arten von Aussagen:
>
> - **[geprüft]**: so steht es in Microsofts eigener Dokumentation (am 2026-11-26 gelesen).
> - **[laut Plan, vor dem ersten Versuch am echten Portal zu prüfen]**: so steht es im Plan für Distill (Stufe 1a2), aber niemand hat es
>   im Portal gesehen. Menünamen, Knopfbeschriftungen und Einstellungen können abweichen. Wer die Anleitung durchgeht, korrigiert
>   sie danach (Schritt 8 im Abschnitt "Erster Versuch").

## Wozu das Ganze

Distill liest Microsoft-Postfächer (Outlook.com, Hotmail, Live, Microsoft 365) über IMAP mit OAuth2 (SASL XOAUTH2) statt mit
einem Passwort. Dafür muss bei Microsoft einmalig eine Anwendung registriert sein. Ihre Anwendungs-ID (englisch "Application
(client) ID" oder "Client-ID") schickt Distill bei der Anmeldung mit. Es gibt **kein Client-Geheimnis**: Distill ist ein
öffentlicher Client und meldet sich per Gerätecode an (Distill zeigt dir einen kurzen Code, den du auf einer Seite von Microsoft
eingibst).

**[geprüft]** Distill verlangt genau diese Berechtigungen: `https://outlook.office.com/IMAP.AccessAsUser.All` (IMAP-Zugriff auf das
Postfach) und `offline_access` (damit Microsoft einen Erneuerungs-Token ausgibt, mit dem Distill nicht jedes Mal neu fragen muss).
Die IMAP-Server-Angaben von Microsoft: `outlook.office365.com`, Port 993, Anmeldung mit XOAUTH2. Die Anmeldeadressen für den
Gerätecode liegen unter `login.microsoftonline.com/{tenant}/oauth2/v2.0/`.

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

## Schritt 0: ein Azure-Konto (das fehlt dir heute)

Für die Registrierung braucht es ein Azure-Konto. **[geprüft]** Eine App-Registrierung setzt einen Azure-Account mit Abonnement und
Verzeichnis (Microsoft Entra ID) voraus. Ein neues Verzeichnis für Arbeits- und Schulkonten bietet Microsoft nur zahlenden Kunden
an. Das kostenlose Azure-Konto verlangt eine Karte zur Identitätsprüfung.

Was das für dich heisst:

1. Lege ein kostenloses Azure-Konto an (auf Microsofts Azure-Seite; die genaue Adresse und die Schritte dort sind hier nicht
   geprüft). Halte eine Karte bereit.
2. Lies auf der Anmeldeseite genau, was Microsoft zur Karte schreibt (Prüfung, mögliche Abbuchung, Ablauf der Gratisphase).
   Distill nutzt von Azure nur die App-Registrierung und keinen kostenpflichtigen Dienst; ob Microsoft für die Registrierung selbst
   etwas verlangt, ist hier **nicht geprüft**. Buche in Azure nichts anderes dazu.
3. **Offen, nicht geprüft:** ob das kostenlose Azure-Konto automatisch ein Verzeichnis (Microsoft Entra ID) mitbringt, in dem sich eine
   App-Registrierung anlegen lässt. Belegt ist nur, dass Microsoft ein *neues* Verzeichnis für Arbeits- und Schulkonten zahlenden Kunden
   vorbehält. Zeigt das Portal nach der Anmeldung kein Verzeichnis oder verlangt es ein bezahltes Abonnement, **hör auf, buche nichts**
   und melde dich (mit dem, was das Portal anzeigt). Sonst geht es bei "Schritte im Portal" weiter.

## Schritte im Portal

**[laut Plan, vor dem ersten Versuch am echten Portal zu prüfen]**: alle Menünamen und Einstellungen in dieser Liste.

1. Das Entra-Admin-Center öffnen (`https://entra.microsoft.com`) und mit dem Azure-Konto anmelden.
2. Zu den App-Registrierungen gehen (Identity, Applications, App registrations) und "New registration" wählen.
3. Name: zum Beispiel `Klacks Distill`.
4. Unterstützte Kontotypen: Konten in einem beliebigen Verzeichnis **und** persönliche Microsoft-Konten (im Plan als "Any Entra ID
   Tenant + Personal Microsoft accounts" beschrieben). Nur so sollen Outlook.com und Microsoft 365 mit derselben ID gehen. Welche
   Auswahl im Portal genau so heisst und ob sie für persönliche Konten nötig ist, ist **offen**.
5. Umleitungs-URI (Redirect URI): leer lassen; die Gerätecode-Anmeldung braucht laut Plan keine.
6. Registrieren. Auf der Übersichtsseite die "Application (client) ID" kopieren: das ist die Anwendungs-ID für Distill.
7. Unter "Authentication" die Einstellung für öffentliche Clients einschalten ("Allow public client flows" auf "Yes") und speichern.
   Laut Plan lehnt Microsoft die Gerätecode-Anmeldung sonst ab. Ob die Einstellung so heisst, wo sie steht und ob sie nötig ist, ist **offen**.
8. Unter "API permissions" die delegierte Berechtigung `IMAP.AccessAsUser.All` hinzufügen (laut Plan unter "APIs my organization uses",
   "Office 365 Exchange Online", "Delegated permissions"). `offline_access` fordert Distill bei der Anmeldung selbst an. Ob der
   Eintrag für persönliche Konten nötig ist und wo er steht, ist **offen**.
9. **Kein** Client-Geheimnis und kein Zertifikat anlegen ("Certificates & secrets" bleibt leer).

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
Erwartung, noch nicht ausprobiert.

Der Tenant steht in `MicrosoftSignIn:Tenant` und ist `common` (so ausgeliefert). **[laut Plan, vor dem ersten Versuch am echten
Portal zu prüfen]** `common` gilt für persönliche und Firmenkonten; wer nur persönliche Konten braucht, kann `consumers`
eintragen. Erlaubt sind für den Tenant nur Buchstaben, Ziffern, Punkte und Bindestriche (höchstens 100 Zeichen).

## Erster Versuch (Reihenfolge)

1. Azure-Konto anlegen (Schritt 0) und die Anwendung registrieren (Schritte im Portal). Dabei notieren, was das Portal wirklich zeigt.
2. Die Anwendungs-ID eintragen und die API neu starten (siehe oben).
3. **IMAP im Postfach einschalten.** **[geprüft]** Bei Outlook.com ist IMAP ab Werk ausgeschaltet und muss in den Einstellungen des
   Postfachs eingeschaltet werden. **[laut Plan, vor dem ersten Versuch am echten Postfach zu prüfen]** Der Weg dorthin: Outlook im
   Browser, Settings, Mail, Forwarding and IMAP, "Let devices and apps use IMAP" einschalten, speichern. Bei Microsoft 365
   entscheidet deine IT, ob IMAP für das Postfach erlaubt ist.
4. `scripts\smoke-setup.ps1`: Postfach hinzufügen (bei einer Microsoft-Adresse schlägt das Skript die Microsoft-Anmeldung vor). Das
   Skript zeigt eine Adresse von Microsoft und einen Code. Adresse im Browser öffnen, Code eingeben, mit **genau dem Microsoft-Konto
   dieses Postfachs** anmelden und die Frage bestätigen. Das Skript wartet und testet das Postfach danach sofort.
5. `scripts\smoke-run.ps1`: ein Lauf.
6. Beim Abschluss die Anleitung korrigieren: bestätigte Aussagen als geprüft kennzeichnen, abweichende berichtigen.

## Gut zu wissen

- Auf der Zustimmungsseite zeigt Microsoft vermutlich einen Hinweis auf einen nicht verifizierten Herausgeber, solange die
  Anwendung nicht verifiziert ist. **[laut Plan, vor dem ersten Versuch am echten Portal zu prüfen]**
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

## Zugriff zurückziehen

- Du kannst Distill den Zugriff jederzeit bei Microsoft entziehen, in den Einstellungen deines Microsoft-Kontos bei den Apps und
  Diensten mit Zugriff auf dein Konto. **[laut Plan, vor dem ersten Versuch am echten Portal zu prüfen: genaue Stelle und Namen]**
  Bei einem Firmen- oder Schulkonto kann es auch die IT tun.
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
