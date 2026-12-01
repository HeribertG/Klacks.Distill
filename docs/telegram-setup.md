# Telegram mit Distill verbinden: Schritt für Schritt

**Stand: gebaut und mit Test-Attrappen geprüft, aber noch nicht an einem echten Telegram-Konto ausprobiert.** Die Beschriftungen von
Distill unten stammen aus der Oberfläche, wie sie gebaut ist. Die Beschriftungen auf `my.telegram.org` (Abschnitt 2) hat noch
niemand an der echten Seite geprüft, und Telegram kann sie ändern. Die erste Verbindung mit einem echten Konto machen wir zusammen
und prüfen sie am Handy. Was bis dahin offen ist, steht im Abschnitt «Noch nicht an einem echten Konto bestätigt».

Das Verbinden ist freiwillig. Bevor du anfängst, lies im README den Abschnitt «Telegram verbinden (freiwillig)»: Er nennt das
Risiko zuerst. Die Technik dahinter steht in [`api.md`](api.md).

## 1. Was du vorher brauchst

- Die Telegram-App auf deinem Handy, angemeldet mit deinem Konto.
- Das Handy in der Hand. Der Anmeldecode kommt normalerweise als Nachricht in die Telegram-App (vom Dienstkonto «Telegram»), manchmal
  per SMS oder auf einem anderen Weg. Die Oberfläche sagt dir, welcher Weg es diesmal ist.
- Distill läuft und du bist angemeldet (siehe README, «Der erste Start»).
- Etwa zehn Minuten Zeit. Eine unfertige Anmeldung endet nach etwa zehn Minuten von selbst (Abschnitt 5).

## 2. Die zwei Zugangswerte bei Telegram holen (api_id und api_hash)

Distill braucht von dir zwei Werte, die Telegram dir auf `my.telegram.org` gibt: die **api_id** (eine Zahl) und den **api_hash** (eine
lange Folge aus Ziffern und Buchstaben). Sie gehören zu deiner Telefonnummer. Telegram verlangt, dass jede Anwendung ihren eigenen
Zugang hat (Klausel 2.1 der API-Bedingungen); Distill liefert darum keinen mit.

**Was Telegram dokumentiert und was nicht.** Telegrams Seite nennt nur diese vier Schritte: 1. mit einer offiziellen Telegram-App
registrieren, 2. auf `https://my.telegram.org` anmelden, 3. «API development tools» öffnen und das Formular ausfüllen, 4. api_id
und api_hash erhalten. **Welche Felder das Formular hat und wie sie heissen, steht dort nicht.** Die Feldnamen unten («App title»,
«Short name», «Platform», «Create application», «App api_id», «App api_hash») stammen aus der Anleitung in Distills Dialog. Sie sind
nicht an der echten Seite bestätigt. Sieht deine Seite anders aus, richte dich nach ihr, nicht nach diesem Text.

Die Schritte:

1. Öffne `https://my.telegram.org` im Browser. In Distills Dialog gibt es dafür den Knopf «my.telegram.org öffnen» (er öffnet einen
   neuen Tab).
2. Gib deine Telefonnummer mit Ländervorwahl ein, zum Beispiel `+41 79 …`, und bestätige.
3. Telegram schickt dir einen Code. Nach Telegrams Anmeldeseite kommt er über Telegram. Tipp ihn auf der Seite ein.
4. Klick auf «API development tools».
5. Fülle das Formular aus:
   - «App title»: ein Name, zum Beispiel `Mein Distill`. **Das Wort «Telegram» darf nicht im Titel stehen** (Klausel 2.3 der
     API-Bedingungen; sie macht nur eine Ausnahme, wenn «Unofficial» davor steht). Lass es ganz weg.
   - «Short name»: ein kurzer Name, zum Beispiel `meindistill`. Distill rät zu nur Buchstaben und Ziffern; ob Telegram weitere
     Regeln hat, steht auf Telegrams Seite nicht.
   - «Platform»: «Desktop». Die übrigen Felder kannst du leer lassen. (Beides nur nach Distills Dialog.)
6. Klick auf «Create application».
7. Telegram zeigt dir jetzt «App api_id» (eine Zahl) und «App api_hash» (Distill erwartet 32 Zeichen aus 0–9 und a–f; ob das
   Telegrams Format ist, steht auf Telegrams Seite nicht). **Lass diese Seite offen**, du brauchst beide Werte gleich.

**Pro Telefonnummer gibt es nur einen solchen Zugang.** Telegrams Seite sagt: «For the moment each number can only have one api_id
connected to it.» Hast du schon einmal einen angelegt, zeigt dir Telegram den bestehenden (so sagt es Distills Dialog); nimm diesen.

**Gib api_id und api_hash nie weiter und veröffentliche sie nirgends.** Das ist Distills Rat: Beide Werte gehören zu deiner
Telefonnummer, und es gibt keinen zweiten Zugang für sie. Telegram selbst nennt auf seiner Seite einen Fehler
`API_ID_PUBLISHED_FLOOD` für einen Zugang, der zu vielen bekannt ist, und zwar für den Beispiel-Zugang aus Telegrams Quellcode; was
bei einem eigenen, öffentlich gewordenen Zugang geschieht, steht dort nicht.

**Wenn das Formular dich abweist:** Dazu sagt Telegrams Seite nichts. Lies die Meldung auf der Seite, prüfe den Titel (ohne das Wort
«Telegram») und versuch es später noch einmal. Mehr kann ich dazu nicht belegen.

## 3. In Distill verbinden

Du siehst in der Oberfläche der Reihe nach diese Bildschirme. Seite «Einstellungen», Bereich «Konten», Plus-Symbol («Konto hinzufügen»), «Telegram»; der Dialog heisst
«Telegram verbinden».

1. **«So funktioniert es».** Hier steht, was Distill liest und was nicht, und das Risiko. Lies es. Hake «Ich habe das gelesen und
   verstanden.» an und klick auf «Weiter».
2. **«Deinen eigenen Zugang bei Telegram holen».** Das ist Abschnitt 2 dieser Anleitung. Klick auf «Weiter», wenn du api_id und
   api_hash vor dir hast.
3. **«Zugang eintragen».** Trag ein:
   - «api_id»: die Zahl bei «App api_id».
   - «api_hash»: die Zeichenfolge bei «App api_hash» (32 Zeichen). Das Feld ist ein gewöhnliches Textfeld, damit dein Browser den
     Wert nicht als Passwort speichern will.
   - «Name in Distill (freiwillig)»: so heisst das Konto in der Liste. Leer lassen heisst «Telegram».

   Der Browser schickt diese Werte nur an dein Distill. Distill speichert den api_hash verschlüsselt und die api_id als Zahl und
   zeigt beide nie wieder an.
4. **«Deine Telefonnummer».** Gib im Feld «Telefonnummer mit Ländervorwahl» deine Nummer international ein, zum Beispiel
   `+41 79 …`. Ein `+` oder `00` am Anfang, Leerzeichen und Bindestriche sind erlaubt. Klick auf «Code anfordern».
   - Jetzt nimmt Distill Kontakt mit Telegram auf: Es schickt deine Telefonnummer, api_id und api_hash an Telegram, damit Telegram
     dir einen Code schickt. (Die Anfrage dafür nimmt genau diese drei Werte; siehe [`telegram-library-facts.md`](telegram-library-facts.md).)
   - Distill speichert die Telefonnummer nicht. Gespeichert werden nur ihre letzten zwei Ziffern, im Kontonamen-Feld der Liste (zum
     Beispiel `Anna (…42)`).
5. **«Code eingeben».** Der Code kommt in deine Telegram-App, als Nachricht von «Telegram», oder diesmal per SMS oder auf einem
   anderen Weg: Die Oberfläche sagt es. Tipp ihn in das Feld «Code» und klick auf «Anmelden».
   - **Tipp den Code nur hier ein.** Schick ihn niemandem und in keinen Chat, auch nicht an dich selbst: Telegram macht einen
     weitergeleiteten Code sofort ungültig (so steht es auf Telegrams Seite zur Anmeldung).
   - Der Code geht an dein Distill, das ihn einmal an Telegram weitergibt. Distill speichert ihn nicht und schreibt ihn in kein
     Protokoll. Das Feld wird beim Senden geleert.
   - Kommt kein Code, kannst du einen neuen anfordern: «Neuen Code schicken». Der Knopf zeigt, wie lange du noch warten musst.
6. **«Dein Telegram-Passwort».** Diesen Bildschirm siehst du nur, wenn du in Telegram eine zweistufige Bestätigung eingerichtet hast.
   Gib im Feld «Passwort der zweistufigen Bestätigung» dein Passwort ein und klick auf «Anmelden». Es geht an dein Distill, das es
   mit Telegram prüft. Distill speichert es nicht, und das Feld wird beim Senden geleert.
7. **«Verbunden».** Das Konto steht jetzt in der Liste. Klick auf «Fertig».

Beim Verbinden macht Distill aus höchstens 50 Nachrichten der 7 Tage davor Notizen; ältere Nachrichten werden nie zu Notizen. Alles,
was ab dem Verbinden neu ankommt, liest Distill laufend (Abschnitt 8).

## 4. Was du auf deinem Handy siehst

- Telegram kann dir melden, dass sich ein neues Gerät angemeldet hat, und dich fragen, ob du es warst. Auf Telegrams Seite steht,
  dass solche Sitzungen dann zur Bestätigung angezeigt werden sollen und sich nach einer Frist von selbst bestätigen, wenn du nichts
  tust. Bestätige es, wenn Telegram fragt.
- In Telegram sollte unter «Einstellungen › Geräte» ein neuer Eintrag **`Klacks Distill (read-only)`** stehen. (Die Telegram-FAQ
  nennt den Weg auf Englisch «Settings > Devices (or Privacy & Security > Active Sessions)»; wie er in deiner App heisst, hängt von
  der App und der Sprache ab.) Dass der Eintrag so heisst und erscheint, ist noch nicht an einem echten Konto geprüft.

## 5. Die Grenzen einer Anmeldung, in einfachen Worten

- **Neuer Code:** Du kannst einen neuen Code anfordern, aber erst nach der Wartezeit, die der Knopf anzeigt (heute 60 Sekunden nach
  dem letzten Code). Drück nicht ständig.
- **Zwei Anmeldungen gleichzeitig:** Es können höchstens zwei Telegram-Anmeldungen zugleich warten (auch in einem zweiten Fenster).
  Bei einer dritten sagt Distill, dass schon zwei warten.
- **Zeit:** Eine unfertige Anmeldung endet nach etwa zehn Minuten von selbst; der Dialog nennt die Uhrzeit. Distill wartet dann nicht
  mehr, und du fängst neu an. Auch ein Neustart von Distill beendet wartende Anmeldungen.
- **Falsche Eingaben:** Der dritte falsche Code und das dritte falsche Passwort beenden die Anmeldung. Du beginnst dann neu.
- **«Telegram bremst gerade»:** Bittet Telegram dich zu warten (eine «Flood-Wartezeit»), startet Distill keine neue Anmeldung, bis die
  Wartezeit um ist, und sagt dir die Zeit. **Versuch es nicht immer wieder.** Ist die Wartezeit länger als eine Stunde, sagt Distill
  «Versuch es später noch einmal, am besten morgen».
- **Nummer ohne Konto:** Hat die Nummer kein Telegram-Konto, legt Distill keines an.
- **Anmeldung per E-Mail:** Verlangt Telegram für diese Nummer zuerst eine Bestätigung per E-Mail, kann Distill sich damit nicht
  anmelden. Distill richtet sie nicht ein.
- **Schon verbunden:** Gibt es das Telegram-Konto in Distill schon, beendet Distill die neue Anmeldung wieder und legt nichts an.

## 6. Wenn etwas nicht klappt, und wohin du schaust

- **Seite «Einstellungen», Bereich «Konten»:** Beim Konto steht der Zustand («in Ordnung», «Neu anmelden nötig …»), und bei einem Fehler des letzten Abrufs
  ein Satz dazu. Mit dem Verbindungs-Symbol (Hinweis «Verbindung von … prüfen») prüft Distill die gespeicherte Anmeldung mit einer Anfrage nach deinem eigenen Benutzer (bis
  zu 30 Sekunden).
- **Telegram-App, «Einstellungen › Geräte»:** Dort siehst du, welche Anmeldungen von Distill bei Telegram noch bestehen.
- **Der Rat von Telegrams Seite:** Wurde dein Konto nach einer Nutzung der Schnittstelle gesperrt, obwohl du die Bedingungen nicht
  verletzt hast, nennt Telegram die Adresse `recover@telegram.org` (mit einer Erklärung, wofür du die Schnittstelle nutzt; die
  E-Mails prüft laut Telegram ein Mensch).

**Eine Anmeldung, die bei Telegram stehen geblieben sein kann.** Distill beendet eine Anmeldung, die es nicht behält, bei Telegram,
so gut es geht. Das ist nicht immer möglich (Distill stürzt ab, Telegram antwortet nicht in der Zeit, Telegram bremst). Dann kann ein
Eintrag in der Geräteliste stehen bleiben. Distill sagt es dir in diesen Fällen:

- Beim Verbinden oder Erneuern sagt Distill, es habe nicht sicherstellen können, dass Telegram die Anmeldung beendet hat.
- Beim Erneuern: Distill konnte seine alte Anmeldung nicht selbst beenden (oder es gab sie dort schon nicht mehr).
- Beim Entfernen eines Kontos: Distill konnte nicht bestätigen, dass seine Anmeldung bei Telegram beendet ist.

In zwei Fällen sagt Distill es dir **nicht**: bei einem Absturz mitten in der Anmeldung und bei einem Beenden von Distill, während ein
Schritt noch läuft. Der Rat für alle ist derselbe, mit einer Unterscheidung nach dem Fall:

- **Eine neue oder gescheiterte Anmeldung ist fehlgeschlagen:** Beende in Telegram unter «Einstellungen › Geräte» den **neuesten**
  Eintrag `Klacks Distill (read-only)`. **Einen älteren Eintrag, den ein funktionierendes Distill-Konto benutzt, lass stehen.**
- **Du hast ein Konto erneuert und Distill meldet, es habe die alte Anmeldung nicht beenden können:** Beende den **älteren** Eintrag;
  der neuere ist die jetzige Anmeldung (so sagt es Distills Dialog).
- **Du hast ein Konto entfernt und Distill konnte es nicht bestätigen:** Beende den Eintrag `Klacks Distill (read-only)` selbst.

Welcher Eintrag der neueste ist, erkennst du an den Zeitangaben, die Telegram zu jedem Eintrag anzeigen sollte (das ist nicht
geprüft). Bist du unsicher, geh so vor: Beende einen Eintrag, klick dann in Distill beim Konto auf das Verbindungs-Symbol (Hinweis «Verbindung von … prüfen»). Antwortet
Distill, dass eine neue Anmeldung nötig ist, hast du den benutzten beendet; melde das Konto mit dem Anmelde-Symbol (Hinweis «… neu bei Telegram anmelden») neu an.

## 7. Neu anmelden, prüfen, entfernen

- **Neu anmelden** (das Anmelde-Symbol beim Konto) brauchst du, wenn beim Konto «Neu anmelden nötig» steht. Das passiert, wenn Telegram die Anmeldung nicht mehr
  annimmt (zum Beispiel weil du sie in Telegram beendet hast) oder Distill sie nicht mehr lesen kann. Klick in den Einstellungen, Bereich «Konten», beim Konto auf
  das Anmelde-Symbol (Hinweis «… neu bei Telegram anmelden»). Distill nimmt dafür den gespeicherten Zugang (api_id und api_hash); du gibst nur die Telefonnummer, den Code und,
  wenn nötig, das Passwort ein. Es muss dasselbe Telegram-Konto sein: ein anderes lehnt Distill ab und ändert nichts. Notizen und
  Lesestand bleiben erhalten. Danach beendet Distill seine alte Anmeldung bei Telegram einmal und sagt dir, ob das geklappt hat
  (Abschnitt 6).
  Hast du deinen Zugang auf `my.telegram.org` neu angelegt, hilft das Anmelde-Symbol nicht: Entferne das Konto und füge es neu hinzu.
  Beachte, dass das Entfernen auch alle Notizen dieses Kontos löscht.
- **Verbindung prüfen:** Das Verbindungs-Symbol (Hinweis «Verbindung von … prüfen») beim Konto macht eine Anfrage nach deinem eigenen Benutzer. «Verbunden. Telegram
  nimmt die Anmeldung von Distill an.» heisst, die gespeicherte Anmeldung gilt. Bittet Telegram um Wartezeit, sagt es der Test;
  solange die Wartezeit läuft, schickt Distill keine Anfrage.
- **Entfernen:** Das Papierkorb-Symbol beim Konto (Hinweis «… aus Distill entfernen») entfernt das Konto in Distill, mit allen Notizen, aufgegebenen und wartenden Nachrichten und dem
  Lesestand. Das lässt sich nicht rückgängig machen. Distill bittet Telegram dabei **einmal** (höchstens 5 Sekunden), seine eigene
  Anmeldung zu beenden. Das ist die einzige Anfrage, mit der Distill bei Telegram etwas ändert. Entfernt wird das Konto in jedem Fall.
  Konnte Distill nicht bestätigen, dass Telegram die Anmeldung beendet hat, sagt es dir die Seite; beende dann den Eintrag
  `Klacks Distill (read-only)` selbst (Abschnitt 6). An deinen Chats ändert sich nichts. Dein Zugang (api_id und api_hash) bleibt bei
  Telegram bestehen.

## 8. Was Distill von Telegram liest, und was nie

**Es liest:**

- **Private Chats**: jede neue Nachricht an dich.
- **In Gruppen** nur das, was Telegrams eigene Suche nach Erwähnungen von dir findet: Erwähnungen von dir und, soweit diese Suche sie
  liefert, Antworten auf deine Nachrichten. Allgemeines Gruppengeplauder liest Distill nicht.
- **Nachrichten von Bots**, wenn sie an dich gehen. Du kannst das für das Konto ausschalten (Modus-Symbol beim Konto, Hinweis «Modus von … ändern», «Auch Nachrichten von
  Bots und Apps lesen»).
- Nur, was **nach dem Verbinden** ankommt, dazu beim Verbinden **höchstens 50 Nachrichten aus den 7 Tagen davor**. Älteres wird nie
  zu einer Notiz. Pro Abruf liest Distill höchstens 50 neue Nachrichten und höchstens 120 Sekunden lang pro Konto; der Rest folgt
  beim nächsten Abruf.
- Stummgeschaltete Chats zählen wie alle anderen; Distill schaut die Stummschaltung nicht an.

**Es liest nie:** Kanäle, archivierte Chats, geheime Chats (Telegram stellt sie nur dem Gerät zu, auf dem sie begonnen wurden), deine
«Gespeicherten Nachrichten», dein eigenes Geschriebenes, Dienstnachrichten und Nachrichten des Telegram-Dienstkontos.

**Es tut nie:** Es sendet keine Nachricht, markiert nichts als gelesen und stellt keine Anfrage, die deinen Online-Status setzt. Die
einzige Anfrage, mit der Distill bei Telegram etwas ändert, ist das Beenden seiner eigenen Anmeldung (beim Entfernen oder
Erneuern, und wenn es eine Anmeldung abbricht, die es nicht behält). Jede Anfrage von Distill steht auf einer festen Erlaubnisliste.
Ob das alles ist, was bei Telegram ankommt, ist im Abschnitt «Noch nicht an einem echten Konto bestätigt» beschrieben.

**Ohne KI (Standard).** Ein Telegram-Konto beginnt im Modus «nur melden, ohne KI». Dann geht keine Telegram-Nachricht an eine KI. Eine
Notiz ist ein fester Satz von Distill, zum Beispiel «Anna hat dir direkt geschrieben.»; in einer Gruppe sagt der Satz, wer dich in
welchem Chat erwähnt hat oder wer dir in welchem Chat auf eine Nachricht geantwortet hat. Jede solche Telegram-Notiz hat die
Wichtigkeit 4.

**Mit KI (nur auf deinen Entscheid, pro Konto).** Du kannst ein Telegram-Konto selbst auf «mit KI» stellen (Seite «Einstellungen»,
Bereich «Konten», Modus-Symbol beim Konto). Danach fasst die KI, die du gewählt hast, **neue** Nachrichten dieses Kontos zu Notizen
zusammen, wie bei Slack: Distill schickt ihr den Text der Nachricht (höchstens 4000 Zeichen) und den Namen des Absenders und, für
ein besseres Verständnis, bei einer Direktnachricht die 5 Nachrichten davor im selben Chat (auch deine eigenen) oder bei einer
Antwort in einer Gruppe die Nachricht, auf die geantwortet wurde. Nie gesendet werden Weiterleitungs- und Autorendaten, Links,
Dateinamen, Umfrage-, Kontakt- und Ortstexte und Dienstmeldungen. Der Text geht ungeschwärzt an die KI (die Schwärzung des
Assistenten gilt nicht für die Verarbeitung der Notizen). Telegram verbietet in seinen API-Bedingungen (Abschnitt 1.5 und
«Content Licensing and AI Scraping»), Telegram-Daten zu nutzen, um KI zu trainieren oder einzusetzen; diese Bedingungen ändert die
Einstellung nicht, die Verantwortung trägst du. Ausschalten (zurück auf «nur melden») stoppt neue Sendungen, Gesendetes lässt sich
nicht zurücknehmen. Nachrichten, die Distill schon vor dem Einschalten aufgenommen hat, bleiben für die KI gesperrt und werden nie
gesendet; nur neue Nachrichten werden zusammengefasst. Eine Nachricht, die noch auf ihre Zusammenfassung wartet, liest Distill dafür
einmal neu aus Telegram (über die Chatliste und den Nachrichtenverlauf, höchstens 8 Anfragen).

**Die Vorschau.** Ist «Vorschau speichern» an (am Anfang ist sie es), zeigt die Notiz zusätzlich höchstens 280 Zeichen vom Anfang der
Nachricht, unverändert, und Distill **speichert diesen Text in seiner Datenbank auf deinem Rechner**. Bei einer Nachricht ohne Text
(Foto, Datei, Sprachnachricht …) steht eine Bezeichnung dafür. Keine KI sieht den Text, solange das Konto auf «nur melden» steht. Ausschalten: Seite «Einstellungen», Bereich «Konten», beim Konto
das Modus-Symbol (Hinweis «Modus von … ändern»), «Vorschau speichern» abwählen. Das gilt für neue Notizen. Distill löscht heute keine Notiz von selbst; alle
Notizen eines Kontos verschwinden, wenn du das Konto entfernst. Eine Nachricht, die du in Telegram später änderst oder löschst,
behält in Distill ihre erste Notiz.

**Was Distill speichert:** pro Nachricht eine Notiz und einen Verweis (Absendername, höchstens 80 Zeichen, Chatname, Zeit, Art der
Nachricht, die Telegram-Kennung des Absenders und die Kennung der Nachricht). Pro Chat merkt es sich nur, bis wohin es gelesen hat.
Nie gespeichert werden: der Nachrichtentext über die Vorschau hinaus (mit KI nur die Notiz, die die KI daraus macht), Medien, Dateinamen, Weiterleitungs- und Autorendaten,
Links, die Telefonnummer, der Anmeldecode, das Passwort der zweistufigen Bestätigung und Telegrams Fehlertexte. Die Anmeldung selbst
(Sitzung und api_hash) liegt verschlüsselt in der Datenbank von Distill.

**Grenzen, die dir auffallen können:**

- Distill erreicht deine angehefteten Chats und deine **500 neuesten Chats** (Kanäle zählen dabei mit). Ein Chat weiter unten kommt
  dran, sobald er neue Nachrichten hat, kann aber spät kommen.
- Sammeln sich in einer Gruppe **sehr viele Erwähnungen** an (mehr als 500 über dem Lesestand), gibt Distill die ältesten davon auf.
- **Eine Antwort direkt auf die erste Nachricht eines Forum-Themas** erkennt Distill nicht als Antwort.
- Ob eine Gruppennachricht als «Erwähnung» oder «Antwort» gilt, entscheidet Distill nur an der Art der Markierung und an der
  Antwort-Angabe, nie am Text: Wer dich mit `@Benutzername` erwähnt und zugleich auf eine Nachricht antwortet, erscheint als
  «Antwort».
- Verlässt du eine Gruppe, bevor Distill sie wieder liest, fehlen dort neue Erwähnungen und Antworten.
- Ein sehr aktiver Chat wird nur Stück für Stück aufgeholt (höchstens 50 Notizen pro Abruf insgesamt).
- Es gibt einen «Im Original öffnen»-Link nur für Nachrichten in Supergruppen; in privaten Chats und einfachen Gruppen gibt es keinen.
- Kann Distill deine Chatliste in einem Abruf nicht bis zum Ende lesen, steht beim Konto eine Warnung. Distill behält, was es
  gelesen hat, und der nächste Abruf versucht es wieder; Chats weiter unten in der Liste können später kommen.
- Läuft Distill lange nicht, kann Telegram die Anmeldung von selbst ablaufen lassen; dann steht «Neu anmelden nötig».

## 9. Noch nicht an einem echten Konto bestätigt

Distill geht bei diesen Punkten von einer Annahme aus; keine davon ist eine Tatsache. Sie werden beim ersten gemeinsamen Lauf
geprüft, am Handy und mit einem zweiten Telegram-Konto.

- **Online-Anzeige:** Ob Telegram dich als online zeigt, während Distill verbunden ist. Distill stellt keine Anfrage, die den Status
  ausdrücklich setzt, und schaltet Updates auf der Verbindung ab; ob das den Status trotzdem unberührt lässt, auch nach einem
  Wechsel zu einem anderen Telegram-Rechenzentrum, ist nicht geprüft. Ebenso ist nicht geprüft, ob die Absender den Lesestatus
  ihrer Nachrichten unverändert sehen und ob dein Handy seine Benachrichtigungen wie gewohnt zeigt. Der Entwurf sieht vor, das
  im ersten Lauf mit einem zweiten Konto zu prüfen.
- **Antworten auf deine Nachrichten in Gruppen:** Ob Telegrams Suche nach Erwähnungen auch eine Antwort findet, die dich nicht
  erwähnt. Findet sie sie nicht, gibt es für solche Antworten keine Notiz.
- **Das Blättern:** Ob Telegram die Nachrichtenverläufe, die Erwähnungssuche und die Chatliste so zurückgibt, wie Distill es
  erwartet. Das betrifft vor allem, ob wirklich nichts übersprungen wird.
- **Die Zeit:** Ob die bis zu 46 Anfragen pro Abruf samt Telegrams Antwortzeiten in die 120 Sekunden passen, und ob die Bibliothek
  eine hängende Verbindung selbst beendet.
- **Die gespeicherte Anmeldung:** Ob die Bibliothek eine von Telegram erneuerte Anmeldung zuverlässig an Distill zurückgibt.
- **Das Gerät:** Dass der Eintrag `Klacks Distill (read-only)` nach dem Entfernen und nach dem Erneuern wirklich aus der Geräteliste
  verschwindet.
- **Der Link:** Dass `https://t.me/c/<Supergruppe>/<Nachricht>` in einem echten Telegram-Programm die Nachricht öffnet.
- **Einmalige Wege:** Ob Telegram auf «neuen Code» je mit einer fertigen Anmeldung antwortet (Distill beendet dann die Anmeldung), und
  ob Distills gemeinsame Sperre für Wartezeiten bei der Anmeldung (sie gilt für alle Anmeldungen zugleich) so richtig gewählt ist.
- **Bedingungen von Telegram (Klausel 1.4 der API-Bedingungen):** Sie verbietet unter anderem, dass Programme verhindern, dass der
  Online-Status «correctly» angezeigt wird, oder die Lesestatus von Nachrichten verändern («tampering with the 'read' statuses of
  messages»). Distill ändert beides nicht. Ob Telegram eine Meldung über eine Nachricht ohne Lesen trotzdem beanstandet, ist
  offen; eine Aussage von Telegram dazu habe ich nicht gefunden.

**Der erste Lauf mit einem echten Konto wird zusammen gemacht und am Handy geprüft.** Bis dahin gilt diese Anleitung als Entwurf.

## Quellen

Alle Seiten am **2026-11-28** gelesen. Wo steht «nicht lesbar», konnte die Seite nicht gelesen werden, und es wird nichts aus dem
Gedächtnis behauptet. Ein Teil der Seiten wurde mit einem Lesewerkzeug abgerufen, das Auszüge liefert; Zitate sind darum kurz, und
was nicht als Zitat steht, ist sinngemäss.

- `https://core.telegram.org/api/obtaining_api_id`: die vier Schritte (offizielle App, `my.telegram.org`, «API development tools»,
  api_id und api_hash); «For the moment each number can only have one api_id connected to it.»; «all accounts that log in using
  unofficial Telegram API clients are automatically put under observation»; die Drohung mit einem dauerhaften Bann bei Missbrauch der
  Schnittstelle (genannt werden Fluten, Spam und gefälschte Zähler; sinngemäss); die Adresse `recover@telegram.org` für ein Konto, das
  trotz Einhaltung der Bedingungen gesperrt wurde; `API_ID_PUBLISHED_FLOOD` beim Beispiel-Zugang. **Die Felder des Formulars und
  Regeln für Titel und Kurznamen sind dort nicht aufgeführt.** (Die Regel zum Titel steht in den API-Bedingungen, Klausel 2.3.)
- `https://core.telegram.org/api/terms` (API-Bedingungen): Einleitung («all third-party client apps must comply with the following
  Terms of Service»); Klausel 1.4 («preventing last seen and online statuses from being displayed correctly», «tampering with the
  'read' statuses of messages»); Klausel 1.5 («you are prohibited from using, accessing or aggregating data obtained from the Telegram
  platform to train, fine-tune or otherwise engage in the development, enhancement or deployment of artificial intelligence, machine
  learning models and similar technologies»); Klausel 2.1 («You must obtain your own api_id for your application.»); Klausel 2.3 («the
  title of your app must not include the word "Telegram"», Ausnahme mit «Unofficial» davor); Klauseln 4.1 und 4.2 (Mitteilung an das
  verantwortliche Konto, danach kann Telegram den Zugang zur API einstellen; **das betrifft den Zugang des Entwicklers, die
  Bedingungen enthalten keine Regel zur Einschränkung von Nutzerkonten**).
- `https://core.telegram.org/api/auth`: Code als Dienstnachricht an die anderen angemeldeten Sitzungen oder per SMS; «Telegram's
  servers will automatically invalidate login codes if they are sent by the user to another Telegram chat»; Fehler bei aktivierter
  zweistufiger Bestätigung; andere Sitzungen erhalten bei einer Anmeldung eine Meldung, und eine nicht bestätigte Sitzung wird nach
  einer Frist automatisch bestätigt. Die Seite beschreibt keine Geräteliste in der App.
- `https://telegram.org/faq`: «Go to Settings > Devices (or Privacy & Security > Active Sessions) and terminate your Telegram session
  on the old device.»; Anmeldecodes können statt per SMS «via Telegram» kommen; die zweistufige Bestätigung. «Einstellungen › Geräte»
  ist Distills deutsche Schreibweise dieses Wegs.
- `https://my.telegram.org/`: die Anmeldeseite fragt nach der Telefonnummer in internationaler Form und einem Code, der über
  Telegram kommt (nur als Zusammenfassung gelesen). Das Formular hinter der Anmeldung ist nicht lesbar.
- Distill selbst: [`api.md`](api.md) (der Vertrag), die Texte der Oberfläche (`Klacks.Distill.Ui`, Schlüssel `telegram-sign-in.`,
  `mailboxes.`, `processing-mode.`) und [`telegram-library-facts.md`](telegram-library-facts.md) (die Anfragen der Bibliothek).
- **Nicht lesbar oder nicht gefunden:** Telegrams eigene Beschreibung der Geräteliste mit der Anzeige der Zeitpunkte je Eintrag; ob
  die Anmeldeseite von `my.telegram.org` den Code in die App oder per SMS schickt (die Aussage «nicht per SMS» steht nirgends, wo ich
  gelesen habe, und kommt darum hier nicht vor).
