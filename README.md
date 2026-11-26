# Klacks.Distill

Distill liest ein IMAP-Postfach nur lesend und lässt jede neue Mail von einem KI-Modell zu einer kurzen Notiz verdichten:
Thema, Kern, erwartete Aktion, Frist, Art und Wichtigkeit von 1 bis 5. Für die Art gilt die erste passende Regel: 1. `Request` = Anfrage
(jemand will etwas von dir, auch automatisch, zum Beispiel "Bestätige deine Anmeldung"), auch wenn die Mail zugleich eine Antwort ist;
2. `Reply` = Antwort (jemand antwortet auf etwas, das du gesendet hast, und will nichts, zum Beispiel eine Absage oder ein Dank);
3. `Notification` = Meldung (alles andere). Eine Anfrage und eine Antwort haben nie weniger als Wichtigkeit 3. Eine Frist steht nur in der
Notiz, wenn die Mail sie nennt oder sie direkt aus der Mail folgt; das Modell soll keine erfinden. Massenmails (Newsletter, Mailinglisten) erkennt es selbst;
von ihnen gehen nur Absender und Betreff (nie der Text) zu einer kurzen Vorprüfung an die KI, die Wichtiges wie Sicherheitsmeldungen, Rechnungen
oder Bestellungen herausfischt; nur diese Mails werden danach zusammengefasst. Konnte die Vorprüfung eine Massenmail nicht ansehen (kein
Modell, Tageslimit, Anbieter gestört oder keine brauchbare Antwort), holt ein späterer Lauf das nach: höchstens 10 solche Mails je Postfach
und Lauf, die neuesten zuerst, wieder nur mit dem gespeicherten Absender und Betreff. Hält die Vorprüfung sie dann für wichtig, holt Distill
genau diese Mail noch einmal nur lesend aus dem Postfach und fasst sie zusammen. Liegt sie nicht mehr im Postfach, bleibt sie abgelegt; gibt
die Vorprüfung auch beim dritten Versuch keine brauchbare Antwort, wird sie nicht mehr geprüft. Die Notizen liefert eine lokale API (`http://127.0.0.1:5080`, ohne Anmeldung, nur vom eigenen
Rechner erreichbar). Die Notizen sind immer in einer festen Sprache geschrieben (Einstellung `Distill:NoteLanguage`, Standard `en`;
`start-distill.ps1` setzt `de`), egal in welcher Sprache die Mail ist; das Feld `language` nennt die Sprache der Mail. Postfach-Passwörter und KI-Schlüssel werden verschlüsselt gespeichert und nie zurückgegeben.
Lizenz: AGPL-3.0-only. Tests: `dotnet test` im Repository-Ordner.

## Erster Probelauf

Du brauchst zwei PowerShell-7-Fenster (`pwsh`). Die Datenbank `distill` auf `localhost:5434` muss laufen.

1. **Fenster 1, die API starten und offen lassen:**
   `pwsh -File C:\SourceCode\Klacks.Distill\scripts\start-distill.ps1`
   Es schaltet die automatische Abfrage aus (es läuft nur der eine Lauf, den du selbst startest). Warte auf "Now listening on". Beenden mit Strg+C.
   Die Einstellung bleibt in den User Secrets des Api-Projekts; wieder einschalten: `dotnet user-secrets remove Distill:PollingEnabled --project C:\SourceCode\Klacks.Distill\Klacks.Distill.Api`.
2. **Fenster 2, einrichten:**
   `pwsh -File C:\SourceCode\Klacks.Distill\scripts\smoke-setup.ps1`
   Fragt dich nach: KI-Anbieter (Nummer), API-Schlüssel (unsichtbar), Modell-ID und Anzeigename, dann je Postfach den Namen
   (zum Beispiel "Privat" oder "Firma"), die E-Mail-Adresse, den IMAP-Server, SSL ja/nein, Port, Benutzernamen und das Passwort (unsichtbar).
   Den IMAP-Server schlägt das Skript aus der E-Mail-Adresse vor: Es schlägt nur die Domain (den Teil nach dem @) bei deinem DNS-Server nach
   (MX- und SRV-Eintrag `_imaps._tcp`), probiert die Kandidaten (SRV-Ziel, MX-Rechner mit `imap` als erstem Namensteil, `imap.<domain>`,
   `mail.<domain>`) mit einer kurzen, leeren Verbindung auf Port 993 und bietet den ersten erreichbaren an (Enter = übernehmen). Du kannst
   immer einen anderen Servernamen eintippen; ein Name mit `@`, `://`, `/`, Leerzeichen oder `:` wird abgelehnt. Als Benutzername wird die
   E-Mail-Adresse vorgeschlagen.
   Du kannst es jederzeit wiederholen. Der gewählte KI-Anbieter erhält den Text deiner Mails.
   Jedes neue Postfach wird sofort getestet (Anmeldung und Ordner INBOX, nur lesend, ohne eine Mail zu lesen). Du siehst pro Ergebnis
   einen eigenen Satz: verbunden, Anmeldung abgelehnt, Server nicht erreichbar, verschlüsselte Verbindung fehlgeschlagen,
   Ordner nicht gefunden oder anderer Fehler. Schlägt der Test fehl, bietet das Skript an, das Postfach zu löschen und die Angaben
   noch einmal einzugeben. Mit "Weiteres Postfach hinzufügen?" legst du mehrere Postfächer in einer Sitzung an. Vorhandene Postfächer
   kannst du im selben Skript testen oder löschen; ein Löschen entfernt nur das Postfach, seine Notizen und Verweise in Distill, auf dem
   Mailserver ändert sich nichts. Am Ende listet das Skript alle Postfächer mit ihrem Testergebnis.
3. **Fenster 2, der Lauf:**
   `pwsh -File C:\SourceCode\Klacks.Distill\scripts\smoke-run.ps1`
   Fragt einmal nach Bestätigung (sie nennt die Zahl der aktivierten Postfächer und dass pro Postfach höchstens 50 Mails der letzten
   7 Tage gelesen werden), liest dann alle aktivierten Postfächer und zeigt Zähler, Notizen und aufgegebene Mails auf dem Bildschirm,
   jeweils mit dem Namen des Postfachs. Die Notizen-Tabelle hat eine Spalte "Art" (Anfrage, Antwort, Meldung); ein Abschnitt "Als Massenmail
   abgelegt" listet die Massenmails mit "Geprüft" ja/nein (ja = erledigt: meist als unwichtig beurteilt, seltener nach drei Versuchen ohne brauchbare
   Antwort aufgegeben oder nicht mehr im Postfach; nein = wird von einem späteren Lauf nachgeprüft). Es schreibt nichts auf die Platte. Nur der letzte Block ("zum Weitergeben geeignet") enthält
   keine Mail-Inhalte; alles darüber ist privat. Er nennt die Zähler des Laufs (auch "Massen, wichtig", "Massen, ungeprüft" und die vier Zähler der
   Nachprüfung: "Massen, nachgeprüft", "Nachgeprüft, wichtig", "Massen, aufgegeben", "Massen, verschwunden"), die Zahl der
   Notizen je Art und je Wichtigkeit und je Postfach nur Zahlen (Notizen, aufgegebene Mails, letzter Fehlertyp)
   unter dem Anzeigenamen. Wähle also Anzeigenamen, die du weitergeben darfst.

Die API kennt dafür zwei Aufrufe mehr: `POST /api/source-accounts/{id}/test` (Antwort: `ok`, `kind` und `messageCount`; `kind` ist
`Connected`, `AuthenticationFailed`, `ServerUnreachable`, `TlsFailed`, `FolderNotFound` oder `Failed`, nie ein Text vom Server) und
`DELETE /api/source-accounts/{id}` (204, oder 404 bei unbekannter Id). Aufzählungen erscheinen in der API als Text, nicht als Zahl.
`GET /api/messages/bulk` listet die als Massenmail abgelegten Mails (neueste zuerst, höchstens 100) mit Absender, Betreff und `preChecked`
(ist die Mail erledigt, also beurteilt, aufgegeben oder nicht mehr im Postfach?); `GET /api/messages/failed` listet die aufgegebenen Mails.
