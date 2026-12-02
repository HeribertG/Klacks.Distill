# Ein Discourse-Forum mit Distill verbinden: Schritt für Schritt

**Stand: Die Schnittstelle von Distill und der Dialog in der Oberfläche (Einstellungen, Bereich «Konten», Plus, «Discourse-Forum»)
sind gebaut und mit einer Attrappe eines Forums bzw. mit Tests geprüft, aber an keinem echten Forum im Lauf ausprobiert.** Technik und
alle Antworten der Schnittstelle: [`api.md`](api.md), Abschnitt «Discourse». Was bis zum ersten gemeinsamen Lauf offen ist, steht im
Abschnitt 8.

Das Verbinden ist freiwillig. Distill liest in einem Discourse-Forum **nur, was an dich gerichtet ist**: Erwähnungen von dir, Antworten
auf deine Beiträge, Zitate deiner Beiträge und private Nachrichten an dich. Gefällt-mir, Reaktionen, Abzeichen, Folgen, Beobachten,
Links, Änderungen, Gruppen-Zusammenfassungen und der Chat sind kein Thema für Distill: Sie werden nicht einmal abgeholt.

## 1. Was du vorher brauchst

- Ein Konto in einem Discourse-Forum, bei dem du dich im Browser anmelden kannst. In diesem Text heisst das Forum `forum.example`;
  setz dein eigenes ein.
- Das Forum muss das Verbinden **mit einem Code** anbieten. Das kann nur ein neues Discourse (die Funktion gibt es seit Juni 2026). Bei
  einem älteren Forum lehnt Distill das Verbinden ab, mit der Meldung, dass es eine neuere Version braucht. Ein Verbinden mit dem
  Abtippen eines langen Textes baut Distill bewusst nicht.
- Distill läuft und du bist angemeldet (siehe README, «Der erste Start»).
- Eine KI eingestellt (README, Schritt «Zuerst die KI einstellen»), wenn das Konto mit KI laufen soll (Abschnitt 4). Ohne KI wählst du
  «Nur melden».
- Etwa fünf Minuten. Der Code im Forum gilt höchstens zehn Minuten.

## 2. In Distill verbinden

Du kopierst keinen Schlüssel und gibst Distill kein Passwort. Der Dialog («Konto hinzufügen», «Discourse-Forum») geht so:

1. **Forumadresse eingeben.** Der Name ohne alles Weitere (`forum.example`) oder die `https`-Adresse. Distill nimmt nur eine
   öffentliche Adresse: kein Port, kein Pfad (ein Forum in einem Unterordner, `example.org/forum`, geht darum nicht), keine
   Zugangsdaten in der Adresse, keine Zahlenadresse (IP), keinen Namen aus einem Wort und keinen Namen auf `.local`, `.internal`,
   `.lan`, `.home.arpa`, `.test` oder `.invalid`. Dazu optional ein Name für das Konto (ohne Angabe nimmt Distill den Titel des Forums),
   der Modus («Mit KI verdichten» oder «Nur melden», Abschnitt 4) und ob «Nur melden» eine Vorschau zeigt.
2. **Distill fragt dein Forum**, ob es ein Discourse mit dem Code-Verbinden ist, und zeigt dir dann einen **Code** (zwei Mal vier
   Zeichen) und den Knopf **«Im Forum bestätigen»**.
3. **Im Forum bestätigen.** Der Knopf öffnet in einem neuen Tab die Bestätigungsseite deines Forums. Die Adresse baut Distill selbst
   aus dem Namen, den du eingegeben hast; eine Adresse, die dein Forum nennt, öffnet Distill nie. Melde dich im Forum an (falls du es
   nicht schon bist), prüfe, dass der Code stimmt, und bestätige die Anwendung **«Klacks Distill (read-only)»** mit der Berechtigung
   **«lesen»**. Sieht die Seite mehr Rechte als «lesen» vor, bestätige nicht und brich ab.
4. Das Fenster in Distill geht von selbst weiter, sobald du bestätigt hast (es fragt dazu alle paar Sekunden nach), und legt das Konto
   an. Schliesst du es vorher, bricht das Verbinden ab: Der Code verfällt, und es wird nichts gespeichert.

Distill holt den Schlüssel selbst ab und speichert ihn verschlüsselt. Du siehst ihn nie, und er geht nie an deinen Browser.

**Mehrere Foren:** Jedes Forum ist ein eigenes Konto in Distill. Du kannst beliebig viele verbinden, jedes mit eigenem Namen, Modus und
eigener Leseposition. Dasselbe Konto im selben Forum geht nur einmal («gibt es schon»); drei Verbindungen gleichzeitig sind möglich.

## 3. Was Distill liest, und was nie

**Es liest** (immer nur lesend, nur bei deinem eigenen Forum):

- deine **Mitteilungen** der vier Arten: *Erwähnung* («@du»), *Antwort* auf einen Beitrag von dir, *Zitat* eines Beitrags von dir und
  *private Nachricht*. Pro Beitrag gibt es eine Notiz. Ein **Zitat zeigt Distill wie eine Erwähnung**; die Notiz hat keine eigene
  Bezeichnung dafür.
- danach den Beitrag selbst (den Text, den der Autor geschrieben hat), nur wenn der Modus den Text braucht. Im Modus «Nur melden» ohne
  Vorschau liest Distill keinen Beitrag.
- bei einem Abruf höchstens drei Seiten der Mitteilungsliste und daraus höchstens 20 neue Nachrichten, die ältesten zuerst; was übrig
  bleibt, kommt beim nächsten Abruf dran;
- beim Verbinden einmalig die letzten sieben Tage vor dem Verbinden, höchstens 20 Nachrichten, die neuesten zuerst, nie weiter zurück
  als 90 Tage.

**Es tut nie:**

- schreiben, antworten, Gefällt-mir geben, Lesezeichen setzen, melden oder löschen;
- eine Mitteilung als gelesen markieren. In deinem Forum bleiben deine Mitteilungen so «neu», wie sie waren (so ist der Aufbau; ob es
  bei deinem Forum so aussieht, wird beim ersten Lauf geprüft, Abschnitt 8);
- deine «Online»-Zeit im Forum berühren. Distill meldet sich nicht als «anwesend»;
- den Schlüssel im Forum widerrufen oder ändern (Abschnitt 6);
- sich an einer anderen Adresse melden als an deinem eigenen Forum: jede Anfrage geht an den Namen, den du eingegeben hast, und an
  keine Adresse, die ihm eine Antwort nennt.

Technisch ist der Schlüssel auf das Recht «lesen» begrenzt, das Forum erlaubt damit nur lesende Anfragen; dazu erlaubt Distill selbst
nur drei feste lesende Anfragen (du selbst, die Mitteilungsliste, ein Beitrag) und beim Verbinden vier feste Anfragen ohne Schlüssel.
Automatische Tests schlagen fehl, sobald im Code eine andere Anfrage auftaucht.

**Was gespeichert wird:** je Nachricht eine Referenz mit Absender-Name, Thema, Zeit, Art und der Nummer des Beitrags, und die Notiz.
**Den Text der Nachricht speichert Distill nicht**, nur die Notiz daraus.

## 4. Was an die KI geht

Ein neues Discourse-Konto läuft im Modus **«Mit KI verdichten»**. Dann bekommt der KI-Anbieter, den du eingestellt hast (bei einem
Anbieter in der Cloud also eine fremde Firma):

- den Text des Beitrags;
- den Benutzernamen des Absenders und den Titel des Themas;
- die Zeit und die Art (Erwähnung, Antwort oder private Nachricht);
- das Wort «Discourse».

**Nie** an die KI gehen: die Adresse deines Forums, irgendeine Nummer (Beitrag, Mitteilung, Thema, Benutzer) und dein Schlüssel.
Es gibt keinen früheren Zusammenhang («Kontext») für die KI: Sie sieht nur den einen Beitrag, nicht das Gespräch.

**Eine private Nachricht geht im Modus «Mit KI verdichten» ebenfalls an deinen KI-Anbieter.** Willst du das für dieses Konto nicht,
stell es auf **«Nur melden»**: Dann geht nichts an eine KI, und die Notiz zeigt den Anfang des Textes (wenn «Vorschau» an ist) oder
einen festen Satz. Das gilt ab der Umstellung für neue Nachrichten. **Eine Nachricht, die einmal im Modus «Nur melden» aufgenommen
wurde, geht nie an eine KI, auch nicht nach dem Zurückstellen auf «Mit KI verdichten».** Umgekehrt bleibt eine schon verdichtete
Nachricht verdichtet. Mehr dazu, auch zum Tageslimit der KI: README und [`api.md`](api.md).

## 5. Die fünf Entscheide, in einfachen Worten

Diese fünf Punkte hat die Entwicklung am 2026-12-02 mit den vorgeschlagenen Standardwerten festgelegt, weil sie jederzeit änderbar
sind. Sag Bescheid, wenn du es anders willst.

1. **Gruppen-Erwähnungen, Einladungen in ein bestehendes privates Gespräch und der Discourse-Chat zählen nicht.** Eine Erwähnung einer
   ganzen Gruppe (`@team`, zu der du gehörst) kann in einem grossen Forum sehr laut sein; bei einer Einladung gibt es noch keinen
   Beitrag zum Lesen; der Chat ist eine eigene Schnittstelle und wäre ein eigener späterer Schritt. Darum meldet Distill diese drei nicht.
2. **Ein Zitat erscheint als Erwähnung.** Wer deinen Beitrag zitiert, hat sich auf dich bezogen; das sagt eine Erwähnung auch. Eine
   eigene Bezeichnung «Zitat» gibt es nicht.
3. **Distill widerruft den Schlüssel nicht selbst, wenn du das Forum in Distill entfernst.** Das wäre die einzige schreibende Anfrage,
   die Distill je an dein Forum schicken würde; «nur lesen» gilt ohne Ausnahme. Du widerrufst den Schlüssel selbst (Abschnitt 6).
   Ein ungenutzter Schlüssel erlischt nach 180 Tagen ohnehin.
4. **Ein Forum ohne Code-Verbinden wird abgelehnt.** Es gibt keinen Notweg, bei dem du einen langen Text aus dem Forum in Distill
   einfügst. Alle neun Foren, die zur Prüfung angefragt wurden, bieten den Code an; ein sehr altes Forum nicht.
5. **Mehrere Antworten im selben Thema zwischen zwei Abrufen sind eine Notiz.** Das Forum fasst sie selbst zu einer einzigen Mitteilung
   zusammen und löscht die früheren. Distill macht dann eine Notiz zum neuesten Beitrag; die früheren zu lesen würde zusätzliche
   Anfragen kosten.

## 6. Neu verbinden, prüfen, entfernen

- **Neu verbinden:** Nimmt dein Forum den Schlüssel nicht mehr an (du hast ihn dort widerrufen, der Administrator hat die Schlüssel
  abgeschaltet, oder du bist gesperrt), zeigt Distill beim Konto «Anmelden nötig» und in der Liste den Hinweis. Nimm beim Konto das
  **Schlüssel-Symbol**: Es startet dieselbe Code-Bestätigung wie beim Verbinden, mit dem gespeicherten Forum. Distill nimmt nur einen
  Schlüssel desselben Forum-Kontos an; meldest du dich im Forum mit einem anderen Konto an, ändert sich nichts. Lesestand, Referenzen
  und Notizen bleiben.
- **Verbindung prüfen:** Die Prüfung des Kontos fragt dein Forum einmal, wer du mit dem gespeicherten Schlüssel bist, und meldet
  «verbunden», «bremst» oder «fehlgeschlagen». Nimmt das Forum den Schlüssel nicht mehr an, kennzeichnet sie das Konto als neu zu
  verbinden.
- **Entfernen:** Entfernst du das Konto in Distill, löscht Distill es mit allen Referenzen, Notizen und dem Lesestand, **nur in
  Distill**. **Im Forum bleibt der Schlüssel gültig, bis du ihn widerrufst:** Öffne im Forum dein Profil, dort die Einstellungen, den
  Bereich **«Sicherheit»**, und widerrufe die Anwendung **«Klacks Distill (read-only)»** in der Liste deiner Anwendungs-Schlüssel (wie
  das bei deinem Forum heisst, kann abweichen; es steht dort in der Liste «Apps» oder «API-Schlüssel»). Tust du es nicht, erlischt er
  nach 180 Tagen ohne Nutzung von selbst.
- **Ein Schlüssel, den Distill nie abgeholt hat:** Hast du im Forum bestätigt und das Fenster in Distill danach (innerhalb einer Minute)
  geschlossen, oder war das Konto schon da («gibt es schon»), steht im Forum ein Schlüssel «Klacks Distill (read-only)», den Distill nie
  benutzt. Widerrufe ihn auf dieselbe Weise in den Einstellungen unter «Sicherheit».

## 7. Wenn etwas nicht klappt, und wohin du schaust

Beim Verbinden meldet Distill:

- **Adresse nicht angenommen** (Statuscode 400): Die Adresse hat nicht die erlaubte Form (Abschnitt 2). Nichts wurde an ein Forum
  geschickt.
- **Kein Discourse** (424, «notDiscourse»): Die Adresse gehört offenbar nicht zu einem Discourse-Forum. Prüf die Adresse.
- **Kein Code-Verbinden** (424, «noDeviceCode»): Das Forum ist ein älteres Discourse. Ohne den Code kann Distill es nicht verbinden.
- **Lesen nicht erlaubt** (424, «readScopeNotAllowed»): Der Administrator des Forums erlaubt keinen Schlüssel, der nur lesen darf.
  Distill nimmt keinen Schlüssel mit mehr Rechten; das Forum lässt sich nicht verbinden.
- **Drei Verbindungen warten schon** (409): Warte, bis eine abgelaufen ist (höchstens zehn Minuten), und starte neu.
- **Bremst** (429): Das Forum begrenzt die Anfragen. Versuch es nach der genannten Zeit oder ein paar Minuten später noch einmal.
- **Nicht erreichbar** (502): Das Forum war nicht erreichbar oder hat etwas Unbrauchbares geantwortet: ein Fehler, eine Weiterleitung,
  eine Antwort ohne lesbares JSON, oder ein Name, der auf eine private Adresse zeigt. Distill läuft auch **nicht über einen Proxy**.

Nach dem Start meldet das Fenster einen dieser Ausgänge: *verbunden*; *abgelehnt* (du hast im Forum abgelehnt); *abgelaufen* (der Code
gilt höchstens zehn Minuten); *gibt es schon* (dieses Konto in diesem Forum ist schon in Distill; der neue Schlüssel im Forum bleibt
ungenutzt, Abschnitt 6); *anderes Konto* (beim Neu-Verbinden hast du dich im Forum mit einem anderen Konto angemeldet; nichts
geändert); *Lesen nicht erlaubt*; *Forum bremst* (Distill wartet die genannte Zeit und fragt weiter, der gesammelte Schlüssel bleibt bis
zum Ablauf erhalten); *fehlgeschlagen* (das Forum hat etwas Unerwartetes geantwortet oder die Antwort mit dem Schlüssel war nicht in
Ordnung; es wurde nichts gespeichert).

**Startet Distill zwischendurch neu**, sind die wartenden Verbindungen weg; beginn dann von vorn.

Im Betrieb steht beim Konto in der Liste und auf der Seite «Abruf» einer dieser Werte:

- `DiscourseRateLimited` (Warnung): Das Forum hat gebremst. Distill behält, was es gelesen hat, und macht beim nächsten Abruf weiter.
  Das Forum erlaubt einem Schlüssel 50 Anfragen pro Minute und 4000 pro Tag; ein gewöhnlicher Abruf braucht eine.
- `DiscourseTimeLimit` (Warnung): Das Lesen dieses Kontos hat in diesem Abruf sein Zeitlimit (zwei Minuten) erreicht; der nächste Abruf
  macht weiter. Traf eine Warnung oder ein Fehler das allererste Lesen, beginnt der nächste Abruf dieses erste Lesen von vorn (schon
  Gelesenes kommt nicht doppelt).
- `DiscourseUnavailable` (Fehler): Das Forum war aus einem anderen Grund nicht lesbar (nicht erreichbar, ein Fehler, eine Antwort ohne
  JSON, eine private Adresse, oder ein «verboten», das nicht heisst, dass der Schlüssel ungültig ist, etwa eine Firewall).
- `SignInRequired`: Das Forum nimmt den Schlüssel nicht mehr an; das Konto muss neu verbunden werden (Abschnitt 6).

## 8. Die Grenzen, ehrlich gesagt, und was noch nicht bestätigt ist

- **Schlüssel können enden.** Der Administrator eines Forums kann Schlüssel dieser Art oder das Recht «lesen» jederzeit abschalten;
  dann zeigt Distill «Anmelden nötig» oder das Verbinden scheitert.
- **Zwischen zwei Abrufen mehr als 180 neue Mitteilungen** an dich: Distill nimmt die neuesten und zählt den Rest als übersprungen.
  Distill liest die Liste nur von der neuesten her (das Forum kennt keine andere Richtung).
- **Gruppen-Erwähnungen und Chat zählen nicht** (Abschnitt 5).
- **Das Forum entscheidet, was eine Mitteilung ist.** Hast du im Forum eine Art von Mitteilung abgeschaltet, kommt sie nie bei Distill an.
- **Die Bestätigungsseite verlangt, dass du im Forum angemeldet bist.** Distill kann das nicht prüfen; steht dort ein Anmeldefenster,
  melde dich an und öffne den Knopf noch einmal.
- **Ein Forum im privaten Netz wird abgelehnt**, ebenso ein Forum in einem Unterordner. Das ist Absicht: Distill darf nur öffentliche
  Adressen ansprechen, ohne Weiterleitung und ohne Proxy.
- **Nach 90 Tagen wird gelöscht**, wie bei allen Quellen: Jede Notiz endet 90 Tage nach dem Schreiben, und eine Mitteilung, die älter
  als 90 Tage ist, nimmt Distill gar nicht erst auf (README, «Nach 90 Tagen wird gelöscht»).
- **Der Link «Im Original öffnen»** führt zu `https://forum.example/p/<Nummer>`; dein Forum leitet ihn auf den Beitrag im Thema weiter.
- **Beiträge anderer Leute sind gewöhnliche Daten.** Distill behandelt den Text eines Beitrags wie jeden anderen Text: Er kann nichts
  auslösen, aber eine Notiz kann unvollständig oder falsch zusammengefasst sein.

**Noch nicht an einem echten Forum bestätigt.** Distill geht bei diesen Punkten von einer Annahme aus; keine davon ist eine Tatsache.
Sie werden beim ersten gemeinsamen Lauf mit dir geprüft (nur lesend). **Stand: dieser Lauf hat noch nicht stattgefunden.**

- Die zwei Anfragen des Code-Verbindens (die Antwort auf den Start und auf das Nachfragen) wurden nur im Quelltext von Discourse
  gelesen, nie gegen ein echtes Forum abgeschickt; ebenso, dass das Nachfragen die Endung `.json` annimmt.
- Dass der Schlüssel, den das Forum verschlüsselt liefert, mit dem Verfahren «oaep» so entschlüsselt wird, wie Distill es tut (getestet
  gegen einen von OpenSSL gemachten Testwert, nicht gegen ein Forum).
- Die Form der Antwort auf «wer bin ich» (`session/current.json`) mit einem echten Schlüssel.
- Dass die Nummern der Mitteilungen mit der Zeit steigen. Die Leseposition hängt daran.
- Dass ein «lesen»-Schlüssel einen privaten Gesprächsbeitrag lesen darf, an dem du beteiligt bist.
- Dass deine Mitteilungen im Forum «neu» bleiben, nachdem Distill sie gelesen hat.
- Wie die Liste der Schlüssel im Forum bei dir heisst (Abschnitt 6) und wie das Forum die Anwendung «Klacks Distill (read-only)» auf
  der Bestätigungsseite zeigt.
- Wie viele Foren noch ein Discourse ohne Code-Verbinden betreiben: Neun von neun angefragten haben es.

## Quellen

Der Quelltext von Discourse (`discourse/discourse`, Stand `53487c36`) und der Eintrag zur Funktion «User API key device authorization
flow» (Änderung `5458a5f`, 2026-06-10), gelesen am **2026-12-02**; dazu anonyme Abfragen öffentlicher Seiten von neun Foren am
**2026-12-02** (Kopfzeilen der Seite zum Verbinden, `site/basic-info.json`, ein öffentlicher Beitrag, die Kurzadresse eines Beitrags).
Es wurde nichts mit einem Schlüssel abgeschickt und an kein Forum etwas gesendet, das etwas ändert.

- Die Wege und Regeln der Schnittstelle (`config/routes.rb`, `user_api_keys_controller.rb`, `device_auth/…`): die vier Anfragen zum
  Verbinden, Gültigkeit des Codes (zehn Minuten), Abfrage alle fünf Sekunden, Form des Codes.
- `user_api_key.rb`, `user_api_key_scope.rb`: der Schlüssel (32 Zeichen), das Recht «lesen», der Widerruf, dass die anderen
  Schlüssel desselben Programms bei einer neuen Bestätigung wegfallen, dass ungenutzte Schlüssel nach 180 Tagen erlöschen.
- `notifications_controller.rb`, `notification.rb`, `post_alerter.rb`: die Mitteilungsliste, die Arten, dass «gelesen» nur mit dem
  Zusatz `recent` verändert wird, und das Zusammenfassen mehrerer Antworten im selben Thema.
- `global_settings.yml`: 50 Anfragen pro Minute und 4000 pro Tag und Schlüssel.
