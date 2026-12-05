# Benachrichtigungen über Telegram einrichten: Schritt für Schritt

**Stand: gebaut und mit Test-Attrappen geprüft, aber noch nicht mit einem echten Bot ausprobiert.** Die Beschriftungen von Distill
unten stammen aus der Oberfläche, wie sie gebaut ist. Wie BotFather antwortet und wie die Schritte in Telegram aussehen, hat noch
niemand an der echten App geprüft, und Telegram kann das ändern. Den ersten Lauf mit einem echten Bot machen wir zusammen am Handy.

Das Einrichten ist freiwillig. Ohne Telegram zeigt dir die Glocke oben in Distill dasselbe, nur eben nicht auf dem Handy. Die
Technik dahinter steht in [`api.md`](api.md), Abschnitt «Owner notifications».

**Der Grundsatz zuerst: Über deine Konten sendet Distill nie etwas. Der einzige Sendeweg ist dieser eigene Benachrichtigungskanal an
dich.** Distill schreibt weder in deinem Postfach noch in Slack noch in deinem Telegram-Konto, noch bei Mastodon oder Hacker News.
Es schickt nur über einen Bot, den du selbst anlegst, eine kurze Nachricht an dich.

## 1. Was du vorher brauchst

- Die Telegram-App auf deinem Handy, angemeldet mit deinem Konto.
- Das Handy in der Hand.
- Distill läuft und du bist angemeldet (siehe README, «Der erste Start»).
- Etwa fünf Minuten Zeit. Ein Verbindungscode gilt zehn Minuten.

## 2. Den Bot bei BotFather anlegen

BotFather ist Telegrams eigener Bot für das Anlegen von Bots. Du brauchst einen eigenen Bot nur für Distill, den sonst niemand
benutzt.

1. Suche in Telegram nach `@BotFather` (das blaue Häkchen zeigt den echten) und öffne den Chat.
2. Schick `/newbot`.
3. BotFather fragt nach einem Namen (er darf frei sein, zum Beispiel `Mein Distill`) und dann nach einem Benutzernamen. Der
   Benutzername muss auf `bot` enden, zum Beispiel `mein_distill_bot`, und noch frei sein.
4. BotFather schickt dir eine Nachricht mit dem **Token**, einer Zeichenfolge in der Form `123456789:AAExampleTokenOnlyAPlaceholder`
   (Ziffern, ein Doppelpunkt, dann Buchstaben, Ziffern, `_` und `-`). Das ist der Schlüssel zu deinem Bot.

**Gib den Token nie weiter, poste ihn nirgends und schick ihn auch nicht an einen KI-Assistenten.** Wer ihn hat, kann in deinem Namen
über deinen Bot schreiben. Distill speichert ihn verschlüsselt und zeigt ihn nie wieder an. Ist er trotzdem bekannt geworden, kannst
du ihn bei BotFather widerrufen (siehe Abschnitt 7).

## 3. Den Token in Distill eintragen

1. Öffne in Distill die **Einstellungen** (unten links) und gehe zur Kachel **Benachrichtigungen**. (Die Glocke oben hat unten im
   Fenster einen Link «Einstellungen für Benachrichtigungen», der direkt dorthin führt.)
2. Füge den Token in das Feld **Bot-Token** ein und klicke auf **Token speichern**.
3. Distill fragt Telegram, wem der Token gehört, und zeigt danach «Ein Bot-Token ist gespeichert (Bot @mein_distill_bot)». Lehnt
   Telegram den Token ab, steht «Dieser Token wurde nicht akzeptiert. Kopiere ihn genau aus BotFather.» Erreicht Distill Telegram
   nicht, steht «Telegram oder der Bot ist nicht erreichbar.»; dann warte kurz und versuche es noch einmal.

Die Kachel hat keinen Speichern-Knopf: Der Schalter und die Adresse speichern sich bei jeder Änderung sofort. Nur den
Token speicherst du mit dem Knopf, weil Distill ihn erst prüfen muss.

**Ein neuer Token trennt die Verbindung zu deinem Chat.** Hast du schon verbunden und speicherst einen anderen Token, musst du danach
neu verbinden (Abschnitt 4).

## 4. Mit deinem Chat verbinden

Damit der Bot dir schreiben darf, musst du ihm einmal zuerst schreiben. Distill stellt sicher, dass es wirklich dein Chat ist.

1. Klicke in der Kachel auf **Mit Telegram verbinden**. Distill zeigt einen Link `https://t.me/<dein_bot>?start=…` mit einem
   Einmal-Code, der etwa zehn Minuten gilt.
2. Klicke auf **In Telegram öffnen** (oder öffne den Link auf dem Handy). Telegram öffnet den Chat mit deinem Bot.
3. Tippe in Telegram auf **Start**. Damit schickst du dem Bot den Code.
4. Zurück in Distill zeigt die Kachel «Nachricht erhalten um 14:05 aus dem Chat …1234. Ist das dein Chat?» (Uhrzeit und letzte vier
   Ziffern sind Beispiele). **Prüfe die Uhrzeit.** Hast du nicht genau dann auf Start getippt, klicke auf **Abbrechen** und verbinde
   neu: Dann hat jemand anderes dem Bot geschrieben.
5. Stimmt es, klicke auf **Ja, das ist mein Chat**. Danach steht «Verbunden mit dem Chat …1234 seit …». Distill zeigt von deinem Chat
   immer nur die letzten vier Ziffern.

Wartet Distill länger als zehn Minuten, steht «Der Code ist abgelaufen. Verbinde neu.» Dann klickst du wieder auf **Mit Telegram
verbinden**. Mit **Verbindung trennen** löst du den Chat wieder, den Bot behältst du.

## 5. Einschalten und testen

1. Schalte **Über Telegram benachrichtigen** ein. Solange der Schalter aus ist, geht nichts raus («Bereit, aber ausgeschaltet»).
2. Die Benachrichtigungen kommen in der Sprache deines Profils (Deutsch, English, Français, Italiano). Wechselst du sie im Profil,
   folgen die Benachrichtigungen; eine eigene Auswahl dafür gibt es nicht.
3. Optional trägst du bei **Adresse von Distill für den Link** eine Adresse ein, zum Beispiel `https://distill.example` (ohne Pfad und
   ohne Zugangsdaten). Die Nachricht enthält dann einen Link auf diese Adresse. Leer lassen heisst: kein Link, nur der Satz «Details
   findest du in Distill.»
4. Klicke auf **Testnachricht senden**. Sie kommt auch in der Ruhezeit und ausserhalb der Zwei-Stunden-Grenze, höchstens einmal pro
   Minute. Kommt sie an, ist alles in Ordnung. Antwortet Distill «Die Testnachricht wurde abgeschickt, ob sie angekommen ist, ist
   unklar», schau in Telegram nach.

**Der Link funktioniert nur dort, wo du Distill erreichen kannst.** Distill lauscht nur auf `127.0.0.1`, also auf diesem Computer.
Vom Handy aus öffnet sich der Link nur, wenn du Distill selbst von dort erreichbar gemacht hast (zum Beispiel über einen Reverse-Proxy,
den du selbst betreibst). Sonst lass die Adresse leer oder nimm sie zum Öffnen am Computer.

## 6. Was gesendet wird und was nie

Distill meldet vier dringende Lagen:

| Lage | Wann |
|---|---|
| Notizen mit Frist heute oder morgen | sofort, sobald es eine offene Notiz gibt |
| Konten, die eine neue Anmeldung brauchen | sofort |
| Das KI-Tagesbudget ist aufgebraucht | sofort (ein Budget von 0 ist kein Ereignis: dann hast du die KI selbst ausgeschaltet) |
| Abrufe, die seit Stunden scheitern | erst nach der **Drei-Stunden-Regel**: ein Abruf muss mindestens 3 Stunden scheitern (ist dein Abrufintervall länger als 90 Minuten: mindestens doppelt so lange wie das Intervall), sonst bleibt es still. Kurze Ausfälle und Ratenbegrenzungen erledigen sich von selbst. |

**Die Nachricht enthält nur Zahlen.** Zum Beispiel «Notizen mit Frist heute oder morgen: 2». Nie ein Name, ein Absender, ein Betreff,
ein Konto oder ein Notiztext, und nie etwas aus deinen Mails oder Chats. Dazu kommt, wenn du eine Adresse gesetzt hast, der Link auf
Distill. Eine Linkvorschau schaltet Distill ab.

**Wann Nachrichten kommen:**

- **Ruhezeit 22 bis 7 Uhr** (Zeitzone der Installation, `Distill:TimeZoneId`): nachts kommt nichts. Was nachts anfällt, kommt als
  **eine gesammelte Nachricht um 7 Uhr**.
- **Höchstens eine Nachricht alle zwei Stunden.** Fällt zwischen zwei Nachrichten etwas Neues an, wartet es bis zum Ende der zwei
  Stunden und kommt dann gebündelt.
- **Jede Meldung kommt nur einmal, solange sie besteht.** Ist die Lage erledigt und tritt später neu auf (zum Beispiel die
  Anmeldung geht nächste Woche wieder verloren), meldet Distill sie erneut.
- Kann eine Nachricht nicht zugestellt werden (kein Netz, Telegram überlastet), versucht Distill es nach etwa zehn Minuten wieder.
  Bei unklarem Ausgang (die Nachricht ist vielleicht angekommen) schickt Distill sie **nicht noch einmal**: Eine doppelte Nachricht
  ist schlimmer als eine verpasste. Die Glocke zeigt die Lage trotzdem.

**Die Glocke oben** zeigt dieselben Lagen immer, auch ohne Telegram, mit Zahl und Link zur passenden Seite. Sie ist rot, wenn der
Kanal ein Problem hat (Abschnitt 7), sonst farbig mit einer Zahl, wenn etwas offen ist.

**Was Distill nie tut:** Es schreibt nichts über deine Konten (Postfach, Slack, dein Telegram-Konto, Mastodon, Hacker News,
WhatsApp, Signal). Es schickt nichts an Dritte. Es fragt den Bot nur beim Verbinden nach neuen Nachrichten, um den Einmal-Code zu
lesen, danach nie wieder.

**Das Telegram-Konto, mit dem Distill deine Telegram-Nachrichten liest, ist etwas anderes.** Es hat mit dem Bot nichts zu tun: Du
kannst Benachrichtigungen ohne dieses Konto einrichten und umgekehrt, und der Bot liest keine deiner Nachrichten.

## 7. Wenn etwas nicht mehr geht

Wenn Telegram den Bot oder den Chat ablehnt, hört Distill sofort mit dem Senden auf (keine Wiederholungen, kein Nachfragen alle paar
Minuten) und färbt die Glocke **rot**. In der Kachel steht der Grund:

- **«Telegram hat den Bot-Token abgelehnt.»** Du hast den Token bei BotFather widerrufen oder den Bot gelöscht. Lege bei BotFather
  bei Bedarf einen neuen Token an, speichere ihn in Distill (Abschnitt 3) und verbinde danach neu (Abschnitt 4), weil ein neuer Token
  die Verbindung zum Chat trennt.
- **«Telegram erreicht deinen Chat nicht (Bot gesperrt oder Chat nicht gestartet).»** Du hast den Bot in Telegram blockiert, den Chat
  gelöscht oder nie auf Start getippt. Hebe die Sperre auf, falls nötig, und **verbinde neu** (Abschnitt 4). Der Token bleibt.

Distill sendet erst wieder, wenn du den Fehler behoben hast (neuer Token gespeichert oder neu verbunden). Mit **Testnachricht senden** prüfst du es danach sofort.

## 8. Entfernen

Mit dem Symbol **Bot entfernen** in der Kachel löschst du den gespeicherten Token und den verbundenen Chat. Willst du den Bot ganz
loswerden, lösche ihn bei BotFather mit `/deletebot`.

## Noch nicht an einem echten Bot bestätigt

Offen, bis wir es gemeinsam am Handy ausprobiert haben:

- wie BotFather genau antwortet und wie lange ein neuer Bot zum Verbinden braucht,
- ob die Linkvorschau wirklich ausgeschaltet ist und ob der Link in der Telegram-App antippbar ist,
- die genaue Zeit, nach der Telegram nach einem widerrufenen Token oder einem blockierten Bot ablehnt,
- ob die Nachricht um 7 Uhr nach einer Nacht mit mehreren Lagen als eine einzige ankommt.
