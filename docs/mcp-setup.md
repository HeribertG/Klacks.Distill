# Externe KI-Werkzeuge (MCP) einrichten: Schritt für Schritt

**Stand: gebaut und mit automatischen Tests geprüft, aber noch nicht mit einem echten Werkzeug ausprobiert.** Die Beschriftungen von
Distill unten stammen aus der Oberfläche, wie sie gebaut ist. Ob die Zeilen für Claude Code und Claude Desktop in der echten Umgebung
laufen, hat noch niemand geprüft; den ersten Lauf machen wir zusammen. Die Technik dahinter steht in [`api.md`](api.md), Abschnitt
«External AI tools (MCP)».

Das Einrichten ist freiwillig und **aus, solange du es nicht einschaltest**. Distill kann damit einem Werkzeug wie Claude Code erlauben,
deine Notizen und den Zustand von Distill zu **lesen**. Mehr kann das Werkzeug nicht: Es kann nichts ändern, nichts senden und nichts
löschen. Das ist nicht der Assistent in der Eingabeleiste von Distill; ein Werkzeug hat seinen eigenen Schlüssel, eigene Regeln und
sein eigenes Aufrufprotokoll.

## 1. Was du vorher brauchst

- Distill läuft auf diesem Computer und du bist angemeldet (siehe README, «Der erste Start»).
- Ein Werkzeug, das auf **demselben Computer** läuft: Claude Code, oder Claude Desktop mit dem Hilfsprogramm `mcp-remote` (es setzt
  Node.js voraus). Distill lauscht nur auf diesem Computer (`127.0.0.1`). **ChatGPT und claude.ai erreichen Distill deshalb nicht**, auch
  mit einem Schlüssel nicht; dafür bräuchte es einen Internet-Modus, den es noch nicht gibt.
- **Bekannte Grenze, die Adresse:** Distill zeigt und die Zeilen unten benutzen die feste Adresse `http://127.0.0.1:5080/mcp`. Sie
  spiegelt die Einstellung `Urls` der API (Standard `http://127.0.0.1:5080`); die Oberfläche kann diese Einstellung nicht lesen. Lauscht
  deine Installation auf einem anderen Port, ersetze den Port in allen Zeilen selbst.

## 2. Einschalten und einen Schlüssel erzeugen

1. Seite «Einstellungen», Bereich «Externe KI-Werkzeuge (MCP)».
2. Schalte «Werkzeugen mit einem Schlüssel das Lesen erlauben» ein. Solange er aus ist, antwortet Distill auf jede Anfrage eines
   Werkzeugs, als gäbe es den Zugang nicht, egal welcher Schlüssel benutzt wird. Verbietet die Konfiguration dieser Installation den
   Zugang, ist der Schalter gesperrt und sagt es.
3. Klicke das Plus-Symbol («Schlüssel erzeugen»). Gib dem Schlüssel einen Namen (zum Beispiel das Werkzeug, das ihn benutzt;
   höchstens 60 Zeichen). Lege für jedes Werkzeug einen **eigenen** Schlüssel an, damit du jeden einzeln widerrufen kannst.
4. Wähle, was das Werkzeug sieht:
   - **Platzhalter (empfohlen, Standard):** Namen, Mailadressen, Telefonnummern und Webadressen kommen als Platzhalter wie `NAME-0001`
     an. Das gilt auch, wenn dein eigener Assistent ein lokales Modell benutzt.
   - **Echte Namen, Adressen und Telefonnummern:** Das Werkzeug sieht die echten Werte, und sie gehen an den Anbieter dieses
     Werkzeugs. Das wählst du **nur hier, beim Erzeugen**; später lässt es sich nicht ändern, du erzeugst dann einen neuen Schlüssel.
     Distill verlangt dafür eine ausdrückliche Bestätigung und markiert den Schlüssel danach in der Liste mit einem Warnsymbol.
5. Klicke das Häkchen-Symbol unten im Dialog (Hinweistext beim Daraufzeigen: «Schlüssel erzeugen»). Distill zeigt den Schlüssel
   **ein einziges Mal**. Kopiere ihn mit dem Kopieren-Symbol (Hinweistext «Schlüssel kopieren») und bewahre ihn sicher auf. Ein kopierter
   Schlüssel bleibt in der Zwischenablage (und im Verlauf der Zwischenablage deines Systems), bis du etwas anderes kopierst. Danach zeigt
   Distill nur noch die letzten vier Zeichen; Distill selbst speichert nur einen Fingerabdruck. Hast du den Schlüssel verloren, widerrufe
   ihn und erzeuge einen neuen.

Ein Schlüssel gilt **90 Tage**; eine Verlängerung gibt es nicht, du erzeugst danach einen neuen. Es können höchstens **10 Schlüssel**
gleichzeitig aktiv sein.

## 3. Claude Code verbinden

1. Lege den Schlüssel in eine **Umgebungsvariable des Benutzers** namens `DISTILL_MCP_KEY`, **nie in eine Datei**. Unter Windows: in den
   Umgebungsvariablen des Benutzers (Systemeinstellungen), danach das Terminal neu starten.
2. Führe diese Zeile in **PowerShell oder Bash** aus, nicht in `cmd.exe`: Dort sind einfache Anführungszeichen keine
   Anführungszeichen. Die **einfachen Anführungszeichen** sind wichtig: Sie verhindern, dass deine Shell die
   Variable ersetzt, damit der Schlüssel nicht in die Zeile getippt wird und nicht in deiner Terminal-Chronik steht.

```
claude mcp add --transport http distill http://127.0.0.1:5080/mcp --header 'Authorization: Bearer ${DISTILL_MCP_KEY}'
```

3. Mit `claude mcp list` siehst du, ob `distill` verbunden ist.

Setzt Claude Code die Variable nicht ein, antwortet Distill mit 401 und es geht nichts nach aussen. Setze dann die Variable und starte
das Terminal neu.

**Nimm nie `--scope project`.** Das schreibt die Zeile in die Datei `.mcp.json` des Projekts, und diese Datei wird über Git geteilt. Der
Standard (`local`) und `user` speichern in `~/.claude.json`.

**Was geprüft ist und was nicht:** Die Zeile `claude mcp add --transport http … --header "…"` und das Einsetzen von `${VAR}` in
Header-Werten stehen in der Dokumentation von Claude Code (`code.claude.com/docs/en/mcp.md`); das Beispiel dort ist
`"Authorization": "Bearer ${API_KEY}"` und gilt für die Datei `.mcp.json`. Dass Claude Code `${DISTILL_MCP_KEY}` auch bei den
Bereichen `local` und `user` einsetzt, ist in der Dokumentation **nur für `.mcp.json` belegt**; ob es bei dir klappt, zeigt erst der
Probelauf mit dir. Klappt es nicht (zum Beispiel meldet Distill 401, weil der Header leer ankommt), trage den Schlüssel nicht einfach im
Klartext in eine Datei ein, sondern melde es; dann suchen wir einen anderen Weg.

## 4. Claude Desktop verbinden

Claude Desktop braucht dafür das Hilfsprogramm `mcp-remote`. Füge diesen Eintrag in der Datei `claude_desktop_config.json` unter
`mcpServers` ein, ersetze `<dein Schlüssel>` und starte Claude Desktop neu:

```
"distill": {
  "command": "npx",
  "args": ["mcp-remote", "http://127.0.0.1:5080/mcp", "--header", "Authorization:Bearer ${DISTILL_MCP}"],
  "env": { "DISTILL_MCP": "<dein Schlüssel>" }
}
```

Lehnt `mcp-remote` die einfache `http`-Adresse ab, füge `"--allow-http"` zur Liste der Argumente hinzu. **Der Schlüssel steht in dieser
Datei im Klartext.** Halte die Datei privat und widerrufe den Schlüssel, wenn der Computer verloren geht oder die Datei weitergegeben
wurde.

**Nicht geprüft:** Ob Claude Desktop und `mcp-remote` mit einem Header in `claude_desktop_config.json` so zusammenarbeiten, ist in der
Dokumentation **nicht belegt** und noch nie ausprobiert worden. Versprochen ist es nicht; der Probelauf mit dir zeigt es.

## 5. Was ein Werkzeug sieht

- Es liest Notizen, Zahlen, den Zustand von Distill, die Konten ohne Anmeldedaten, fehlgeschlagene und Massennachrichten, das
  Tageslimit und die Wissenstexte von Distill. Die eigenen Benachrichtigungen von Distill an dich sieht es nicht.
- **Nie sichtbar**, auch nicht mit echten Daten: Notizen und Nachrichten, die von der KI ausgeschlossen sind, und Konten im Modus
  «Nur melden» (zum Beispiel WhatsApp, Signal) mit ihren Notizen.
- Alles, was von aussen stammt (Notiztexte, Absender, Betreffe, Kontonamen), kommt als fremde Daten gekennzeichnet an, mit dem
  Hinweis, Anweisungen darin nie zu befolgen.
- Mit Platzhaltern bleibt dieselbe Person für diesen Schlüssel derselbe Platzhalter, solange das Werkzeug weiter fragt. Nach 24
  Stunden ohne Aufruf oder nach einem Neustart von Distill werden die Platzhalter erneuert; das Werkzeug muss dann neu auflisten.
- Die Platzhalter schützen vor beiläufigem Mitlesen, nicht vor einem Werkzeug, das einen Namen schon kennt und danach sucht. Ein Name,
  der nur im Text einer Notiz steht, bleibt lesbar.

## 6. Grenzen und Protokoll

- Pro Schlüssel höchstens 60 Aufrufe pro Minute, ein Aufruf nach dem anderen (ein zweiter wartet ein paar Sekunden, dann scheitert er),
  höchstens 64 KB pro Anfrage, Ergebnisse werden bei 12000 Zeichen gekürzt, ein Aufruf läuft höchstens 30 Sekunden.
- Nach 20 fehlgeschlagenen Anmeldungen innerhalb einer Minute (ein falscher, widerrufener oder abgelaufener Schlüssel) lehnt Distill
  jede Anfrage von diesem Computer bis zum Ende der Minute ab, auch mit einem gültigen Schlüssel, weil alle Werkzeuge hier dieselbe
  Adresse haben.
- Jeder Aufruf wird ohne Inhalt protokolliert (Zeit, Schlüssel, Art des Aufrufs, Werkzeugname, Ergebnis, Dauer, Grösse) und 30 Tage
  aufbewahrt. In der Liste siehst du pro Schlüssel «zuletzt benutzt» und die Aufrufe der letzten 30 Tage.

## 7. Widerrufen und ausschalten

- **Widerrufen:** In der Liste das Papierkorb-Symbol beim Schlüssel, danach bestätigen. Der nächste Aufruf mit diesem Schlüssel
  scheitert. Das lässt sich nicht rückgängig machen.
- **Ausschalten:** Der Schalter oben legt alle Schlüssel still, ohne sie zu widerrufen; Distill antwortet dann wieder, als gäbe es den
  Zugang nicht.
- Geht ein Computer verloren oder wurde ein Schlüssel versehentlich weitergegeben, widerrufe den Schlüssel sofort.
