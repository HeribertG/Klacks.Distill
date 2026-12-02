# Mastodon mit Distill verbinden: Schritt für Schritt

**Stand: Die Schnittstelle von Distill ist gebaut und mit einer Attrappe einer Instanz geprüft, aber noch an keiner echten Instanz
im Lauf ausprobiert. Der Dialog in der Oberfläche ist gebaut (Seite «Einstellungen», Bereich «Konten», Plus-Symbol «Konto
hinzufügen», «Mastodon»), aber ebenfalls noch an keiner echten Instanz gesehen.** Technik und alle Antworten der Schnittstelle:
[`api.md`](api.md), Abschnitt «Mastodon». Die Beschriftungen bei Mastodon (Abschnitt 2) hat ein Mensch einmal an einem
echten Server gesehen, aber nur an einem (Abschnitt 10), und Mastodon kann sie ändern. Was bis zum ersten gemeinsamen Lauf offen ist,
steht im Abschnitt 10.

Das Verbinden ist freiwillig. Distill liest bei Mastodon **nur, was an dich gerichtet ist**: Erwähnungen, Antworten an dich und
Direktnachrichten. Gefällt-mir, neue Folgende, Boosts, Umfrage-Enden und die Beiträge von Leuten, denen du folgst, sind kein Thema
für Distill: Sie werden nicht einmal abgeholt.

## 1. Was du vorher brauchst

- Ein Konto auf einer Mastodon-Instanz, bei dem du dich im Browser anmelden kannst. In diesem Text heisst die Instanz
  `mastodon.example`; setz deine eigene ein.
- Distill läuft und du bist angemeldet (siehe README, «Der erste Start»).
- Eine KI eingestellt (README, Schritt «Zuerst die KI einstellen»), wenn das Konto mit KI laufen soll (Abschnitt 5). Ohne KI wählst du
  «Nur melden».
- Etwa zehn Minuten.

## 2. Den Zugangsschlüssel in deiner Instanz anlegen

Distill braucht von dir **den Zugangsschlüssel einer eigenen Anwendung** in deiner Instanz (bei Mastodon: «Access token»). Du legst die
Anwendung selbst an. Distill registriert nichts bei deiner Instanz und kennt nur diesen einen Schlüssel.

**Was bestätigt ist und was nicht.** Dass die Seite «Entwicklung» den Zugangsschlüssel direkt zeigt, steht in keiner offiziellen
Mastodon-Anleitung, die gelesen wurde. Es wurde einmal an einem echten Konto gesehen, auf einem Server, dessen Fusszeile
«v5.0.0-rc.3» nennt (eine Vorabversion, neuer als alles Gelesene). Auf deiner Instanz kann es anders heissen oder aussehen. Sieht
deine Seite anders aus, richte dich nach ihr, nicht nach diesem Text.

Die Schritte:

1. Melde dich in deiner Instanz im Browser an (`https://mastodon.example`).
2. Öffne die Einstellungen und dort den Bereich «Entwicklung» («Development»).
3. Leg eine neue Anwendung an («Neue Anwendung»). Als Name nimm zum Beispiel `Distill (nur lesen)`.
4. **Wähle genau diese zwei Rechte und sonst keines:**
   - `read:notifications`: deine Mitteilungen lesen.
   - `profile`: deinen eigenen Konto-Namen und deine Konto-Nummer lesen. Ohne dieses Recht kann Distill nicht wissen, wer du bist.
   Auf dem gesehenen Server standen die Rechte als Kästchen da, und `profile` war schon angehakt. Prüfe die ganze Liste: Es darf
   kein `write…`, kein `follow`, kein `push` und kein `admin…` angehakt sein. Distill **lehnt** den Schlüssel einer Anwendung ab,
   die mit einem solchen Recht angelegt wurde (Abschnitt 7, Meldung «Rechte»), auch wenn Distill es nie benutzen würde. Das Recht
   `read` (alles lesen) nimmt Distill an, aber es ist mehr, als es braucht.
5. **Instanz älter als Mastodon 4.3?** Dort gibt es `profile` nicht. Nimm dann statt `profile` das Recht `read:accounts`. Hinweis:
   Meldet Distill bei einer solchen Instanz «`profile` fehlt», meint es dasselbe: Die Meldung nennt immer `profile`.
6. Das Feld für die Weiterleitung (Redirect) ist schon ausgefüllt; lass es, wie es ist.
7. Speichere. Die Seite der Anwendung zeigt jetzt mehrere Werte, bei dem gesehenen Server «Client key», «Client secret» und «Your access
   token». **Kopiere nur den Zugangsschlüssel** («Your access token» oder wie deine Seite ihn nennt). Den Client key und das Client
   secret braucht Distill nie; gib sie nirgends ein.

**Gib den Zugangsschlüssel nie weiter und schreib ihn nirgends auf, wo ihn andere sehen.** Wer ihn hat, kann mit den beiden Rechten
deine Mitteilungen lesen. Er verfällt nach dem, was die Dokumentation zeigt, nicht von selbst (unbestätigt, Abschnitt 10); du entziehst
ihm die Wirkung, indem du die Anwendung in der Instanz löschst.

## 3. In Distill verbinden

Der Dialog («Konto hinzufügen», «Mastodon») hat drei Schritte: was Distill liest, den Schlüssel in deiner Instanz anlegen (Abschnitt 2, mit den beiden Rechten zum Kopieren) und verbinden. Im dritten Schritt fragt er dich nach drei Dingen:

- **Deine Instanz.** (Distill prüft das Feld schon vor dem Senden und sagt, was nicht geht.) Der Name ohne alles Weitere (`mastodon.example`) oder die `https`-Adresse. Distill nimmt nur eine öffentliche
  Adresse: kein Port, kein Pfad, keine Zugangsdaten in der Adresse, keine Zahlenadresse (IP), keinen Namen aus einem Wort und keinen
  Namen auf `.local`, `.internal`, `.lan`, `.home.arpa`, `.test` oder `.invalid`.
- **Den Zugangsschlüssel** aus Abschnitt 2. Er muss 16 bis 200 sichtbare Zeichen ohne Leerzeichen und Zeilenumbruch haben.
  Distill speichert ihn verschlüsselt und zeigt ihn nie wieder an.
- **Den Modus:** «Mit KI verdichten» (Standard) oder «Nur melden» (Abschnitt 5). Dazu optional einen Namen für das Konto
  (ohne Angabe nimmt Distill deinen Konto-Namen bei der Instanz, `name@mastodon.example`).

Distill prüft den Schlüssel sofort bei deiner Instanz (höchstens drei lesende Anfragen) und speichert nichts, solange eine
Prüfung scheitert.

## 4. Was Distill liest, und was nie

**Es liest:**

- deine **Mitteilungen vom Typ «Erwähnung»** («mention»). Distill ordnet jede ein: eine **Direktnachricht** (der Beitrag ist nur für
  die Erwähnten sichtbar), eine **Antwort auf einen Beitrag von dir**, oder eine **Erwähnung**. Bei einer Erwähnung und einer Antwort steht
  in der Notiz der Name deiner Instanz, bei einer Direktnachricht nicht;
- bei einem Abruf höchstens drei Seiten zu je 40 Mitteilungen, und daraus höchstens 50 neue Nachrichten, die ältesten zuerst; was
  übrig bleibt, kommt beim nächsten Abruf dran;
- beim Verbinden einmalig die letzten sieben Tage vor dem Verbinden, wie bei Slack, aber nie weiter zurück als 90 Tage und nie mehr
  als 50.

**Es tut nie:**

- Beiträge schreiben, antworten, boosten, favorisieren, jemandem folgen, melden, blockieren oder löschen;
- Mitteilungen löschen, «alle löschen» oder als gelesen markieren. In Mastodon bleiben deine Mitteilungen so «neu», wie sie waren
  (das ist die Absicht des Aufbaus; ob es an deiner Instanz so aussieht, wird beim ersten Lauf geprüft);
- deine Unterhaltungen, deine Beiträge, deine Listen oder die Mitteilungs-Regeln lesen;
- sich an einer anderen Adresse melden als an deiner eigenen Instanz: jede Anfrage geht an den Namen, den du eingegeben hast, und an
  keine Adresse, die ihm eine Antwort nennt.

Technisch sind es vier Anfragen, alle lesend: Rechte der Anwendung, dein Konto, die Mitteilungsliste (nur Erwähnungen) und eine
einzelne Mitteilung (für das erneute Lesen einer wartenden Nachricht). Ein automatischer Test schlägt fehl, sobald im Code ein
schreibender Aufruf auftaucht.

**Was gespeichert wird:** je Nachricht eine Referenz mit Absender-Name, Absender-Adresse (`name@instanz`), Zeit, Art und der
Nummer der Mitteilung und des Beitrags, und die Notiz. **Den Text der Nachricht speichert Distill nicht**, nur die Notiz daraus.

## 5. Was an die KI geht

Ein neues Mastodon-Konto läuft im Modus **«Mit KI verdichten»**. Dann bekommt der KI-Anbieter, den du eingestellt hast (bei einem
Anbieter in der Cloud also eine fremde Firma):

- den Text des Beitrags, **oder nur die Warnzeile**, wenn der Beitrag eine Inhaltswarnung hat (Abschnitt 6);
- den Anzeigenamen des Absenders;
- die Zeit und die Art (Erwähnung, Antwort oder Direktnachricht);
- das Wort «Mastodon» und ob das Konto des Absenders als Bot gekennzeichnet ist.

**Nie** an die KI gehen: die Adresse des Absenders, der Name deiner Instanz, irgendeine Nummer (Mitteilung, Beitrag, Konto) und dein
Zugangsschlüssel. Es gibt keinen früheren Zusammenhang («Kontext») für die KI, anders als bei Slack.

**Eine Direktnachricht bei Mastodon ist nicht Ende-zu-Ende-verschlüsselt:** Dein Server und der Server des Absenders können sie
ohnehin lesen. Trotzdem schickt «Mit KI verdichten» sie zusätzlich an deinen KI-Anbieter. Willst du das für dieses Konto nicht,
stell es auf **«Nur melden»**: Dann geht nichts an eine KI, und die Notiz zeigt den Anfang des Textes (wenn «Vorschau» an ist) oder
einen festen Satz. Das gilt ab der Umstellung für neue Nachrichten. **Eine Nachricht, die einmal im Modus «Nur melden» aufgenommen
wurde, geht nie an eine KI, auch nicht nach dem Zurückstellen auf «Mit KI verdichten».** Umgekehrt bleibt eine schon verdichtete
Nachricht verdichtet.

Mehr dazu, auch zum Tageslimit der KI: README und [`api.md`](api.md).

## 6. Inhaltswarnung

Hat ein Beitrag eine Inhaltswarnung (bei Mastodon: «Content warning», der Text, der den Rest verdeckt), liest Distill **nur die
Warnzeile** und macht daraus die Nachricht, in jedem Modus. Der verdeckte Text wird nie gelesen, nie gespeichert und nie an eine KI
geschickt. So hat es der Autor gewollt.

## 7. Wenn etwas nicht klappt, und wohin du schaust

Beim Verbinden meldet Distill (die Zahl ist der Statuscode der Schnittstelle):

- **400:** Instanz oder Schlüssel haben nicht die erlaubte Form (Abschnitt 3). Nichts wurde an die Instanz geschickt.
- **412, «Rechte»:** Dem Schlüssel fehlt ein Recht (`read:notifications` oder `profile`; bei einer Instanz vor 4.3 gilt statt `profile`
  das Recht `read:accounts`, auch wenn die Meldung `profile` nennt), **oder** die Anwendung ist mit einem Recht angelegt, das nicht
  nur liest. Beides nennt Distill mit den Namen der Rechte. Leg die Anwendung neu an (Abschnitt 2) und nimm nur die zwei Rechte.
- **201 mit `scopesProven: false`:** Das Konto ist verbunden, aber die Instanz hat die Rechte der Anwendung nicht (vollständig) genannt
  (ältere Instanz, Firewall-Sperre oder eine Antwort ohne lesbare Liste). Distill schreibt nie, kann aber nicht beweisen, dass dieser
  Schlüssel nur lesen darf; prüf die Rechte der Anwendung in deiner Instanz selbst (Abschnitt 2). Bei `true` hat Distill die Rechte
  gelesen und alle sind nur lesend.
- **422:** Dieses Konto auf dieser Instanz ist schon verbunden. Bei «Schlüssel erneuern»: Der Schlüssel gehört zu einem anderen Konto.
- **424:** Die Instanz hat den Schlüssel nicht angenommen (falsch kopiert, Anwendung gelöscht).
- **429:** Die Instanz bremst; es gibt eine Wartezeit. Versuch es nach ein paar Minuten noch einmal.
- **502:** Die Instanz ist nicht erreichbar oder nicht verwendbar: nicht erreichbar, eine Weiterleitung, eine Fehlermeldung, eine
  Antwort, die nicht lesbar ist, ein Name, der auf eine private Adresse zeigt, oder ein Server, dessen Konto-Nummer nicht aus
  Ziffern besteht. Bei einer Sperre durch eine Firewall (Antwort 403) meldet Distill ebenfalls 502, weil es sie nicht von einem
  fehlenden Recht unterscheiden kann.

Im Betrieb steht beim Konto in der Liste und auf der Seite «Abruf» einer dieser Werte:

- `MastodonRateLimited` (Warnung): Die Instanz hat gebremst oder keine Aufrufe mehr frei gemeldet. Distill behält, was es gelesen hat,
  und macht beim nächsten Abruf weiter.
- `MastodonTimeLimit` (Warnung): Das Lesen dieses Kontos hat in diesem Abruf sein Zeitlimit (zwei Minuten) erreicht; der nächste
  Abruf macht weiter. Traf eine dieser Warnungen oder ein Fehler das allererste Lesen, beginnt der nächste Abruf dieses erste Lesen
  von vorn (schon Gelesenes kommt nicht doppelt).
- `MastodonItemTooLarge` (Fehler): Eine einzelne Benachrichtigung nach dem aktuellen Lesestand ist für Distill zu gross (über zwei
  MB oder zu tief verschachtelt). Distill fragt zuerst mit kleineren Seiten (zehn, dann eine Benachrichtigung) und kommt an dieser
  einen nicht vorbei; der Lesestand bleibt stehen, und die späteren Erwähnungen werden erst gelesen, wenn die Instanz sie kleiner
  liefert. Das ist kein Ausfall der Instanz.
- `MastodonUnavailable` (Fehler): Die Instanz war aus einem anderen Grund nicht lesbar (nicht erreichbar, Fehler, eine Antwort
  ohne JSON, eine private Adresse oder ein 403 während des Abrufs, zum Beispiel eine Firewall oder eine Sperre).
- `SignInRequired`: Die Instanz nimmt den Schlüssel nicht mehr an (Anwendung gelöscht, Schlüssel zurückgezogen); das Konto muss mit
  einem neuen Schlüssel neu verbunden werden (Abschnitt 8).

## 8. Neu verbinden, prüfen, entfernen

- **Neuer Schlüssel:** Leg bei Bedarf in der Instanz einen neuen Schlüssel an (Abschnitt 2) und trag ihn beim Konto mit dem
  Schlüssel-Symbol ein (Schnittstelle: `PUT /api/mastodon-accounts/{id}/token`); danach prüft Distill die Verbindung. Distill nimmt nur einen Schlüssel desselben Kontos auf derselben Instanz an
  (sonst 422) und behält Lesestand, Referenzen und Notizen.
- **Verbindung prüfen:** Die Prüfung der Verbindung des Kontos (`POST /api/source-accounts/{id}/test`) testet den gespeicherten
  Schlüssel bei deiner Instanz mit denselben Schritten wie beim Verbinden. Sie ändert nichts, ausser dass ein abgelehnter Schlüssel das
  Konto als neu zu verbinden kennzeichnet.
- **Entfernen:** Entfernst du das Konto in Distill, löscht Distill es mit allen Referenzen, Notizen und dem Lesestand, **nur in
  Distill**. In Mastodon wird nichts gelöscht; **die Anwendung und der Zugangsschlüssel bleiben in deiner Instanz gültig, bis du die
  Anwendung dort selbst löschst** (Einstellungen > Entwicklung > die Anwendung öffnen und löschen).

## 9. Die Grenzen, ehrlich gesagt

- **Gefilterte Mitteilungen siehst du in Distill nicht.** Distill fragt nur, was deine Instanz nach **deinen eigenen** Regeln für
  Mitteilungen durchlässt. Filtert oder verwirft deine Instanz Mitteilungen von Fremden, von neuen Konten oder unverlangte private
  Erwähnungen (so heissen die Regeln bei Mastodon, «Benachrichtigungen» > «Filter»), kommt zum Beispiel eine Direktnachricht eines
  Fremden nie bei Distill an. Was deine Regeln standardmässig tun, ist nicht bestätigt (Abschnitt 10).
- **Eine Antwort, in der der Absender dein «@» gelöscht hat,** löst bei Mastodon keine Mitteilung aus und ist darum für Distill
  unsichtbar (nicht bestätigt, Abschnitt 10).
- **Eine Instanz im privaten Netz wird abgelehnt**, zum Beispiel ein Mastodon-Server bei dir zuhause oder in deinem Firmennetz. Das ist
  Absicht: Distill darf nur öffentliche Adressen ansprechen. Ebenso läuft Distill **nicht über einen Proxy**; kommt dein Computer nur über
  einen Proxy ins Internet, geht diese Verbindung nicht.
- **Es gibt keine früheren Nachrichten zum Verständnis:** Die KI sieht nur die eine Nachricht, nicht den Zusammenhang des Gesprächs.
- **Mehr als 50 neue Nachrichten** auf einmal kommen über mehrere Abrufe verteilt, die ältesten zuerst.
- **Nach 90 Tagen wird gelöscht**, wie bei allen Quellen: Jede Notiz endet 90 Tage nach dem Schreiben, und eine Mitteilung, die älter als
  90 Tage ist, nimmt Distill gar nicht erst auf (README, «Nach 90 Tagen wird gelöscht»).
- **Der Link «Im Original öffnen»** führt zu `https://mastodon.example/web/statuses/<Nummer>` (deine Instanz). Ob diese Adresse bei deiner
  Instanz den Beitrag öffnet, auch bei Autoren anderer Instanzen, ist nicht bestätigt (Abschnitt 10).
- **Beiträge anderer Leute sind gewöhnliche Daten.** Distill behandelt den Text eines Beitrags wie jeden anderen Text: Er kann nichts
  auslösen, aber eine Notiz kann unvollständig oder falsch zusammengefasst sein.

## 10. Noch nicht an einer echten Instanz bestätigt

Distill geht bei diesen Punkten von einer Annahme aus; keine davon ist eine Tatsache. Sie werden beim ersten gemeinsamen Lauf auf deiner
Instanz geprüft (nur lesend, mit dir zusammen). **Stand: dieser Lauf hat noch nicht stattgefunden.**

- **U1 (bestätigt, einmal):** Dass die Seite «Entwicklung» den Zugangsschlüssel direkt zeigt. An einem Server «v5.0.0-rc.3» gesehen;
  auf deiner Instanz noch offen.
- **U2:** Dass eine Direktnachricht als Mitteilung vom Typ «Erwähnung» ankommt. Kommt sie anders an, hält die Entwicklung an und fragt dich:
  Eine andere Quelle für Direktnachrichten bräuchte ein weiteres, breiteres Recht.
- **U3:** In welcher Reihenfolge Mastodon die Mitteilungen liefert, wenn Distill ab einer Nummer fragt. Distill ordnet jede Seite selbst, und das
  Weiterlesen nach einer vollen Seite setzt voraus, dass die Seite die Mitteilungen unmittelbar nach dieser Nummer enthält.
- **U4:** Welchen Status Mastodon bei einem fehlenden Recht gibt, und was bei «bremsen» in Antwort und Wartezeit steht. Die Trennung
  «Schlüssel abgelehnt» (401) und «Recht fehlt» (403) ist die beste Lesart der Dokumentation.
- **U5:** Ob ein Zugangsschlüssel je abläuft (angenommen: nein).
- **U6:** Die Adresse «Im Original öffnen» (Abschnitt 9).
- **U7:** Dass eine Antwort ohne das «@» des Absenders keine Mitteilung auslöst.
- **U8:** Ob Mastodon-ähnliche Server die Beschränkung auf Erwähnungen einhalten. Distill filtert zur Sicherheit noch einmal selbst.
- **U9:** Dass ein zurückgezogener Schlüssel die Antwort 401 gibt.
- **Ältere Server:** Ob ein Server vor 4.3 bei der Prüfung der Anwendung die Rechte nennt. Wenn nicht, geht die Prüfung weiter, und
  allein die feste Liste erlaubter Anfragen sichert «nur lesen».
- **Die Regeln für Mitteilungen:** Was deine Instanz standardmässig filtert oder verwirft (Abschnitt 9).
- **Neue Version:** Ob Mastodon 5.0 an einer Antwortform etwas ändert, die Distill benutzt.
- **Dass die Mitteilungen in Mastodon «neu» bleiben**, nachdem Distill sie gelesen hat.

## Quellen

Alle Seiten am **2026-12-01** auf `docs.joinmastodon.org` gelesen, **über ein Lesewerkzeug, das die Seite durch ein kleines Modell
zusammenfassen lässt**. Zitate sind darum Zusammenfassungen, nicht der Originaltext; getestet wurde nichts an einer echten Instanz.

- `methods/notifications`: `GET /api/v1/notifications` und `…/:id`, Recht `read:notifications`; die Parameter (`types[]`, `min_id`,
  `max_id`, `limit`, `include_filtered`); die Regeln für Mitteilungen (`accept`, `filter`, `drop`).
- `entities/Notification` und `entities/Status`: die Typen einer Mitteilung (`mention` und andere), `visibility` (`direct` = nur die
  Erwähnten), `content` (HTML), `spoiler_text` (die Inhaltswarnung), `in_reply_to_account_id`.
- `api/guidelines`: bereinigtes HTML; Nummern gelten als undurchsichtig, andere Server können andere Formen benutzen.
- `methods/accounts`, `api/oauth-scopes`: `GET /api/v1/accounts/verify_credentials` braucht `profile` oder `read:accounts`; das Recht
  `profile` gibt es seit 4.3.0; die Rechte sind gestaffelt (`read` schliesst `read:notifications` ein).
- `methods/apps`: `GET /api/v1/apps/verify_credentials` nennt die Rechte der Anwendung.
- `api/rate-limits`: 300 Anfragen in 5 Minuten.
- `methods/conversations`, `spec/oauth`, `methods/oauth`, `entities/Token`: wofür Distill sie **nicht** braucht (Unterhaltungen; der
  Ablauf mit Weiterleitung wird nicht gebaut).
