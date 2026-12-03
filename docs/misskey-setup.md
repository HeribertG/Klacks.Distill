# Einen Misskey-Server mit Distill verbinden: Schritt für Schritt

**Stand: Die Schnittstelle von Distill und der Dialog in der Oberfläche (Einstellungen, Bereich «Konten», Plus, «Misskey») sind
gebaut und mit Tests und einer Attrappe eines Servers geprüft, aber an keinem echten Misskey-Server im Lauf ausprobiert; den Dialog hat
der Owner noch nicht gesehen.** Technik und alle Antworten der Schnittstelle: [`api.md`](api.md), Abschnitt «Misskey». Was bis zum
ersten gemeinsamen Lauf offen ist, steht im Abschnitt 8.

Das Verbinden ist freiwillig. Distill liest bei Misskey **nur, was an dich gerichtet ist**: Erwähnungen von dir, Antworten auf deine
Notizen, Zitate deiner Notizen, Direktnotizen an dich und Chatnachrichten, die dir jemand einzeln (eins zu eins) schickt. Reaktionen,
Renotes, Folgen, Umfrage-Enden und alles andere sind kein Thema für Distill: Sie werden nicht einmal abgeholt.

## 1. Was du vorher brauchst

- Ein Konto auf einem Misskey-Server, bei dem du dich im Browser anmelden kannst. In diesem Text heisst der Server `misskey.example`;
  setz deinen eigenen ein.
- Der Server muss mindestens **Version 13.14.0** haben. Davor kann Distill sich nicht mit einem Zugangsschlüssel melden; bei einem
  älteren Server lehnt Distill das Verbinden ab (`tooOld`). Die **Chatnachrichten** gibt es erst ab **2025.4.0** und nur, wenn dein
  Server den Chat erlaubt (Abschnitt 6). Fehlt der Chat, liest Distill trotzdem deine Benachrichtigungen.
- Forks von Misskey (Sharkey, Iceshrimp, Firefish und andere) verspricht Distill nicht. Es kann klappen, ist aber nirgends geprüft.
- Distill läuft und du bist angemeldet (siehe README, «Der erste Start»).
- Eine KI eingestellt (README, Schritt «Zuerst die KI einstellen»), wenn das Konto mit KI laufen soll (Abschnitt 4). Ohne KI wählst du
  «Nur melden».
- Etwa fünf Minuten. Die Bestätigung auf deinem Server gilt höchstens zehn Minuten.

## 2. In Distill verbinden

Du kopierst keinen Schlüssel und gibst Distill kein Passwort. Ein Feld zum Einfügen eines Schlüssels gibt es **absichtlich nicht**:
Distill kann bei Misskey nicht prüfen, welche Rechte ein eingefügter Schlüssel hat (der Server verrät das nicht), und ein Schlüssel
aus deiner eigenen Browser-Sitzung könnte sogar alles. Stattdessen stellt dein Server selbst einen Schlüssel aus, der nur die zwei
Rechte hat, die Distill braucht. Der Dialog geht so:

1. **Serveradresse eingeben.** Der Name ohne alles Weitere (`misskey.example`) oder die `https`-Adresse. Distill nimmt nur eine
   öffentliche Adresse: kein Port, kein Pfad (ein Server in einem Unterordner geht darum nicht), keine Zugangsdaten in der Adresse,
   keine Zahlenadresse (IP), keinen Namen aus einem Wort und keinen Namen auf `.local`, `.internal`, `.lan`, `.home.arpa`, `.test`
   oder `.invalid`. Dazu optional ein Name für das Konto (ohne Angabe nimmt Distill die Serveradresse; den Namen, den der Server von sich selbst nennt,
   übernimmt Distill nie), der Modus («Mit KI
   verdichten» oder «Nur melden», Abschnitt 4) und ob «Nur melden» eine Vorschau zeigt.
2. **Distill fragt deinen Server**, ob es ein Misskey-Server ist und welche Version er hat. Danach zeigt dir der Dialog das Symbol
   **«Auf deinem Server bestätigen»** (ein Pfeil aus einem Kasten; der Hinweis nennt den Befehl) und einen Zähler.
3. **Auf deinem Server bestätigen.** Das Symbol öffnet in einem neuen Tab die Bestätigungsseite deines Servers. Die Adresse baut Distill
   selbst aus dem Namen, den du eingegeben hast; eine Adresse, die dein Server nennt, öffnet Distill nie. Melde dich auf dem Server an
   (falls du es nicht schon bist) und erlaube die Anwendung **«Klacks Distill (read-only)»** mit **genau zwei Rechten**: «Benachrichtigungen
   lesen» und «Chats durchsuchen» (so heissen sie auf deutschen Servern; die Beschriftung deines Servers kann abweichen). Sieht die Seite
   mehr Rechte vor, bestätige nicht und brich ab. Danach kommst du zu Distill zurück.
4. Das Fenster in Distill geht von selbst weiter, sobald du bestätigt hast (es fragt dazu alle paar Sekunden nach), und legt das Konto
   an. Schliesst du es vorher, bricht das Verbinden ab: Es wird nichts gespeichert.

Distill holt den Schlüssel selbst ab und speichert ihn verschlüsselt. Du siehst ihn nie, und er geht nie an deinen Browser. Der Server
gibt ihn nur einmal heraus.

**Mehrere Konten:** Jeder Server ist ein eigenes Konto in Distill, und auch mehrere Konten auf demselben Server sind möglich (je eins
pro Benutzer). Du kannst beliebig viele verbinden, jedes mit eigenem Namen, Modus und eigener Leseposition. Dasselbe Konto auf
demselben Server geht nur einmal («gibt es schon»); drei Verbindungen gleichzeitig sind möglich.

## 3. Was Distill liest, und was nie

**Es liest** (immer nur lesend, nur bei deinem eigenen Server):

- aus deinen **Benachrichtigungen** nur drei Arten: *Erwähnung* («@du»), *Antwort* auf eine Notiz von dir und *Zitat* einer Notiz von
  dir. Ist die Notiz eine **Direktnotiz** (nur für dich sichtbar), meldet Distill sie als Direktnachricht. Pro Notiz gibt es eine
  Notiz in Distill. **Ein Zitat zeigt Distill wie eine Erwähnung**; die Notiz hat keine eigene Bezeichnung dafür.
- aus dem **Chat** die jeweils neueste Nachricht jeder Person, die dir eins zu eins schreibt (nicht Gruppenräume, nicht deine eigenen
  Nachrichten).
- den Text der Notiz oder der Chatnachricht, den dein Server mitliefert; **Markup von Misskey** (zum Beispiel `**fett**` oder
  `$[...]`) bleibt als gewöhnlicher Text stehen;
- bei einem Abruf höchstens drei Seiten der Benachrichtigungsliste und daraus höchstens 20 neue Nachrichten (Notizen und Chat
  zusammen); was übrig bleibt, kommt beim nächsten Abruf dran, soweit Distill es erreicht (Abschnitt 6);
- beim Verbinden einmalig die letzten sieben Tage vor dem Verbinden, höchstens 20 Nachrichten, die neuesten zuerst, nie weiter zurück
  als 90 Tage.

**Es tut nie:**

- schreiben, antworten, Reaktionen geben, renoten, folgen, melden oder löschen;
- eine Benachrichtigung oder eine Chatunterhaltung als gelesen markieren. Misskey würde das bei einer Abfrage der Benachrichtigungen
  von selbst tun, wenn man es nicht ausdrücklich verbietet; Distill **verbietet es in jeder einzelnen Abfrage** und sendet eine
  Abfrage ohne dieses Verbot gar nicht erst. Der Chat wird nur über die Liste der neuesten Nachrichten gelesen, nie über die
  einzelne Unterhaltung, denn das würde sie als gelesen markieren. In deinem Misskey bleiben deine Benachrichtigungen und Chats so
  «neu», wie sie waren;
- dein Profil lesen, deine Anmeldezeit («heute angemeldet») oder deine «zuletzt aktiv»-Zeit berühren, mit einem Passwort oder einem
  Cookie arbeiten;
- den Schlüssel auf dem Server widerrufen oder ändern (Abschnitt 5);
- sich an einer anderen Adresse melden als an deinem eigenen Server: jede Anfrage geht an den Namen, den du eingegeben hast, und an
  keine Adresse, die ihm eine Antwort nennt.

Technisch ist der Schlüssel auf zwei Lese-Rechte begrenzt, und der Server erlaubt damit nur lesende Anfragen; dazu erlaubt Distill
selbst nur sechs feste Anfragen, jede mit einem genau geprüften Inhalt. Automatische Tests schlagen fehl, sobald im Code eine andere
Anfrage oder ein anderer Inhalt auftaucht.

**Was gespeichert wird:** je Nachricht eine Referenz mit Absender-Name, Zeit, Art und der Nummer der Notiz oder Chatnachricht, und die
Notiz. Misskey hat keinen Betreff. **Den Text der Nachricht speichert Distill nicht**, nur die Notiz daraus.

## 4. Was an die KI geht

Ein neues Misskey-Konto läuft im Modus **«Mit KI verdichten»**. Dann bekommt der KI-Anbieter, den du eingestellt hast (bei einem
Anbieter in der Cloud also eine fremde Firma):

- den Text der Notiz oder der Chatnachricht;
- den Namen des Absenders;
- die Zeit und die Art (Erwähnung, Antwort oder Direktnachricht);
- das Wort «Misskey».

**Nie** an die KI gehen: die Adresse deines Servers, irgendeine Nummer (Notiz, Benachrichtigung, Chat, Benutzer) und dein Schlüssel.
Es gibt keinen früheren Zusammenhang («Kontext») für die KI: Sie sieht nur die eine Nachricht, nicht das Gespräch.

**Eine Direktnotiz und eine Chatnachricht gehen im Modus «Mit KI verdichten» ebenfalls an deinen KI-Anbieter.** Willst du das für
dieses Konto nicht, stell es auf **«Nur melden»**: Dann geht nichts an eine KI, und die Notiz zeigt den Anfang des Textes (wenn
«Vorschau» an ist) oder einen festen Satz. Das gilt ab der Umstellung für neue Nachrichten. **Eine Nachricht, die einmal im Modus «Nur
melden» aufgenommen wurde, geht nie an eine KI, auch nicht nach dem Zurückstellen auf «Mit KI verdichten».** Umgekehrt bleibt eine
schon verdichtete Nachricht verdichtet. Mehr dazu, auch zum Tageslimit der KI: README und [`api.md`](api.md).

## 5. Neu verbinden, prüfen, entfernen

- **Neu verbinden:** Nimmt dein Server den Schlüssel nicht mehr an (du hast ihn dort entfernt, oder der Server hat ihn verworfen),
  zeigt Distill beim Konto «Anmelden nötig» und in der Liste den Hinweis. Nimm beim Konto das **Schlüssel-Symbol**: Es startet dieselbe
  Bestätigung wie beim Verbinden, mit dem gespeicherten Server. Distill nimmt nur einen Schlüssel desselben Benutzers an; meldest du
  dich auf dem Server mit einem anderen Konto an, ändert sich nichts («anderes Konto»). **Dasselbe Ergebnis «anderes Konto» erscheint
  auch, wenn du das Konto, das du erneuern wolltest, inzwischen in Distill gelöscht hast:** Distill findet es nicht mehr und speichert
  nichts; entferne den neuen Schlüssel auf dem Server und verbinde das Konto neu als neues Konto. Lesestand, Referenzen und Notizen bleiben.
  **Der alte Schlüssel bleibt auf dem Server bestehen**, bis du ihn dort entfernst (siehe unten); ein neuer ersetzt ihn nicht.
- **Verbindung prüfen:** Die Prüfung des Kontos fragt deinen Server einmal nach einer Benachrichtigung (ohne etwas als gelesen zu
  markieren) und danach einmal nach dem Chat. Sie meldet «verbunden», «bremst», «fehlgeschlagen» oder, wenn die Benachrichtigungen
  gehen und der Chat nicht, **«Benachrichtigungen ok, Chat nicht verfügbar»** (`MisskeyChatUnavailable`; Abschnitt 6). Nimmt der Server
  den Schlüssel nicht mehr an, kennzeichnet die Prüfung das Konto als neu zu verbinden.
- **Entfernen:** Entfernst du das Konto in Distill, löscht Distill es mit allen Referenzen, Notizen und dem Lesestand, **nur in
  Distill**. **Auf dem Server bleibt der Schlüssel gültig, bis du ihn entfernst:** Öffne in Misskey deine Einstellungen und dort die
  Liste der **autorisierten Anwendungen** (auf deutschen Servern «Authorisierte Anwendungen»; wie die Seite bei deinem Server
  heisst, kann abweichen) und entferne die Anwendung **«Klacks Distill (read-only)»**. Distill widerruft den Schlüssel nicht selbst:
  Das wäre die einzige schreibende Anfrage, die Distill je an deinen Server schicken würde, und «nur lesen» gilt ohne Ausnahme.
  **Beim Neu-Verbinden bleibt der alte Zugang bestehen, bis du ihn dort entfernst.** In der Liste kann deshalb mehr als ein Eintrag
  «Klacks Distill (read-only)» stehen; entferne die, die du nicht mehr brauchst. Welcher der aktuelle ist, siehst du nicht.
- **Ein Schlüssel, den Distill nie abgeholt hat:** Hast du auf dem Server bestätigt und das Fenster in Distill vorher geschlossen,
  oder ist die Zeit abgelaufen, oder war das Konto schon da («gibt es schon»), steht auf dem Server ein Schlüssel «Klacks Distill
  (read-only)», den Distill nie benutzt (oder nicht mehr kennt). Entferne ihn auf dieselbe Weise.

## 6. Die Grenzen, ehrlich gesagt

- **Server vor 13.14.0** werden abgelehnt (`tooOld`); **Forks** nicht versprochen (Abschnitt 1).
- **Der Chat braucht Misskey ab 2025.4.0** und einen Server, dessen Rollen den Chat erlauben. Sonst zeigt die Prüfung «Chat nicht
  verfügbar», und Distill liest nur die Benachrichtigungen; es gibt dafür keine Fehlermeldung beim Konto. Ein älterer Server zeigt auf
  der Bestätigungsseite vermutlich das Recht «Chats durchsuchen» gar nicht an; dann liest der Schlüssel nur Benachrichtigungen.
- **Ist der Chat per Rolle ausgeschaltet**, beantwortet dein Server die Chat-Abfrage von Distill bei jedem Abruf mit einem Fehler (er
  zählt als Serverfehler 500 und kann in der Fehlerliste deines Servers auftauchen). Distill zeigt das nur in der Prüfung, nicht beim
  Konto.
- **Mehrere Chatnachrichten derselben Person zwischen zwei Abrufen** (alle fünf Minuten) erscheinen als **eine Notiz zur neuesten**.
  Misskey liefert ohne Markieren als gelesen nur die neueste Nachricht je Person; die ganze Unterhaltung zu lesen würde sie als
  gelesen markieren, und das tut Distill nie.
- **Gruppenräume im Chat zählen nicht.** Nur Chats eins zu eins.
- **Ein Zitat erscheint als Erwähnung** (Abschnitt 3).
- **Sehr viele neue Benachrichtigungen zwischen zwei Abrufen:** Antwortet der Server von der neuesten her, und sind es mehr als drei
  Seiten (150 Benachrichtigungen der drei Arten), behandelt Distill den Abruf wie ein erstes Lesen: Es nimmt die neuesten und zählt
  den Rest als übersprungen. **Ältere, ungelesene Benachrichtigungen können dabei verloren gehen.** Antwortet der Server von der
  ältesten her, bleibt, was nicht erreicht wurde, für den nächsten Abruf liegen.
- **Hat eine Benachrichtigungsrunde schon 20 Nachrichten gebracht, fragt Distill den Chat in diesem Abruf nicht.** Der nächste Abruf
  holt ihn nach (es geht dabei nur etwas verloren, wenn dieselbe Person inzwischen eine neuere Nachricht schreibt, siehe oben).
- **Das erste Lesen** nach dem Verbinden gilt als beendet, wenn die Benachrichtigungen bis zum Ende gelesen wurden; der Chat spielt
  dafür keine Rolle.
- **Der Server entscheidet, was eine Benachrichtigung ist.** Hast du eine Art abgeschaltet oder einen Thread stummgeschaltet, kommt sie
  nie bei Distill an.
- **Die Bestätigungsseite verlangt, dass du auf dem Server angemeldet bist.** Distill kann das nicht prüfen; steht dort ein
  Anmeldefenster, melde dich an und öffne das Symbol noch einmal. Das Fenster in Distill läuft dabei weiter (höchstens zehn Minuten).
- **Ein Server im privaten Netz wird abgelehnt**, ebenso ein Server in einem Unterordner. Das ist Absicht: Distill darf nur öffentliche
  Adressen ansprechen, ohne Weiterleitung und ohne Proxy.
- **Nach 90 Tagen wird gelöscht**, wie bei allen Quellen: Jede Notiz endet 90 Tage nach dem Schreiben, und eine Nachricht, die älter
  als 90 Tage ist, nimmt Distill gar nicht erst auf (README, «Nach 90 Tagen wird gelöscht»).
- **Der Link «Im Original öffnen»** führt zu `https://misskey.example/notes/<Nummer>` bzw. `https://misskey.example/chat/messages/<Nummer>`
  auf **deinem** Server, auch wenn die Notiz von einem anderen Server stammt.
- **Beiträge anderer Leute sind gewöhnliche Daten.** Distill behandelt den Text einer Notiz wie jeden anderen Text: Er kann nichts
  auslösen, aber eine Notiz kann unvollständig oder falsch zusammengefasst sein.

## 7. Wenn etwas nicht klappt, und wohin du schaust

Beim Verbinden meldet Distill:

- **Adresse nicht angenommen** (Statuscode 400): Die Adresse hat nicht die erlaubte Form (Abschnitt 2). Nichts wurde an einen Server
  geschickt.
- **Kein Misskey** (424, «notMisskey»): Die Adresse gehört offenbar nicht zu einem Misskey-Server. **Antwortet der Server auf die
  Frage nach seinen Angaben mit «nicht gefunden» (404), heisst das für Distill «kein Misskey».** Prüf die Adresse, zum Beispiel auf
  einen Tippfehler.
- **Zu alt** (424, «tooOld»): Der Server ist älter als Misskey 13.14.0 (Abschnitt 1).
- **Drei Verbindungen warten schon** (409): Warte, bis eine abgelaufen ist (höchstens zehn Minuten), und starte neu.
- **Bremst** (429): Der Server begrenzt die Anfragen. Versuch es nach der genannten Zeit oder ein paar Minuten später noch einmal.
- **Nicht erreichbar** (502): Der Server war nicht erreichbar oder hat etwas Unbrauchbares geantwortet: einen Serverfehler, eine
  Weiterleitung, eine Antwort ohne lesbares JSON, oder ein Name, der auf eine private Adresse zeigt. Distill läuft auch **nicht über
  einen Proxy**.

Nach dem Start meldet das Fenster einen dieser Ausgänge: *verbunden*; **«Abgelaufen oder abgelehnt»** (siehe unten); *gibt es schon*
(dieses Konto auf diesem Server ist schon in Distill; der neue Schlüssel auf dem Server bleibt ungenutzt, Abschnitt 5); *anderes
Konto* (beim Neu-Verbinden hast du dich auf dem Server mit einem anderen Konto angemeldet; nichts geändert); *Recht fehlt* (du hast
«Benachrichtigungen lesen» nicht erteilt, oder der Server hat es nicht erteilt; Distill braucht es); *Server bremst* (Distill wartet die
genannte Zeit und fragt weiter); *fehlgeschlagen* (der Server hat etwas Unerwartetes geantwortet, den Schlüssel nicht angenommen oder die
Antwort war nicht in Ordnung; es wurde nichts gespeichert).

**«Abgelaufen oder abgelehnt»:** Distill kann bei Misskey **nicht unterscheiden**, ob du noch nicht bestätigt hast oder ob du
abgelehnt hast: Der Server antwortet in beiden Fällen mit demselben «noch nicht». Darum gibt es kein eigenes «abgelehnt»; nach zehn
Minuten, oder wenn du abbrichst, meldet Distill «abgelaufen oder abgelehnt», und du startest neu. Drei seltene Folgen: Hat der Server
einmal eine Antwort geschickt, die Distill nicht lesen konnte, ist der Schlüssel für diesen Versuch verbraucht (der Server gibt ihn nur
einmal heraus); das Fenster meldet dann ebenfalls nach zehn Minuten «abgelaufen». Schlägt **nach dem Abschluss** das Speichern in der
Datenbank fehl (ein Datenbankfehler), **geht der Schlüssel verloren**: Distill hat ihn schon aus dem Wartezustand genommen, und der
Server gibt ihn nicht ein zweites Mal heraus. Dann widerrufst du die Anwendung «Klacks Distill (read-only)» auf dem Server
(Abschnitt 5) und verbindest neu. Und ein Schlüssel, den der Server nach dem Abbruch
oder nach Ablauf noch ausstellt, wird nicht gespeichert und bleibt auf dem Server, bis du ihn entfernst (Abschnitt 5).

**Startet Distill zwischendurch neu**, sind die wartenden Verbindungen weg; beginn dann von vorn.

Im Betrieb steht beim Konto in der Liste und auf der Seite «Abruf» einer dieser Werte:

- `MisskeyRateLimited` (Warnung): Der Server hat gebremst. Distill behält, was es gelesen hat, und macht beim nächsten Abruf weiter.
  Misskey erlaubt 30 Abfragen der Benachrichtigungen je 30 Sekunden und Benutzer, gemeinsam mit deinem eigenen Misskey-Programm; ein
  gewöhnlicher Abruf von Distill braucht davon eine (dazu eine Abfrage des Chats).
- `MisskeyTimeLimit` (Warnung): Das Lesen dieses Kontos hat in diesem Abruf sein Zeitlimit (zwei Minuten) erreicht; der nächste Abruf
  macht weiter. Traf eine Warnung oder ein Fehler das allererste Lesen, beginnt der nächste Abruf dieses erste Lesen von vorn (schon
  Gelesenes kommt nicht doppelt).
- `MisskeyUnavailable` (Fehler): Der Server war aus einem anderen Grund nicht lesbar (nicht erreichbar, ein Fehler, eine Antwort ohne
  JSON, eine private Adresse, oder ein «verboten», das nicht heisst, dass der Schlüssel ungültig ist, etwa eine Firewall oder eine
  Sperre deines Kontos).
- `SignInRequired`: Der Server nimmt den Schlüssel nicht mehr an; das Konto muss neu verbunden werden (Abschnitt 5).
- `MisskeyChatUnavailable` erscheint nur als Ergebnis der Prüfung (Abschnitt 5), nie beim Konto: Fällt nur der Chat aus, bleibt das
  Konto ohne Meldung, und die Benachrichtigungen werden weiter gelesen.

## 8. Noch nicht bestätigt

Distill geht bei diesen Punkten von einer Annahme aus; keine davon ist eine Tatsache. Sie werden beim ersten gemeinsamen Lauf mit dir
auf einem Misskey-Server deiner Wahl geprüft (nur lesend). **Stand: dieser Lauf hat noch nicht stattgefunden.** Es wurde nie eine Anfrage
an irgendeinen Misskey-Server geschickt; alles unten ist aus dem Quelltext von Misskey gelesen.

- **U1:** Die Abfrage, ob du bestätigt hast (`miauth/<Sitzung>/check`), nimmt Distill ohne Inhalt und ohne Angabe des Inhaltstyps an.
  Ersatz, wenn nicht: ein leerer JSON-Inhalt `{}`.
- **U2:** Die Adresse (`uri`), die dein Server in seinen Angaben nennt, ist `https://<Server>` ohne Pfad. Distill vergleicht nur den
  Servernamen darin.
- **U3:** Ein Server ändert die Form seiner Nummern nie. Die Leseposition hängt an der Reihenfolge der Nummern; eine Änderung hielte
  sie nur an (neue Nachrichten würden trotzdem nicht doppelt aufgenommen).
- **U4:** Forks behalten die Bestätigung, das Verbot des Markierens als gelesen, die Liste der neuesten Chatnachrichten und den
  Zugang mit dem Schlüssel im Kopf der Anfrage. Verspricht Distill nicht.
- **U5:** Ein Chat mit Benutzern anderer Server ist bei Misskey noch nicht möglich. Distill liest eine solche Nachricht trotzdem, falls
  sie je ankommt.
- **U6:** Wie die Seite heisst, auf der du den Schlüssel entfernst. Distill nennt den Namen der Anwendung («Klacks Distill (read-only)»);
  auf deutschen Servern lautet die Seite vermutlich «Authorisierte Anwendungen» (aus der Übersetzungsdatei gelesen, nie gesehen).
- **U7:** Die Antworten eines echten Servers auf jede der sechs Anfragen: Statuscodes, die Wartezeit bei «bremst», und dass der Server
  bei ausgeschaltetem Chat wie beschrieben antwortet (ein Fehler 500, nicht 403).
- Ab welcher Misskey-Version der Server die Benachrichtigungen mit «seit» von der ältesten her liefert (Distill behandelt beide
  Reihenfolgen), und die Namen der Felder `fromUser`, `fromUserId` und `toRoomId` der Chatliste an einem echten Server.

## Quellen

Der Quelltext von Misskey (`misskey-dev/misskey`, Stand `3b6e1eb`, Zweig `develop`; dazu die Stände `13.13.2`, `13.14.0`, `2025.3.0` und
`2025.4.0` einzelner Dateien) und die Seite zu MiAuth in der Misskey Hub (`misskey-hub.net`), gelesen am **2026-12-02**. Es wurde nichts an
einen Misskey-Server gesendet, auch keine Abfrage.

- `ApiCallService.ts`, `ApiServerService.ts`: Zugang mit dem Schlüssel im Kopf (`Bearer`, ab 13.14.0), die Fehlerantworten, die Prüfung
  des Rechts, die Abfrage der Bestätigung (nur einmal).
- `endpoints/i/notifications.ts`, `NotificationService.ts`: `markAsRead` (Vorgabe: ein), die Reihenfolge der Antworten, Begrenzung auf
  500 Benachrichtigungen je Benutzer.
- `endpoints/chat/history.ts`, `chat/messages/user-timeline.ts`, `ChatService.ts`: die neueste Nachricht je Person, ohne Markieren als
  gelesen; die Unterhaltung selbst markiert als gelesen.
- `miauth.vue`, `MkAuthConfirm.vue`: die Bestätigungsseite zeigt die Rechte als Liste ohne Auswahl; `endpoints/miauth/gen-token.ts`.
- `NoteCreateService.ts`: eine Benachrichtigung je Notiz; die Direktnotiz kommt als Erwähnung oder Antwort mit Sichtbarkeit «nur für dich».
