# Hacker News mit Distill verbinden: Schritt für Schritt

**Stand: Die Schnittstelle von Distill und der Dialog in der Oberfläche (Einstellungen, Bereich «Konten», Plus, «Hacker News») sind
gebaut und mit einer Attrappe der Hacker-News-Schnittstelle bzw. mit Tests geprüft, aber noch nicht im Lauf gegen die echte
Schnittstelle ausprobiert.** Technik und alle Antworten der
Schnittstelle: [`api.md`](api.md), Abschnitt «Hacker News». Was bis zum ersten gemeinsamen Lauf offen ist, steht im Abschnitt 7.

Das Verbinden ist freiwillig. Distill liest bei Hacker News **nur die direkten Antworten anderer auf deine eigenen Kommentare und
Beiträge** der letzten 15 Tage, bei bis zu 30 deiner neuesten Beiträge und Kommentare. Stimmen, Punkte, deine eigenen Antworten und
alles weiter unten im Faden sind kein Thema für Distill.

## 1. Was du vorher brauchst

- Dein Hacker-News-Konto braucht **mindestens einen Kommentar oder Beitrag**. Die öffentliche Schnittstelle von Hacker News kennt nur Konten
  mit öffentlicher Aktivität; ein ganz neues Konto ohne Kommentar und ohne Beitrag ist für sie unbekannt, und Distill lehnt es ab (424).
- Distill läuft und du bist angemeldet (siehe README, «Der erste Start»).
- Eine KI eingestellt (README, Schritt «Zuerst die KI einstellen»), wenn das Konto mit KI laufen soll. Ohne KI wählst du «Nur melden».

## 2. Was Distill liest, und was nie

- Distill liest nur, was Hacker News für alle öffentlich zeigt, über die offizielle, nur lesende Schnittstelle
  (`hacker-news.firebaseio.com`). Es gibt **keine Anmeldung, kein Passwort, keine Cookies**.
- Distill **stimmt nie ab, schreibt nie, antwortet nie, meldet nie und merkt nichts vor**. Es ruft keine andere Seite von Hacker News
  und keinen Suchdienst auf.
- Gelesen wird: dein Benutzerprofil (die Liste deiner Beiträge und Kommentare), deine eigenen Beiträge und Kommentare der letzten
  15 Tage (höchstens 30) und deren direkte Antworten. Fäden schliessen bei Hacker News nach zwei Wochen; ältere Beiträge bekommen keine
  neuen Antworten mehr.
- Pro Durchgang sind es höchstens 92 Anfragen, eine nach der anderen, und höchstens 50 neue Antworten.

## 3. In Distill verbinden

- Du gibst **nur deinen Benutzernamen** ein, genau wie er bei Hacker News steht. **Gross- und Kleinschreibung zählt**: `pg` und `Pg`
  sind zwei verschiedene Konten.
- Optional ein Name in Distill (sonst der Benutzername), der Modus und ob «Nur melden» eine Vorschau zeigt. Das Symbol des Kontos
  änderst du danach in der Kontenliste über «Anpassen».
- Beim ersten Lesen holt Distill höchstens 50 Antworten aus den 7 Tagen vor dem Verbinden, die neuesten zuerst; Antworten auf
  Einträge, die älter als 15 Tage sind, gehören nicht dazu.
- Distill fragt einmal die Schnittstelle, ob es den Namen kennt, und legt das Konto erst dann an.
- Ein neues Konto läuft im Modus «Mit KI verdichten»: Antworttext, Absendername, Zeit und Art gehen an den KI-Anbieter, nie eine
  Nummer. Mit «Nur melden» geht nichts an eine KI; eine Antwort, die in «Nur melden» ankam, geht auch nach einem Wechsel nie an eine KI.

## 4. Grenzen, ehrlich gesagt

- Kommentare, die Hacker News verzögert zeigt oder erst später wieder freigibt, können fehlen: Distill merkt sich die höchste
  gelesene Nummer und schaut danach nur noch auf neuere.
- Antworten weiter unten im Faden (eine Antwort auf den Kommentar eines anderen unter deinem Beitrag) zählen nicht.
- Fällt ein Beitrag aus deinen 30 neuesten heraus oder ist er älter als 15 Tage, schaut Distill dort nicht mehr nach.
- Hacker News hat keine Erwähnungen und keine Direktnachrichten.
- Eine Antwort, die dauerhaft nicht lesbar ist, hält die Leseposition bei dieser Antwort fest: neuere Antworten kommen erst, wenn
  sie wieder lesbar ist.

## 5. Meldungen, und wohin du schaust

- **424 beim Verbinden:** Hacker News kennt den Namen nicht, oder das Konto hat noch keinen Kommentar und keinen Beitrag. Prüf die
  Schreibweise, oder schreib zuerst einen Kommentar.
- **422 beim Verbinden:** Dieser Benutzername ist schon verbunden.
- **502 beim Verbinden:** Hacker News war nicht erreichbar oder hat etwas Unbrauchbares geantwortet. Später noch einmal versuchen.
- **`HackerNewsUserGone`** (Fehler): Die Schnittstelle kennt deinen Benutzer nicht mehr (umbenannt, gelöscht oder keine öffentliche
  Aktivität mehr). Distill liest nichts, bis sie ihn wieder kennt.
- **`HackerNewsUnavailable`** (Fehler): Hacker News war nicht erreichbar oder hat mit einem Fehler geantwortet. Die Leseposition
  bleibt, der nächste Durchgang versucht es wieder.
- **`HackerNewsTimeLimit`** (Warnung): Das Lesen hat die 120 Sekunden des Kontos erreicht. Was gelesen war, bleibt; der nächste
  Durchgang liest weiter. Traf es das allererste Lesen, beginnt der nächste Durchgang dieses erste Lesen von vorn (schon Gelesenes
  kommt nicht doppelt).
- Eine neue Anmeldung braucht ein Hacker-News-Konto in Distill nie.

## 6. Prüfen und entfernen

- «Verbindung testen» fragt einmal nach deinem Benutzer: verbunden, «Benutzer nicht gefunden» oder fehlgeschlagen.
- Entfernen löscht das Konto mit seinen Notizen und der Leseposition in Distill. Bei Hacker News ändert sich nichts.

## 7. Noch nicht bestätigt

- Dass die Liste deiner Beiträge die neuesten zuerst nennt: Distill sortiert selbst und verlässt sich nicht darauf.
- Dass eine später geschriebene Antwort immer eine grössere Nummer hat als alles davor: Die Leseposition hängt daran.
- Die genauen Regeln für Benutzernamen (berichtet: 2 bis 15 Zeichen): Distill nimmt 1 bis 32 Buchstaben, Ziffern, `-` und `_` und
  lässt die Schnittstelle entscheiden.
- Ob verzögerte oder wieder freigegebene Kommentare ihre Nummer behalten: Sie können fehlen (Abschnitt 4).
- Welche Statuscodes Hacker News bei Überlast oder Sperre schickt: Jeder Fehler wird `HackerNewsUnavailable`.

Diese Punkte werden im ersten gemeinsamen Lauf geprüft.

## Quellen

- Die Beschreibung der Schnittstelle (`HackerNews/API`, README), gelesen am **2026-12-02**: Grundadresse, «kein Ratenlimit», Felder
  eines Eintrags, Benutzer nur mit öffentlicher Aktivität, Gross- und Kleinschreibung.
- Die FAQ von Hacker News (`news.ycombinator.com/newsfaq.html`), gelesen am **2026-12-02**: Fäden schliessen nach zwei Wochen.
- Einzelne Abfragen öffentlicher Daten am **2026-12-02** (unbekannter Benutzer und unbekannter Eintrag antworten `null`; ein
  gelöschter und ein toter Kommentar stehen in der Liste der Antworten).
