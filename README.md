# Klacks.Distill

Distill liest ein IMAP-Postfach nur lesend und lässt jede neue Mail von einem KI-Modell zu einer kurzen Notiz verdichten:
Thema, Kern, erwartete Aktion, Frist und Wichtigkeit von 1 bis 5. Massenmails (Newsletter, Mailinglisten) erkennt es selbst
und sendet sie nicht an die KI. Die Notizen liefert eine lokale API (`http://127.0.0.1:5080`, ohne Anmeldung, nur vom eigenen
Rechner erreichbar). Postfach-Passwörter und KI-Schlüssel werden verschlüsselt gespeichert und nie zurückgegeben.
Lizenz: AGPL-3.0-only. Tests: `dotnet test` im Repository-Ordner.

## Erster Probelauf

Du brauchst zwei PowerShell-7-Fenster (`pwsh`). Die Datenbank `distill` auf `localhost:5434` muss laufen.

1. **Fenster 1, die API starten und offen lassen:**
   `pwsh -File C:\SourceCode\Klacks.Distill\scripts\start-distill.ps1`
   Es schaltet die automatische Abfrage aus (es läuft nur der eine Lauf, den du selbst startest). Warte auf "Now listening on". Beenden mit Strg+C.
   Die Einstellung bleibt in den User Secrets des Api-Projekts; wieder einschalten: `dotnet user-secrets remove Distill:PollingEnabled --project C:\SourceCode\Klacks.Distill\Klacks.Distill.Api`.
2. **Fenster 2, einrichten:**
   `pwsh -File C:\SourceCode\Klacks.Distill\scripts\smoke-setup.ps1`
   Fragt dich nach: KI-Anbieter (Nummer), API-Schlüssel (unsichtbar), Modell-ID und Anzeigename, dann Postfach-Name, IMAP-Server,
   SSL ja/nein, Port, Benutzername und Passwort (unsichtbar). Du kannst es jederzeit wiederholen. Der gewählte KI-Anbieter erhält den Text deiner Mails.
3. **Fenster 2, der Lauf:**
   `pwsh -File C:\SourceCode\Klacks.Distill\scripts\smoke-run.ps1`
   Fragt einmal nach Bestätigung, liest dann höchstens 50 Mails pro Postfach und zeigt Zähler, Notizen und aufgegebene Mails auf dem Bildschirm.
   Es schreibt nichts auf die Platte. Nur der letzte Block ("zum Weitergeben geeignet") enthält keine Mail-Inhalte; alles darüber ist privat.
