# Klacks.Distill

> **Installation mit Hilfe einer KI** (Claude, ChatGPT, Copilot …): Gib ihr zuerst [`INSTALL-WITH-AI.md`](INSTALL-WITH-AI.md) zu lesen.
> Die Datei liegt auch oben im Release-Archiv und beschreibt Wege, Voraussetzungen, Prüfbefehle, bekannte Stolpersteine und die Regeln
> für die KI (nie Passwörter, Schlüssel, Codes oder den Einrichtungslink in den Chat).

Distill liest ein IMAP-Postfach (mit Passwort, oder bei Outlook.com, Hotmail und Microsoft 365 über die Anmeldung bei Microsoft) nur lesend und lässt jede neue Mail von einem KI-Modell zu einer kurzen Notiz verdichten:
Thema, Kern, erwartete Aktion, Frist, Art und Wichtigkeit von 1 bis 5. Für die Art gilt die erste passende Regel: 1. `Request` = Anfrage
(jemand will etwas von dir, auch automatisch, zum Beispiel "Bestätige deine Anmeldung"), auch wenn die Mail zugleich eine Antwort ist;
2. `Reply` = Antwort (jemand antwortet auf etwas, das du gesendet hast, und will nichts, zum Beispiel eine Absage oder ein Dank);
3. `Notification` = Meldung (alles andere). Eine Anfrage und eine Antwort haben nie weniger als Wichtigkeit 3. Eine Frist steht nur in der
Notiz, wenn die Mail sie nennt oder sie direkt aus der Mail folgt; das Modell soll keine erfinden. Massenmails (Newsletter, Mailinglisten) erkennt es selbst;
von ihnen gehen nur Absender und Betreff (nie der Text) zu einer kurzen Vorprüfung an die KI, die Wichtiges wie Sicherheitsmeldungen, Rechnungen
oder Bestellungen herausfischt; nur diese Mails werden danach zusammengefasst. Konnte die Vorprüfung eine Massenmail nicht ansehen (kein
Modell, Tageslimit, Anbieter gestört oder keine brauchbare Antwort), holt ein späterer Lauf das nach: höchstens 10 solche Mails je Postfach
und Lauf, die neuesten zuerst, wieder nur mit dem gespeicherten Absender und Betreff. Hält die Vorprüfung sie dann für wichtig, holt Distill
genau diese Mail noch einmal nur lesend aus dem Postfach und fasst sie zusammen; klappt das nicht gleich (Tageslimit, Anbieter gestört,
Postfach nicht erreichbar, misslungener Versuch), bleibt das Urteil gespeichert, und ein späterer Lauf versucht es ohne neue Vorprüfung
noch einmal (nach drei misslungenen Versuchen gilt die Mail als aufgegeben). Liegt sie nicht mehr im Postfach, bleibt sie abgelegt; gibt
die Vorprüfung auch beim dritten Versuch keine brauchbare Antwort, wird sie nicht mehr geprüft. Die Notizen liefert eine lokale API (`http://127.0.0.1:5080`, nur vom eigenen
Rechner erreichbar, mit Anmeldung: ein Konto, ein Passwort, beim ersten Start festgelegt). Die Notizen sind immer in einer festen Sprache geschrieben: in der Sprache, die du in den Einstellungen im Bereich «KI» wählst (`PUT /api/settings`), sonst in der Einstellung `Distill:NoteLanguage` (Standard `en`;
`start-distill.ps1` setzt `de`), egal in welcher Sprache die Mail ist; das Feld `language` nennt die Sprache der Mail. Ebenso das Tageslimit an Tokens (`dailyTokenBudget`, Standard 2 000 000; 0 hält jeden KI-Aufruf an, einen Wert für unbegrenzt gibt es nicht). Postfach-Passwörter, Microsoft-Anmeldungen (Erneuerungs-Token), Slack-Schlüssel, die Telegram-Anmeldung (mit dem api_hash) und KI-Schlüssel werden verschlüsselt gespeichert und nie zurückgegeben.
Freiwillig kommen Slack-Konten und Telegram-Konten dazu (Abschnitte «Slack-Konto» und «Telegram verbinden (freiwillig)» weiter unten); Telegram-Nachrichten gehen nur dann an eine KI, wenn du ein Telegram-Konto selbst auf «Mit KI verdichten» stellst.
Lizenz: AGPL-3.0-only. Tests: `dotnet test` im Repository-Ordner.

## Weboberfläche

Mit der Weboberfläche machst du im Browser alles, was die Skripte `smoke-setup.ps1` und `smoke-run.ps1` können: Passwort festlegen, Postfächer hinzufügen, Notizen lesen, KI einstellen, einen Abruf starten. Du brauchst dafür nur ein Skript: `start-distill.ps1` baut die Oberfläche (Ordner `Klacks.Distill.Ui`) selbst, wenn sie fehlt oder älter ist als ihr Quellcode, startet die API und öffnet danach den Browser. Hast du nur die Oberfläche aktualisiert, genügt `update-distill-ui.ps1`: es baut nur die Oberfläche neu, während die API weiterläuft; danach lädst du die Seite im Browser neu (F5). Bringt ein Update auch Änderungen an der API, startest du `start-distill.ps1` neu.

**Was du dafür brauchst**

- **Node.js** (ein kostenloses Programm) in Version 22 (ab 22.22.3), 24 (ab 24.15.0) oder 26 und neuer. Lade es von https://nodejs.org (Schaltfläche «LTS») und installiere es mit den vorgeschlagenen Einstellungen; öffne danach ein neues PowerShell-Fenster. Getestet ist die Oberfläche mit Version 24; mit 22 und 26 ist sie nicht ausprobiert. Das Skript prüft die Version und sagt dir, wenn sie nicht passt.
- **Internet beim ersten Bauen.** Beim ersten Mal lädt das Skript die Bausteine der Oberfläche herunter (etwa 300 MB auf der Platte, ein paar Minuten). Danach geht es ohne Download, solange sich `package-lock.json` nicht ändert; ein späteres Neubauen dauert etwa eine Minute.

**Der erste Start, Schritt für Schritt**

1. Öffne PowerShell 7 (`pwsh`) und gib ein: `pwsh -File C:\SourceCode\Klacks.Distill\scripts\start-distill.ps1`. Die Datenbank `distill` auf `localhost:5434` muss laufen.
2. Warte. Beim ersten Mal steht im Fenster «Weboberfläche: Sie wird zum ersten Mal gebaut», das dauert ein paar Minuten. Schliesse das Fenster nicht; danach startet die API (noch einmal bis zu einer Minute). Die Meldungen im Fenster sind auf Deutsch; was schiefgeht, steht dort mit dem nächsten Schritt.
3. Der Browser öffnet sich von selbst, sobald Distill bereit ist (im Fenster steht «Now listening on»). Öffnet er sich nicht, tippe `http://127.0.0.1:5080/` in die Adresszeile.
4. Beim allerersten Öffnen legst du dein Passwort fest: mindestens 12 und höchstens 128 Zeichen, zweimal eingeben, dann «Passwort speichern und anmelden». Das ist das einzige Passwort von Distill; es gibt keine E-Mail zum Zurücksetzen. Vergessen? Siehe «Passwort vergessen» weiter unten.
5. Danach siehst du links die Seiten: **Notizen** (die verdichteten Mails und Chat-Nachrichten, nach Wichtigkeit oder Datum, mit Filtern; die Suchleiste oben in der Kopfzeile sucht in Absender, Betreff und Text), **Abgelegt und aufgegeben** (Massenmails, die Distill nur abgelegt hat, und Mails und Chat-Nachrichten, die es aufgegeben hat: nach drei Versuchen oder, bei einer Slack-Nachricht, die es in Slack nicht mehr gibt, sofort; die Suchleiste sucht hier nach Absender oder Betreff), **Einstellungen** (unten links, unter «Mein Profil»; drei aufklappbare Bereiche: «KI» mit Anbietern und Schlüsseln, Modellen, dem Protokoll des Modell-Abgleichs und dem Tageslimit, «Konten» mit deinen Postfächern, Slack-Konten und Telegram-Konten und «Sprache» mit der Spracherkennung: Verfahren «Keine» (aus) oder «Lokal (Klacks.Stt)», die Sprechpause und der Zustand des Dienstes, dazu eine Karte «Mikrofon & Spracherkennung Test»: Mikrofon wählen, Prüfung, kurze Aufnahme mit Wiedergabe und dem erkannten Text; die Karte «Namensliste»: Namen, die die Spracherkennung oft falsch schreibt, mit ihren Verhörern, die Distill nach der Erkennung als ganze Wörter ersetzt, etwa «Distel» durch «Distill»; der Schalter «KI-Korrektur nach der Aufnahme», standardmässig an: der erkannte Text des Mikrofons im Assistenten geht maskiert wie eine Frage an dein Standardmodell, das nur offensichtliche Hörfehler bessert, zählt zum Tageslimit und bleibt ohne Antwort nach 3 Sekunden unverändert, siehe «Name list and AI correction» in [`docs/api.md`](docs/api.md); alles speichert sich sofort, ohne Speichern-Knopf; die Befehle dort sind Symbole, ein Hinweis nennt jeweils den Befehl) und **Abruf** (der Knopf «Abruf jetzt starten» und was dabei passiert ist); unten links **Mein Profil** (Farbschema, Sprache der Oberfläche: Deutsch, English, Français, Italiano, in dieser Sprache schreibt Distill auch neue Notizen; dein Profilbild; Passwort ändern). Ein Profilbild (ein JPEG bis 256 KB) speichert Distill nur in seiner eigenen Datenbank, nie anderswo (`/api/profile/picture`, siehe [`docs/api.md`](docs/api.md)). Die Spracherkennung (Eingabe per Mikrofon) läuft nur über deinen eigenen Dienst Klacks.Stt, der nicht zu Distill gehört und separat installiert werden muss (`start-distill.ps1` startet es mit Distill, wenn es unter `%USERPROFILE%\.klacks\stt\app` eingerichtet ist, und gibt Distill dessen Adresse http://127.0.0.1:5095/ mit; eine Adresse oder einen Schlüssel trägst du nirgends ein, die Spracherkennung ist ohne Einrichtung eingeschaltet). Eine Aufnahme geht nur dorthin und wird nie gespeichert oder protokolliert (`/api/speech/…`, siehe «Speech recognition» in [`docs/api.md`](docs/api.md)). Dasselbe Klacks.Stt liest dem Assistenten die Antworten vor (Sprachausgabe, standardmässig an, sobald die Stimme installiert ist; der Text geht nur an diesen Dienst, nie an den KI-Anbieter) und nimmt über das Mikrofon-Symbol in der Leiste des Assistenten deine Frage entgegen (siehe «Spoken replies» in [`docs/api.md`](docs/api.md)). Läuft Klacks.Stt anderswo, setzt die Konfiguration `Distill:Speech:LocalSttUrl` (Umgebung `Distill__Speech__LocalSttUrl`) die Adresse: https, oder http nur zu diesem Computer, sonst startet die API nicht.
6. **Zuerst die KI einstellen:** Auf der Seite «Einstellungen», Bereich «KI», beim gewünschten Anbieter das Stift-Symbol, den Schlüssel eintragen und speichern. Wer einen Schlüssel speichert, schaltet den Anbieter damit ein (auch einen, den du vorher von Hand ausgeschaltet hast); Distill holt gleich danach die Modelle dieses Anbieters, testet sie mit je einem kleinen Aufruf und zeigt das Ergebnis. Ist noch kein Standardmodell gesetzt, wählt Distill eines der eben eingeschalteten Modelle, sonst eines, das bei diesem Anbieter schon eingeschaltet war (bei DeepSeek bevorzugt `deepseek-flash`), und nennt es im Ergebnis; ein von dir gewähltes Standardmodell ändert Distill nie, ein anderes wählst du mit dem Stern («Modell als Standard verwenden»). Lehnt der Anbieter den Schlüssel ab, sagt das Ergebnis das. Ausschalten kannst du einen Anbieter jederzeit von Hand; er bleibt aus, bis du wieder einen Schlüssel eingibst. Fehlt ein Anbieter in der Liste, legst du ihn mit dem Plus-Symbol der Karte «Anbieter» an oder suchst ihn mit der Lupe («Anbieter entdecken»); neue Modelle holt das Symbol «Modelle aktualisieren» bei allen eingeschalteten Anbietern ab und testet sie mit je einem kleinen Aufruf, der zum Tageslimit zählt; hat ein Anbieter einen Schlüssel, ist aber ausgeschaltet, sagt das Ergebnis das mit seinem Namen. Ohne eingeschalteten Anbieter mit Schlüssel und ohne Standardmodell entstehen keine Notizen.
7. **Ein Postfach hinzufügen:** Seite «Einstellungen», Bereich «Konten», Plus-Symbol («Konto hinzufügen»), «Postfach (E-Mail)». Du tippst nur die Mail-Adresse; Distill schlägt den Mailserver vor, du bestätigst oder korrigierst ihn und gibst dann das Passwort des Postfachs ein. Distill testet die Verbindung sofort. Bei Outlook.com, Hotmail, Live und Microsoft 365 zeigt Distill stattdessen einen Code und eine Adresse von Microsoft; dort meldest du dich an. Das geht ohne Vorarbeit: Die Anmeldung bei Microsoft ist in Distill eingebaut. Eine eigene Microsoft-Anwendungs-ID ist freiwillig (Einstellungen › Konten › «Erweitert» oder `start-distill.ps1 -MicrosoftEinrichten`, Anleitung weiter unten). Danach auf der Seite «Abruf» «Abruf jetzt starten».
8. **Slack verbinden (freiwillig):** Seite «Einstellungen», Bereich «Konten», Plus-Symbol («Konto hinzufügen»), «Slack». Der Dialog führt dich in vier Schritten durch; was Distill dabei liest und was an die KI geht, steht im Abschnitt «Slack-Konto» weiter unten.
9. **Telegram verbinden (freiwillig):** Seite «Einstellungen», Bereich «Konten», Plus-Symbol («Konto hinzufügen»), «Telegram». Das Risiko steht im Abschnitt «Telegram verbinden (freiwillig)» weiter unten; die Schritte in [`docs/telegram-setup.md`](docs/telegram-setup.md).
10. **Mastodon verbinden (freiwillig):** Distill liest bei Mastodon nur, was an dich gerichtet ist (Erwähnungen, Antworten, Direktnachrichten), nur lesend und mit dem Zugangsschlüssel einer eigenen Anwendung in deiner Instanz. Ein neues Mastodon-Konto läuft im Modus «Mit KI verdichten» (Text, Absendername, Zeit und Art gehen an den KI-Anbieter); mit «Nur melden» geht nichts an eine KI. Seite «Einstellungen», Bereich «Konten», Plus-Symbol («Konto hinzufügen»), «Mastodon»: Der Dialog führt dich in drei Schritten durch (was Distill liest; den Schlüssel in deiner Instanz anlegen; verbinden mit Instanz, Zugangsschlüssel, Modus und Schaltern). Prüft deine Instanz die Rechte der Anwendung nicht vollständig, sagt der Dialog am Ende, dass Distill nie schreibt, aber nicht belegen kann, dass der Schlüssel nur lesen darf. Die Schritte, die Meldungen und die Grenzen stehen in [`docs/mastodon-setup.md`](docs/mastodon-setup.md).
11. **Hacker News verbinden (freiwillig):** Distill liest bei Hacker News nur die direkten Antworten anderer auf deine eigenen Kommentare und Beiträge der letzten 15 Tage, nur lesend, über die öffentliche Schnittstelle und ohne Anmeldung, Passwort oder Cookies; Distill stimmt nie ab und schreibt nie. Du gibst nur deinen Benutzernamen ein (Gross- und Kleinschreibung zählt); dein Konto braucht mindestens einen Kommentar oder Beitrag, sonst kennt die Schnittstelle es nicht. Ein neues Hacker-News-Konto läuft im Modus «Mit KI verdichten» (Text, Absendername, Zeit und Art gehen an den KI-Anbieter); mit «Nur melden» geht nichts an eine KI. Den Dialog öffnest du in den Einstellungen, Bereich «Konten», mit dem Plus; die Schnittstelle dahinter ist `POST /api/hacker-news-accounts`. Die Schritte, die Meldungen und die Grenzen stehen in [`docs/hacker-news-setup.md`](docs/hacker-news-setup.md).
12. **Discourse-Forum verbinden (freiwillig):** Distill liest in einem Discourse-Forum deiner Wahl nur, was an dich gerichtet ist (Erwähnungen, Antworten auf deine Beiträge, Zitate deiner Beiträge, private Nachrichten), nur lesend, mit einem Schlüssel, der nur das Recht «lesen» hat; Gefällt-mir und alles andere wird nicht einmal abgeholt. Du gibst kein Passwort und kopierst keinen Schlüssel: Distill zeigt einen Code, du bestätigst ihn auf der Seite deines Forums («Klacks Distill (read-only)», Berechtigung «lesen»). Ein Forum ohne dieses Verbinden mit Code (ein älteres Discourse) lehnt Distill ab. Ein neues Discourse-Konto läuft im Modus «Mit KI verdichten» (Text, Absendername, Thema, Zeit und Art gehen an den KI-Anbieter); mit «Nur melden» geht nichts an eine KI. Seite «Einstellungen», Bereich «Konten», Plus-Symbol, «Discourse-Forum»; jedes Forum ist ein eigenes Konto. Entfernst du ein Forum in Distill, widerrufst du den Schlüssel selbst im Forum unter Einstellungen > Sicherheit; Distill schreibt nie in dein Forum. Die Schritte, die Meldungen und die Grenzen stehen in [`docs/discourse-setup.md`](docs/discourse-setup.md).
13. **Misskey verbinden (freiwillig):** Distill liest auf einem Misskey-Server deiner Wahl nur, was an dich gerichtet ist (Erwähnungen, Antworten auf deine Notizen, Zitate deiner Notizen, Direktnotizen und Chatnachrichten, die dir jemand einzeln schickt), nur lesend, mit einem Schlüssel, den dein Server selbst ausstellt und der nur die zwei Rechte «Benachrichtigungen lesen» und «Chats durchsuchen» hat. Reaktionen und alles andere werden nicht einmal abgeholt, und Distill markiert nie etwas als gelesen. Du fügst keinen Schlüssel ein (ein solches Feld gibt es mit Absicht nicht): Distill öffnet die Bestätigungsseite deines Servers, du erlaubst dort «Klacks Distill (read-only)» und kommst zurück. Verlangt wird Misskey ab 13.14.0, für den Chat ab 2025.4.0; Forks sind nicht versprochen. Ein neues Misskey-Konto läuft im Modus «Mit KI verdichten» (Text, Absendername, Zeit und Art gehen an den KI-Anbieter); mit «Nur melden» geht nichts an eine KI. Seite «Einstellungen», Bereich «Konten», Plus-Symbol, «Misskey»: Der Dialog fragt nach Server, Name und Modus, zeigt dann das Symbol «Auf deinem Server bestätigen» (öffnet die Bestätigungsseite in einem neuen Tab) und geht von selbst weiter, sobald du bestätigt hast; eine Ablehnung sieht Distill erst, wenn die Zeit (höchstens zehn Minuten) abgelaufen ist. Jeder Server ist ein eigenes Konto. Entfernst du ein Konto in Distill, entfernst du den Zugang selbst in den Misskey-Einstellungen unter den autorisierten Anwendungen («Klacks Distill (read-only)»; wie die Seite bei deinem Server heisst, kann abweichen); auch beim Neu-Verbinden bleibt der alte Zugang dort bestehen, bis du ihn entfernst. Distill schreibt nie auf deinen Server. Die Schritte, die Meldungen und die Grenzen stehen in [`docs/misskey-setup.md`](docs/misskey-setup.md).

**Kanal-Führung.** Nach dem ersten KI-Anbieter öffnet Distill einmal eine Kanal-Führung an der Assistentenleiste: du wählst die Kanäle, Distill öffnet für jeden den passenden Dialog «Konto hinzufügen» und sagt, wo du die Angaben findest. Jederzeit erneut über «Kanal mit Hilfe hinzufügen» unter Einstellungen › Konten. Der Assistent legt nie selbst ein Konto an und sieht keine Zugangsdaten.

**Erledigt und offen halten.** Die Befehle einer Notiz sind Symbole oben rechts in ihrem Kopf; fährst du mit der Maus darüber, nennt ein Hinweis den Befehl. Das Häkchen im Kreis (Hinweis «Erledigt (Taste E oder Entf)») markiert die Notiz als erledigt: Sie verschwindet sofort aus «Offen» und steht unter «Erledigt», und Distill bietet 8 Sekunden lang «Rückgängig» an; das stellt genau den Zustand von vorher wieder her (eine gelesene Notiz steht also wieder unter «Erledigt» mit ihrem Vermerk). Unter «Erledigt» ist das Häkchen grün ausgefüllt; ein Klick darauf (Hinweis «Wieder öffnen») holt die Notiz nach «Offen» zurück; war ihre Nachricht schon gelesen, verschoben oder gelöscht, hält Distill sie dabei auch offen (ausgefüllte Stecknadel), damit sie nicht gleich wieder unter «Erledigt» landet. Auf einer Notiz, die den Fokus hat, sind die Tasten E und Entf dasselbe wie das Häkchen (die Rücktaste nicht). Die Stecknadel (Hinweis «Offen halten») holt eine Notiz mit dem Vermerk «Gelesen», «Verschoben» oder «Gelöscht» nach «Offen» zurück und hält sie offen; ausgefüllt zeigt sie eine Notiz, die du offen hältst, und ein Klick darauf (Hinweis «Nicht mehr offen halten») hebt das auf. Über der Liste wählst du «Offen», «Erledigt» oder «Alle»; die Zahlen daneben gelten für die gewählten Filter, «Filter zurücksetzen» lässt den gewählten Reiter stehen. Die Liste zeigt zuerst nur «Offen». Unter «Erledigt» stehen neben den Notizen, die du erledigt hast, auch die, deren Mail du schon gelesen, aus dem Posteingang verschoben oder gelöscht hast; sie tragen den Vermerk «Gelesen», «Verschoben» oder «Gelöscht» (siehe «Was Distill über gelesene Nachrichten weiss» weiter unten). Nur diese zeigt die Filteroption «Gelesen, verschoben oder gelöscht» (unter «Erledigt» und «Alle»; unter «Offen» gibt es solche Notizen nicht, dort ist sie gesperrt). Bei Slack, Telegram und den anderen Chat-Quellen schaut Distill noch nicht nach. Das Filterfeld trägt rechts ein Trichter-Symbol. Im Filtermenü wählst du unter «Empfangen» zum Beispiel «älter als 7 Tage». Rechts neben dem Reiter «Offen» steht das Symbol mit zwei Häkchen (Hinweis «Alle angezeigten als erledigt markieren (N)», N ist die Zahl des Reiters). Es markiert alle Notizen des Reiters, die zu den gewählten Filtern passen, auf allen Seiten, nicht nur die auf der aktuellen Seite. Vorher fragt Distill nach, zum Beispiel «12 Notizen als erledigt markieren? Du kannst jede einzeln wieder öffnen.», und markiert erst nach «Als erledigt markieren». Solange Distill die Zahl des Reiters noch nicht kennt (die Liste lädt oder eine andere Änderung läuft), bleibt das Symbol gesperrt. Hat sich die Liste inzwischen verändert, markiert Distill nichts, lädt die Liste neu und fragt noch einmal mit der neuen Zahl. Ist die Liste nach dem Neuladen gleich geblieben (gleiche Zahl, gleiche Notizen) und hat nur eine gleichzeitige Änderung gestört, versucht Distill es einmal von selbst, ohne nochmals zu fragen. Kann Distill die neue Zahl nicht lesen, zeigt es nur einen Hinweis, dass sich die Liste geändert hat. Ein gemeinsames Rückgängig gibt es dafür nicht; jede Notiz lässt sich unter «Erledigt» einzeln wieder öffnen. In der Übersicht zählen die Kacheln (Neues, Fristen, wichtigste Notizen, Konten) nur offene Notizen; das Balkendiagramm «Geschriebene Notizen der letzten 14 Tage» zählt alle Notizen, auch erledigte.

**Absender ausblenden.** Kommen von einem Absender Mails, die du in deinem Postfach behalten, aber in Distill nicht sehen willst (zum Beispiel tägliche Jobangebote von LinkedIn), wählst du auf einer Mail-Notiz das Symbol «Solche nicht mehr in Distill». Der Dialog zeigt die Absenderadresse; freiwillig gibst du ein Wort im Betreff an (dann nur Mails mit diesem Wort) und kannst die Notiz gleich erledigen. «Ganze Domain ausblenden» geht auch, aber mit Warnung: dieselbe Firma schickt oft auch echte Nachrichten und Sicherheitshinweise von anderen Adressen; bei einem erkannten Dienst wie LinkedIn oder GitHub geht nur die einzelne Adresse. Ab dem nächsten Abruf wird aus einer solchen Mail keine Notiz, und sie geht nie an die KI (kostet keine Tokens); im Postfach ändert Distill nichts. Die Warnung bei einer gefälschten Mail erscheint immer, auch wenn eine Regel passt. Die Regeln stehen unter «Einstellungen», Karte «Ausgeblendete Absender», mit Zähler, wie viele Mails sie ausgeblendet haben; dort änderst du das Wort im Betreff oder löschst eine Regel. Bestehende Notizen bleiben; das Löschen einer Regel holt früher ausgeblendete Mails nicht zurück (sie sind ja im Postfach). Messenger sind noch nicht dabei.

**Überblick seit deinem letzten Besuch.** Kommst du nach einer Pause zurück (am Morgen, nach dem Mittag), zeigt Distill oben ein Band «Seit deinem letzten Besuch: N neue Notizen». Der Überblick fasst die neuen offenen Notizen wie eine Sekretärin in höchstens sieben Punkten zusammen, Dringendes zuerst, dann nach Absender («Anna fragt, ob der Termin am Freitag steht.»); ein Klick auf einen Punkt (der Pfeil am Ende der Zeile zeigt es an) öffnet die Notizen, nur mit dem Filter auf das Konto dieser Notiz, blättert auf die Seite, auf der sie steht, und hebt ihre Karte hervor, der Lautsprecher liest den Überblick vor, «Alle gesehen» schliesst ihn. Den Satz schreibt die KI im selben Aufruf, der die Notiz schreibt, also ohne zusätzlichen Aufruf; ältere Notizen zeigen ihren Titel. Notizen ohne KI, erledigte und ausgeblendete kommen nie vor. Unter «Einstellungen», Karte «Überblick», schaltest du den Satz aus und stellst ein, nach wie vielen Stunden der Überblick wieder angeboten wird (Standard 3). Jederzeit erreichbar über das Symbol neben dem Titel der Notizen.

**Im Original öffnen.** Das Symbol mit dem Pfeil aus dem Kasten (unten rechts in der Karte, in der Übersicht klein am Ende der Zeile unter «Wichtigste Notizen») öffnet die Nachricht in einem neuen Tab; es steht in jedem Reiter der Notizen und in der Übersicht. Was es öffnet, hängt von der Quelle ab, und der Hinweis am Symbol sagt es:

- **Slack, Telegram:** öffnet die Nachricht in der App im Web. Bei Telegram nur für Nachrichten in einer Supergruppe.
- **Microsoft (Outlook.com, Hotmail, Microsoft 365):** öffnet genau die Mail in Outlook im Web, sobald du beim Postfach (Seite «Einstellungen», Bereich «Konten») das Symbol «Öffnen in Outlook einrichten» benutzt hast; dort steht auch, ob es schon eingerichtet ist, und «neu einrichten», wenn Microsoft die Erlaubnis zurückgezogen hat. Der Dialog zeigt wie bei der Microsoft-Anmeldung einen Code und eine Adresse; zeigt Microsoft beim ersten Durchgang «invalid_request» und «redirect_uri», gibst du denselben Code noch einmal ein. Dafür erteilst du einmal die zusätzliche Erlaubnis «Read user basic mail» (`Mail.ReadBasic`): Sie erlaubt das Lesen der Angaben deiner Mails, nicht des Textes, der Vorschau und der Anhänge; Distill fragt damit nur beim Klick die Web-Adresse dieser einen Mail ab. Outlook markiert die Mail dort als gelesen. Solange das nicht eingerichtet ist (oder neu eingerichtet werden muss), trägt das Symbol ein kleines Zahnrad (Hinweis «Öffnen in Outlook für «Name» einrichten»): ein Klick fragt «Jetzt einrichten», «Später» oder «Nicht mehr fragen» und öffnet nach der Einrichtung gleich diese Mail. Dieselbe Frage kommt am Ende der Anmeldung eines neuen Microsoft-Postfachs. Mit «Nicht mehr fragen» öffnet das Symbol Outlook im Web beim Posteingang (nicht die Mail, ohne weitere Erlaubnis); der Schalter beim Postfach unter «Konten» macht das rückgängig. Es bleiben zwei Anmeldungen, weil ein Versuch mit beiden Erlaubnissen in einer Anmeldung bei Microsoft gescheitert ist und Microsoft ein Token nur für einen Dienst ausstellt (Details: [`docs/microsoft-app-registration.md`](docs/microsoft-app-registration.md)).
- **Bestätigte Dienst-Mails (GitHub, Instagram usw., siehe «Erkannte Dienste in Mails»):** das Symbol öffnet die feste Einstiegsseite des Dienstes, nicht die Mail; daneben steht ein kleines Briefumschlag-Symbol «Mail öffnen», das die Mail öffnet, wie es für den jeweiligen Anbieter in dieser Liste steht. Eine unbestätigte oder als Fälschung erkannte Dienst-Mail öffnet weiter die Mail.
- **Gmail:** öffnet eine Gmail-Suche, deren Ergebnis die Mail ist (ein Klick mehr).
- **GMX, WEB.DE, iCloud:** öffnet nur die Startseite des Postfachs, nicht die Mail.
- **Andere Anbieter (auch Hostpoint, Bluewin):** kein Symbol.

Grenzen: Nur Mails, die nach diesem Update abgeholt wurden, haben einen Link zu Outlook oder Gmail; Distill speichert dafür die Message-ID der Mail (ein Kopfzeilenwert wie der Betreff), sonst nichts über den Link. Eine gelöschte Mail öffnet sich nicht. Bei Firmenkonten kann die IT die Erlaubnis sperren. Der Link öffnet sich im Konto, mit dem der Browser angemeldet ist; ist das ein anderes, zeigt Outlook einen Fehler oder fragt nach der Anmeldung. Die Gmail-Adressform ist von Google nicht dokumentiert. Blockiert dein Browser den neuen Tab, sagt Distill es, und das Symbol wird zu einem Link: ein zweiter Klick öffnet die Mail. Kann Distill die Mail nicht öffnen, nennt ein Hinweis den Grund (zum Beispiel «Microsoft findet diese Mail nicht mehr»).

**Was Distill über gelesene Nachrichten weiss.** Distill schaut nach, ob du eine Nachricht schon gelesen hast. Es markiert nie etwas als gelesen und ändert nichts in deinem Postfach oder Chat. Bei jedem Abruf fragt Distill dein Postfach, nur lesend und in derselben Verbindung, mit der es die neuen Mails holt, ob du die neuen Mails und die Mails der Notizen der letzten 14 Tage schon gelesen oder aus dem Posteingang verschoben hast. Hast du eine Mail gelesen, verschwindet ihre Notiz aus «Offen» und steht unter «Erledigt» mit dem Vermerk «Gelesen»; hast du sie verschoben, mit «Verschoben»; hast du sie gelöscht, mit «Gelöscht». Ob eine Mail, die den Posteingang gerade verlassen hat, gelöscht ist, sieht Distill im Papierkorb nach: im Ordner, den der Mailserver als Papierkorb kennzeichnet (bei Outlook «Gelöschte Elemente», bei Gmail «Papierkorb»), lesend und nach der Message-ID der Mail, höchstens 10 Mails je Abruf (der Rest beim nächsten). Findet Distill sie dort nicht, oder nennt der Mailserver keinen Papierkorb, gilt sie als verschoben, nie als gelöscht. Markierst du die Mail wieder als ungelesen, kommt die Notiz beim nächsten Abruf von selbst nach «Offen» zurück (bei Mails der letzten 14 Tage). Eine Mail, die du in den Posteingang zurückschiebst, bekommt auf dem Mailserver meist eine neue Nummer; ihre alte Notiz bleibt dann «Verschoben», halte sie bei Bedarf offen. Notizen mit einer Aufgabe oder Frist bleiben offen, wenn du die Mail liest oder verschiebst, bis du sie erledigst, längstens bis zur Löschung nach 90 Tagen: Lesen ist nicht Tun. Auf der Notiz steht dann «Gelesen, Aufgabe offen» oder «Gelesen, Frist offen»; hast du die Mail verschoben, «Nicht mehr im Posteingang, Aufgabe offen» oder «Nicht mehr im Posteingang, Frist offen». Löschen ist anders (Entscheid vom 8. Dezember 2026, der die Regel «Lesen ist nicht Tun» nur fürs Löschen ändert): Wer eine Mail löscht, ist damit fertig. Die Notiz einer gelöschten Mail steht deshalb unter «Erledigt» mit «Gelöscht», auch mit Aufgabe oder Frist. Mit der Stecknadel («Offen halten») holst du eine Notiz mit «Gelesen», «Verschoben» oder «Gelöscht» zurück und hältst sie offen; eine offen gehaltene Notiz bleibt offen, auch wenn du die Mail danach löschst.

Der Schalter «Gelesene Notizen automatisch erledigen» steht bei jedem Mail-Konto (Seite «Einstellungen», Bereich «Konten») und ist eingeschaltet. Schaltest du ihn aus, fragt Distill dieses Postfach nichts mehr über gelesene Mails, und keine Notiz dieses Kontos verlässt «Offen» mehr von selbst; schaltest du ihn wieder ein, gilt sofort wieder, was Distill zuletzt wusste.

| Quelle | Was Distill erkennt | Wann |
|---|---|---|
| Mail (auch Microsoft, Gmail, Hostpoint, Bluewin) | gelesen; wieder ungelesen; nicht mehr im Posteingang (verschoben); im Papierkorb (gelöscht) | beim nächsten Abruf |
| Slack, Telegram, Mastodon, Hacker News, Discourse, Misskey, WhatsApp, Signal | noch nichts: die Notizen bleiben offen, bis du sie erledigst | – |

Grenzen:

- Distill merkt erst beim nächsten Abruf, dass du eine Mail gelesen hast, nicht sofort.
- Eine Notiz ohne Aufgabe und Frist verlässt «Offen», sobald die Mail gelesen ist, auch wenn du sie nur überflogen hast. Willst du sie im Blick behalten, halte sie offen.
- Ob eine Mail eine Aufgabe oder eine Frist enthält, entscheidet die KI beim Verdichten; sie kann sich irren, in beide Richtungen.
- «Gelesen» heisst nicht immer, dass du sie gelesen hast: eine Regel im Mailprogramm, ein anderes Programm, die Vorschau auf dem Handy, ein geteiltes Postfach oder eine Stellvertretung können eine Mail als gelesen markieren. Die Notiz wird dadurch nicht gelöscht; du findest sie unter «Erledigt» mit dem Vermerk «Gelesen».
- «Nicht mehr im Posteingang» heisst nicht immer, dass du sie verschoben hast: eine Regel auf dem Server oder eine Aufräumaktion wirkt gleich.
- «Gelöscht» erkennt Distill nur, wenn die Mail direkt aus dem Posteingang im Papierkorb landet. Eine Mail, die du zuerst in einen anderen Ordner verschiebst und später löschst, bleibt «Verschoben»; ebenso eine Mail, die endgültig gelöscht ist (nicht im Papierkorb), und die Notizen, die schon vor diesem Update «Verschoben» waren. Leert eine Regel den Papierkorb sehr schnell, bleibt die Mail «Verschoben».
- Eine Notiz mit «Gelöscht» bleibt «Gelöscht», auch wenn der Mailserver den Ordner neu nummeriert.
- Distill prüft je Postfach und Abruf höchstens 500 Notizen der letzten 14 Tage, die offenen zuerst; ältere Notizen bleiben, wie sie sind.
- Nummeriert der Mailserver den Ordner neu (selten, zum Beispiel nach einem Umzug des Postfachs), vergisst Distill, was es über die bisherigen Mails wusste; deren Notizen sind dann wieder offen.
- Distill liest nur den eingestellten Ordner (normalerweise den Posteingang).
- Gmail: Ob eine archivierte Mail als «Nicht mehr im Posteingang» erkannt wird, ist noch nicht geprüft.

**Nach 90 Tagen wird gelöscht.** Jede Notiz wird 90 Tage, nachdem Distill sie geschrieben hat, gelöscht, auch offene, erledigte, offen gehaltene und solche mit Aufgabe oder Frist. «Erledigt» und «Offen halten» verschieben das nicht. Sobald die 90 Tage um sind, zeigt Distill die Notiz nicht mehr: nicht in der Liste, nicht in den Zahlen, nicht bei «Alle angezeigten als erledigt markieren», und der Link zur Originalnachricht geht nicht mehr. Der nächste Abruf löscht sie dann wirklich. Gelöscht ist gelöscht: Es gibt keinen Papierkorb und kein Zurück. In deinem Postfach, in Slack und in Telegram löscht Distill nie etwas; es löscht nur seine eigenen Notizen.

- **Was mit der Notiz verschwindet:** die Notiz selbst und alles, was Distill zu ihrer Nachricht gespeichert hat (Absender, Betreff, bei Mails die Message-ID, die Distill für den Link zur Originalnachricht braucht).
- **Was bleibt:** Nach dem Löschen bleibt von einer Nachricht nichts, mit drei kleinen Ausnahmen. Mail: Solange das Postfach eine Mail noch einmal liefern könnte, bleibt eine Kennung mit Zeit, ohne Namen, Betreff und Message-ID, damit Distill dieselbe Mail nicht ein zweites Mal zusammenfasst; ein späterer Abruf löscht auch diese Kennung. Chat: Geht die Uhr von Slack oder Telegram gegenüber deinem Computer vor, bleiben Absender und Betreff einer Chat-Nachricht nach dem Löschen der Notiz noch kurz gespeichert, bis die Nachricht selbst älter als 90 Tage ist; dann löscht ein Abruf auch sie. Slack: Die Positionen in Threads, denen Distill folgt, bleiben bei einem ausgeschalteten Slack-Konto stehen, bis du es wieder einschaltest oder entfernst. Ausserdem bleiben die Namen von Chat-Partnern und Gruppen in der Leseposition des Kontos, bis du das Konto entfernst.
- **Alte Chat-Nachrichten:** Chat-Nachrichten (Slack, Telegram), die älter als 90 Tage sind, nimmt Distill nicht mehr auf, auch nicht als Zusammenhang für eine neuere Nachricht. Eine Nachricht, die Distill erst nach mehr als 90 Tagen zum ersten Mal sieht, bekommt keine Notiz. Das gilt immer, auch wenn du das Löschen ausschaltest.
- **Nachrichten ohne Notiz** (abgelegte Massenmails, aufgegebene Nachrichten, Nachrichten, die noch auf die KI warten) löscht Distill 90 Tage, nachdem es sie zum ersten Mal gesehen hat (eine wartende Chat-Nachricht schon, sobald sie selbst älter als 90 Tage ist). Eine Nachricht, die so lange auf die KI gewartet hat, bekommt keine Notiz mehr.
- **Notbremse:** Das Löschen ist ab Werk eingeschaltet. Ausschalten nur im Notfall: `dotnet user-secrets set Distill:NotePurgeEnabled false --project C:\SourceCode\Klacks.Distill\Klacks.Distill.Api`, dann Distill neu starten. Solange es aus ist, löscht Distill nichts und zeigt wieder alle Notizen. Wieder einschalten: `dotnet user-secrets remove Distill:NotePurgeEnabled --project C:\SourceCode\Klacks.Distill\Klacks.Distill.Api`, neu starten; der nächste Abruf löscht dann alles, was inzwischen älter als 90 Tage ist.
- Die Seite «Abruf» zeigt noch nicht an, wie viel ein Lauf gelöscht hat; Distill zählt es aber schon mit.

**Die Adresse.** Distill auf diesem Computer hat genau eine Adresse: `http://127.0.0.1:5080/`. Wer `http://localhost:5080/` eintippt, wird bei jedem Aufruf sofort dorthin weitergeleitet (308, Pfad und Abfrage bleiben; der Browser speichert die Weiterleitung nicht). Der Browser merkt sich die Anmeldung und Einstellungen wie Farbschema, Sprache und die Lage der Assistenten-Leiste je Adresse; dank der Weiterleitung bleiben sie erhalten, egal welche der beiden Adressen du eintippst. Ein Lesezeichen sollte trotzdem `http://127.0.0.1:5080/` tragen. Die Anmeldung endet nach 48 Stunden ohne Nutzung und spätestens 7 Tage nach dem Anmelden; «Abmelden» beendet sie auf diesem Gerät, «Überall abmelden» unter «Mein Profil», «Angemeldete Geräte» auf allen.

**Die Skripte von früher gehen weiter.** `smoke-setup.ps1` und `smoke-run.ps1` funktionieren wie bisher und fragen nach demselben Passwort wie der Browser. Sie sind der Ausweg, wenn sich die Oberfläche einmal nicht bauen lässt: Dann sagt `start-distill.ps1` das deutlich (kein Node.js, keine Internetverbindung, Fehler beim Bauen), startet die API trotzdem und lässt eine schon vorhandene ältere Version der Oberfläche stehen.

**Schalter von `start-distill.ps1`:** `-OhneBrowser` startet ohne den Browser zu öffnen; `-NeuBauen` baut die Oberfläche neu, auch wenn sie aktuell aussieht; `-MicrosoftEinrichten` trägt eine eigene Microsoft-Anwendungs-ID ein oder ersetzt sie (freiwillig, nur für eine eigene Kennung; ohne sie gilt die eingebaute).

**Grenzen, ehrlich gesagt:**

- Distill ist nur auf diesem Computer erreichbar: Die API lauscht nur auf `127.0.0.1`. Vom Handy, vom Tablet oder von einem anderen Rechner aus geht es nicht.
- Nimmst du einen KI-Anbieter in der Cloud, gehen die Inhalte deiner Mails an diesen Anbieter. Von Massenmails gehen nur Absender und Betreff zur Vorprüfung.
- Bei einem Slack-Konto im Modus «Mit KI verdichten» gehen an den KI-Anbieter: der Text der Nachricht, bis zu drei frühere Nachrichten des Gesprächs mit den Namen ihrer Absender, der Name des Absenders, der Zeitpunkt und die Art des Gesprächs, bei Antworten in Threads und Erwähnungen auch der Name des Gesprächs (etwa des Kanals). Im Modus «Nur melden» geht nichts an eine KI. Einzelheiten im Abschnitt «Slack-Konto».
- Telegram-Nachrichten gehen standardmässig nicht an eine KI, auch nicht mit einem eingeschalteten Anbieter: Ein Telegram-Konto beginnt im Modus «Nur melden», und nur du kannst es pro Konto auf «Mit KI verdichten» stellen; dann geht der Text neuer Nachrichten ungeschwärzt an dein KI-Modell (Einzelheiten in [`docs/telegram-setup.md`](docs/telegram-setup.md)). Distill meldet sich bei einem Telegram-Konto als inoffizielles zusätzliches Gerät an; das Risiko und die Einzelheiten stehen im Abschnitt «Telegram verbinden (freiwillig)».
- Über deine Konten sendet Distill nie etwas. Der einzige Sendeweg ist der eigene Benachrichtigungskanal an dich: Wenn du ihn einrichtest, schickt Distill dringende Lagen (eine Frist heute oder morgen, ein Konto mit verlorener Anmeldung, ein aufgebrauchtes KI-Tagesbudget, Abrufe, die seit Stunden scheitern) über einen Telegram-Bot, den du selbst bei BotFather anlegst, als kurze Nachricht mit Zahlen und nie mit Namen, Betreffen oder Texten: nicht nachts (22 bis 7 Uhr, gesammelt am Morgen), höchstens eine Nachricht alle zwei Stunden. Die Glocke oben zeigt dieselben Lagen auch ohne Telegram. Die Schritte stehen in [`docs/owner-notifications-setup.md`](docs/owner-notifications-setup.md).
- Der Assistent (Schnittstelle `/api/assistant/…`, siehe [`docs/api.md`](docs/api.md)) beantwortet Fragen zu Notizen, Abruf, Konten und Tageslimit und kann einige Dinge tun (einen Abruf starten, Notizen erledigen oder offen halten, das Tageslimit, die Notizsprache und das automatische Lesen einstellen), die meisten erst nach deiner Bestätigung auf einer Karte. Er kann nichts senden, nichts löschen, keine Wichtigkeit ändern und kein Konto, Passwort oder KI-Anbieter anfassen. An das Modell gehen nur Notizen (mit Absender und Betreff, nie der Mailtext) von Konten im Modus «Mit KI verdichten». Bei einem Cloud-Modell ersetzt Distill (ohne Schalter, nicht abschaltbar) Namen von Absendern, Mailadressen, Telefonnummern, Links, IBAN und Referenznummern durch Platzhalter und setzt sie lokal wieder ein; Namen, die nur im Text einer Notiz stehen, bleiben lesbar, und bei einem Modell im eigenen Netz wird nicht maskiert. Der Verlauf bleibt 30 Tage im Klartext in der Datenbank und lässt sich löschen. Die Verdichtung der Mails selbst geht weiterhin unmaskiert an das Modell.
- Externe KI-Werkzeuge (MCP, zum Beispiel Claude Code oder Claude Desktop) sind aus, bis du sie auf der Seite «Einstellungen» einschaltest. Sie lesen nur, mit einem eigenen Schlüssel pro Werkzeug (90 Tage gültig, nur beim Anlegen sichtbar, jederzeit widerrufbar). Standardmässig sehen sie Platzhalter wie NAME-0001 statt echter Namen; nur wenn du einen Schlüssel ausdrücklich als «Echte Daten» anlegst, sieht das Werkzeug echte Namen, Adressen und Telefonnummern, und die Daten gehen dann an den Anbieter dieses Werkzeugs. Die Schritte stehen in [`docs/mcp-setup.md`](docs/mcp-setup.md).
- Die Oberfläche speichert im Browser nur neun unwichtige Einstellungen (Sprache, Farbschema, bis wann du die Notizen schon gesehen hast, das gewählte Mikrofon, die Sprechpause, den Schalter fürs Unterbrechen beim Sprechen, die Lage der Assistentenleiste, eine Markierung, dass die Notizsprache mit der Oberflächensprache abgeglichen wurde, und welche Begrüssung zuletzt kam), nie ein Passwort, nie eine Notiz und nie einen Schlüssel, auch nicht den eines externen KI-Werkzeugs.
- Die Oberfläche ist gebaut, mit automatischen Tests geprüft und von einem KI-Agenten einmal im Browser durchgeklickt (mit Testdaten, ohne echtes Postfach und ohne echten KI-Anbieter), aber noch nicht von einem Menschen. Was dir auffällt, ist willkommen.

Für Entwickler: `npm start` im Ordner `Klacks.Distill.Ui` startet eine Entwicklungsversion unter `http://localhost:4200`, die Aufrufe an die laufende API weiterreicht; Einzelheiten und die Liste fremden Codes in `Klacks.Distill.Ui/README.md`.

## Erster Probelauf

Du brauchst zwei PowerShell-7-Fenster (`pwsh`). Die Datenbank `distill` auf `localhost:5434` muss laufen.

1. **Fenster 1, die API starten und offen lassen:**
   `pwsh -File C:\SourceCode\Klacks.Distill\scripts\start-distill.ps1`
   Der automatische Abruf ist eingeschaltet (alle 15 Minuten; gleich nach dem Start läuft ein Abruf). Schalter und Takt (5 bis 1440 Minuten) stellst du in der Weboberfläche ein (Einstellungen, Karte «Automatisch abrufen»); sie gelten ohne Neustart. Warte auf "Now listening on". Beenden mit Strg+C.
   Das Skript baut vorher bei Bedarf die Weboberfläche und öffnet den Browser; mit `-OhneBrowser` öffnet es ihn nicht, mit `-NeuBauen` baut es die Oberfläche neu (Abschnitt «Weboberfläche»).
   Die Anmeldung bei Microsoft ist eingebaut; das Skript fragt nie nach einer Microsoft-Anwendungs-ID (Einstellung
   `MicrosoftSignIn:ClientId`). Nur für eine eigene Kennung: `start-distill.ps1 -MicrosoftEinrichten`; ist schon eine ID
   gespeichert, fragt es zuerst, ob es sie ersetzen soll (Enter = behalten). Im Browser geht dasselbe unter Einstellungen ›
   Konten › «Erweitert», ohne Neustart.
   Eine ältere Fassung des Skripts hat in den User Secrets des Api-Projekts `Distill:PollingEnabled = false` gespeichert; das Skript entfernt diese Einstellung beim Start. Wer den automatischen Abruf für die ganze Installation abschalten will (zum Beispiel ein Betreiber), setzt `Distill:PollingEnabled` auf `false`; die Weboberfläche sagt dann, dass er durch die Konfiguration des Servers ausgeschaltet ist. Beim Probelauf mit `smoke-run.ps1` kann ein Abruf der Automatik schon laufen; das Skript meldet das und du startest es nach dessen Ende noch einmal.
2. **Fenster 2, einrichten:**
   Statt der Skripte kannst du alles in der Weboberfläche einrichten (Abschnitt «Weboberfläche»); die Skripte bleiben als Weg ohne Browser.
   `pwsh -File C:\SourceCode\Klacks.Distill\scripts\smoke-setup.ps1`
   Beim allerersten Mal legst du hier das Distill-Passwort fest (12 bis 128 Zeichen, zweimal eingeben, die Eingabe bleibt unsichtbar).
   Danach fragt jedes Skript beim Start einmal danach; die Anmeldung gilt nur, solange das Skript läuft, und wird nirgends gespeichert.
   Nach fünf falschen Passwörtern nimmt Distill fünf Minuten lang keine Anmeldung an.
   Dann fragt es dich nach: KI-Anbieter (Nummer), API-Schlüssel (unsichtbar), Modell-ID und Anzeigename, dann je Postfach den Namen
   (zum Beispiel "Privat" oder "Firma") und die E-Mail-Adresse. Bei einer Adresse von Outlook.com, Hotmail, Live oder MSN (auch mit Länderendung,
   etwa `outlook.de` oder `hotmail.co.uk`) schlägt es die Microsoft-Anmeldung vor (Enter = ja); bei jeder anderen Adresse fragt es, ob das Postfach bei
   Microsoft 365 / Exchange Online liegt (Enter = nein, denn man sieht es einer Firmenadresse nicht an). Die Microsoft-Anmeldung steht im Abschnitt
   "Microsoft-Postfach" weiter unten. Für den Weg mit Passwort fragt es dann den IMAP-Server, SSL ja/nein, Port, Benutzernamen und das Passwort (unsichtbar).
   Den IMAP-Server schlägt das Skript aus der E-Mail-Adresse vor: Es schlägt nur die Domain (den Teil nach dem @) bei deinem DNS-Server nach
   (MX- und SRV-Eintrag `_imaps._tcp`), probiert die Kandidaten (SRV-Ziel, MX-Rechner mit `imap` als erstem Namensteil, `imap.<domain>`,
   `mail.<domain>`) mit einer kurzen, leeren Verbindung auf Port 993 und bietet den ersten erreichbaren an (Enter = übernehmen). Du kannst
   immer einen anderen Servernamen eintippen; ein Name mit `@`, `://`, `/`, Leerzeichen oder `:` wird abgelehnt. Als Benutzername wird die
   E-Mail-Adresse vorgeschlagen.
   Du kannst es jederzeit wiederholen. Der gewählte KI-Anbieter erhält den Text deiner Mails.
   Jedes neue Postfach wird sofort getestet (Anmeldung und Ordner INBOX, nur lesend, ohne eine Mail zu lesen). Du siehst pro Ergebnis
   einen eigenen Satz: verbunden, Anmeldung abgelehnt, Server nicht erreichbar, verschlüsselte Verbindung fehlgeschlagen,
   Ordner nicht gefunden, anderer Fehler, und bei Microsoft-Postfächern zusätzlich neue Anmeldung nötig, Microsoft-Anmeldung nicht
   eingerichtet und Anmeldedienst von Microsoft nicht erreichbar. Schlägt der Test fehl, bietet das Skript an, das Postfach zu löschen und die Angaben
   noch einmal einzugeben. Mit "Weiteres Postfach hinzufügen?" legst du mehrere Postfächer in einer Sitzung an. Vorhandene Postfächer
   kannst du im selben Skript testen, bei Microsoft neu anmelden oder löschen; ein Löschen entfernt nur das Postfach, seine Notizen und Verweise in Distill, auf dem
   Mailserver ändert sich nichts. Am Ende listet das Skript alle Postfächer mit ihrem Testergebnis.
3. **Fenster 2, der Lauf:**
   `pwsh -File C:\SourceCode\Klacks.Distill\scripts\smoke-run.ps1`
   Fragt zuerst nach dem Distill-Passwort. Dann fragt es einmal nach Bestätigung (sie nennt die Zahl der aktivierten Postfächer und dass pro Postfach höchstens 50 Mails der letzten
   7 Tage gelesen werden), liest dann alle aktivierten Postfächer und zeigt Zähler, Notizen und aufgegebene Mails auf dem Bildschirm,
   jeweils mit dem Namen des Postfachs. Die Notizen-Tabelle hat eine Spalte "Art" (Anfrage, Antwort, Meldung); ein Abschnitt "Als Massenmail
   abgelegt" listet die Massenmails mit "Geprüft" ja/nein/"wichtig, wartet" (ja = erledigt: meist als unwichtig beurteilt, seltener nach drei Versuchen ohne brauchbare
   Antwort aufgegeben oder nicht mehr im Postfach; nein = wird von einem späteren Lauf nachgeprüft; "wichtig, wartet" = als wichtig beurteilt, aber
   noch nicht zusammengefasst, ein späterer Lauf holt und fasst sie ohne neue Vorprüfung zusammen). Es schreibt nichts auf die Platte. Nur der letzte Block ("zum Weitergeben geeignet") enthält
   keine Mail-Inhalte; alles darüber ist privat. Brauchen Microsoft-Postfächer eine neue Anmeldung, nennt der Lauf sie vorab und überspringt sie
   (sind es alle, bricht er ab). Er nennt die Zähler des Laufs (auch "Massen, wichtig", "Massen, ungeprüft" und die vier Zähler der
   Nachprüfung: "Massen, nachgeprüft", "Nachgeprüft, wichtig", "Massen, aufgegeben", "Massen, verschwunden"), die Zahl der
   Notizen je Art und je Wichtigkeit und je Postfach nur Zahlen und Merkmale (Anmeldeart Microsoft oder Passwort, ob eine neue Anmeldung nötig ist,
   Notizen, aufgegebene Mails, letzter Fehlertyp) unter dem Anzeigenamen. Wähle also Anzeigenamen, die du weitergeben darfst.

Jeder Aufruf der API ausser `GET /api/session` braucht die Anmeldung; ohne sie antwortet die API mit 401 (Einzelheiten: `docs/api.md`).
Jede Anmeldung ist eine eigene Sitzung auf dem Server (ein Gerät, ein Browser). Abmelden beendet nur die Sitzung dieses Browsers; ein kopierter
Anmelde-Cookie nützt danach nichts mehr. Unter «Mein Profil», «Angemeldete Geräte» siehst du alle Sitzungen (Gerät, Browser, Anmeldung,
zuletzt benutzt, Adresse) und beendest einzelne oder alle («Überall abmelden»). Ein Passwortwechsel beendet alle anderen Sitzungen. Die
Skripte melden sich am Ende ab (auch nach einem Abbruch): Ein Skriptlauf ist nur während des Laufs ein eigenes Gerät in der Liste und
wirft deinen Browser nicht hinaus. Höchstens 10 Sitzungen gelten gleichzeitig; eine elfte beendet die am längsten unbenutzte.
Eine Sitzung endet durch Abmelden, «Überall abmelden», einen Passwortwechsel (die anderen), `reset-password.ps1`, nach 48 Stunden ohne
Nutzung oder spätestens 7 Tage nach dem Anmelden; danach meldest du dich einmal neu an. Nach diesem Update ist jede ältere Anmeldung einmal
ungültig.
Falsche Passwörter bremsen die Anmeldung, und die Bremse übersteht einen Neustart: Nach 5 falschen Passwörtern von einer Adresse ist diese
Adresse 15 Minuten gesperrt (auch mit dem richtigen Passwort); nach 10 falschen Passwörtern innerhalb von 24 Stunden von irgendwoher ist die
Anmeldung mit Passwort für alle 15 Minuten gesperrt. Nur im Internet-Modus sperrt danach jedes weitere falsche Passwort sofort wieder,
jedes Mal doppelt so lang, höchstens 24 Stunden, bis du dich erfolgreich anmeldest oder `reset-password.ps1` die Sperre aufhebt. Der Passwortwechsel hat pro Sitzung
eine eigene Bremse (5 falsche aktuelle Passwörter, 15 Minuten); eine von aussen gesperrte Anmeldung hindert dich also nie daran, angemeldet
dein Passwort zu wechseln. Unter «Mein Profil», «Sicherheit: Anmeldungen» siehst du die letzten Schritte (Anmeldungen, auch die
misslungenen, Einrichtung, Passwortwechsel, Abmeldungen, Sperren) mit Zeit, Adresse, Gerät und Browser; sie bleiben 180 Tage gespeichert,
ohne Passwort und ohne Cookie. Versuche, die während einer Sperre abgewiesen werden, stehen nicht einzeln darin.
**Authenticator-App und Wiederherstellungscodes:** Unter «Mein Profil», «Authenticator-App» verbindest du eine App für zeitbasierte
Codes (zum Beispiel Google Authenticator, Microsoft Authenticator, Aegis, 2FAS): QR-Code scannen oder Schlüssel abtippen, einen Code
eingeben. Danach zeigt Distill einmal 10 Wiederherstellungscodes; bewahre sie getrennt vom Handy auf (kopieren oder als Textdatei
herunterladen). Ab dann fragt die Anmeldung nach Passwort und Code; ohne Handy nimmst du einen Wiederherstellungscode, jeder gilt einmal.
Im lokalen Modus ist die App freiwillig und lässt sich wieder entfernen; im Internet-Modus wählst du bei der Einrichtung nach dem
Passwort einen zweiten Weg: einen Passkey (empfohlen) oder die App. Den anderen kannst du später unter «Mein Profil» dazunehmen; die
Wiederherstellungscodes bekommst du bei beiden Wegen. Das Verbinden einer App
beendet alle anderen Sitzungen. Änderungen an Passwort, App, Codes, Sitzungen, MCP-Schlüsseln und Benachrichtigungen brauchen eine
Anmeldung aus den letzten 15 Minuten; sonst fragt Distill einmal nach Passwort (und Code) und du bleibst angemeldet.
**Passkeys (nur Internet-Modus):** Unter «Mein Profil», «Passkeys» legst du Passkeys an (Fingerabdruck, Gesicht oder Geräte-PIN,
zum Beispiel auf Handy, Laptop oder einem Sicherheitsschlüssel); Windows oder der Browser öffnet dafür ein eigenes Fenster, auf einem
PC ohne Fingerabdruck-Leser geht es auch mit dem Handy per QR-Code. Hast du keine App verbunden, lässt sich der letzte Passkey nicht
entfernen. Danach meldest du
dich mit «Mit Passkey anmelden» ohne Passwort an, und ein Passkey bestätigt geschützte Änderungen. Ein gesperrter Passwortweg sperrt
Passkeys nie. Nur nach einer Bestätigung mit Passkey hebt «Alle Sperren aufheben» jede Sperre der Anmeldebremse auf, nicht in einer
Sitzung, die mit einem Wiederherstellungscode geöffnet wurde. Passwort plus Wiederherstellungscode sind trotzdem voller Zugang
(App ersetzen, Passkey anlegen): halte beides geheim; jede Anmeldung steht im Protokoll. Ein Passkey gehört zum Hostnamen des Servers; ändert sich die Adresse,
legst du ihn neu an. Entfernen eines Passkeys beendet alle anderen Sitzungen.
Die API liefert unter `http://127.0.0.1:5080/` auch die Weboberfläche aus, sobald sie gebaut ist: Ihr Build liegt im Ordner
`Klacks.Distill.Api\wwwroot` (anderer Ordner: Einstellung `Ui:RootPath`; ohne `index.html` darin gibt es nur die API; ein Ordner, der den
Programmordner ist oder einschliesst oder Konfigurationsdateien `appsettings*.json` enthält, wird nie ausgeliefert). Die Dateien der Oberfläche
kommen ohne Anmeldung, alles unter `/api` nur mit ihr. Nur `localhost` und `127.0.0.1` werden als Adresse angenommen (Einstellung `AllowedHosts`),
damit eine fremde Webseite Distill nicht über einen anderen Namen ansprechen kann; `localhost` wird dabei mit 308 auf die eigene Adresse aus `urls` weitergeleitet. Der Schutz gegen fremde Webseiten (Header `X-Distill-Request: 1`, kein Aufruf von einer fremden Seite) gilt für
`/api` und für jeden Schreibaufruf, damit sich die Oberfläche auch über einen Link aus einer Mail öffnen lässt. Der Ordner `wwwroot` ist nicht im Git.
Die API kennt dafür zwei Aufrufe mehr: `POST /api/source-accounts/{id}/test` (Antwort: `ok`, `kind` und `messageCount`; `kind` ist
`Connected`, `AuthenticationFailed`, `ServerUnreachable`, `TlsFailed`, `FolderNotFound`, `Failed`, `SignInRequired`,
`SignInNotConfigured`, `SignInServiceUnreachable`, `SignInAppRejected`, `HostNotAllowed` (nur auf einem Server, also im Internetmodus: der Mailserver liegt in einem privaten Netz oder auf dem Server selbst und seine Adresse ist nicht freigegeben; Freigabe in den Einstellungen, Bereich «Konten», Karte «Freigegebene private Ziele»), `SlackMissingScope`, `SlackRateLimited`, `TelegramFloodWait` oder `TelegramUnreachable`, nie ein Text vom Server) und `DELETE /api/source-accounts/{id}` (204, oder 404 bei
unbekannter Id; bei einem Telegram-Konto bittet es Telegram vorher einmal, seine eigene Anmeldung zu beenden, und meldet im Header `X-Distill-Remote-Logout`, ob das geklappt hat). Aufzählungen erscheinen in der API als Text, nicht als Zahl.
`POST /api/mailbox-settings/proposal` schlägt zu einer Mail-Adresse den Weg vor: Microsoft-Anmeldung (Outlook.com, Hotmail, Live, MSN), einen bekannten Anbieter aus einer eingebauten Liste (`docs/mailbox-providers.md`, mit Quelle und Datum je Eintrag) oder geraten `imap.<domain>` auf Port 993. Distill fragt dafür niemanden im Internet; ob ein Firmenpostfach bei Microsoft 365 liegt, sieht man der Adresse nicht an.
`POST /api/source-accounts` legt kein zweites Passwort-Postfach für denselben Server und denselben Benutzernamen an (Gross- und Kleinschreibung und
Leerzeichen am Rand zählen nicht; Antwort 422): sonst würde jede Mail doppelt gelesen. Ein Microsoft-Postfach auf demselben Server zählt mit. Prüfen und
Speichern laufen hinter einer gemeinsamen Sperre (auch beim Anlegen über die Microsoft-Anmeldung): Kommen zwei gleiche Aufrufe im selben Moment an,
wird genau ein Postfach gespeichert und der andere Aufruf bekommt 422. Die Sperre gilt innerhalb des laufenden Distill-Prozesses; einen eindeutigen
Index in der Datenbank gibt es noch nicht (er folgt mit der Auslieferung). Das Passwort eines Passwort-Postfachs änderst du mit `PUT /api/source-accounts/{id}/password` (Body `password`, 1 bis 800 Zeichen, nie
gekürzt, nie im Protokoll; Antwort 204, 404 bei unbekannter Id, 409 bei einem Microsoft-, Slack- oder Telegram-Konto, 400 bei ungültiger Eingabe). Distill testet die Verbindung
dabei nicht und lässt den letzten Fehler des Postfachs stehen; den Test rufst du danach selbst auf (`POST /api/source-accounts/{id}/test`).
`GET /api/notes` liefert die Notizen seitenweise (`items`, `totalCount`, `page`, `pageSize`; höchstens 100 je Seite), standardmässig nur die offenen
und die wichtigsten zuerst; Filter `state` (`Open` ist der Standard, dazu `Done` (erledigte und gelesene, verschobene oder gelöschte), `SteppedBack` (nur gelesene, verschobene oder gelöschte), `All`), `minImportance`, `kind`, `accountId`, `hasDeadline`,
`receivedBefore`, Sortierung `sort=Received` für die neuesten zuerst. Die Zahlen je Zustand liefert `GET /api/notes/counts`; erledigt oder offen gehalten
wird eine Notiz mit den Routen unter `/api/notes/{messageRefId}/done` und `/kept-open`. Alle Einzelheiten stehen in `docs/api.md`.
`GET /api/messages/bulk` listet die als Massenmail abgelegten Mails (neueste zuerst, seitenweise wie die Notizen, höchstens 100 je Seite; mit
`waitingOnly=true` nur die als wichtig beurteilten, noch wartenden) mit Absender, Betreff, `preChecked`
(ist die Mail erledigt, also als unwichtig beurteilt, aufgegeben oder nicht mehr im Postfach?) und `promoted` (als wichtig beurteilt,
wartet noch auf die Zusammenfassung; `preChecked` ist dann false); `GET /api/messages/failed` listet die aufgegebenen Mails, ebenfalls seitenweise (neueste zuerst, höchstens 100 je Seite).
`POST /api/pipeline/start` startet einen Lauf im Hintergrund (Antwort 202 sofort; 409, wenn schon einer läuft, auch einer der automatischen Abfrage);
der Lauf bricht nicht ab, wenn du die Seite verlässt, sondern erst beim Beenden von Distill (er gilt dann als abgebrochen). `GET /api/pipeline/status` zeigt,
ob gerade ein Lauf läuft (`running`: genau dann, wenn ein neuer Start abgelehnt würde), und den letzten Lauf mit Ausgang (`Completed`, `Failed`,
`Cancelled`) und Zählern; nach einem Neustart von Distill ist der letzte Lauf unbekannt (`lastPass` ist null), bis der nächste Lauf zu Ende ist. Ein
misslungener Lauf nennt im Protokoll nur den Fehlertyp, nie einen Text. `POST /api/pipeline/run` bleibt für die Skripte und wartet, bis der Lauf zu Ende ist.

## Erkannte Dienste in Mails (GitHub, Facebook, Instagram, LinkedIn, Reddit, Discord, TikTok, Snapchat, Quora, Pinterest, Tumblr, Teams)

Distill erkennt Mails von GitHub, Facebook, Instagram, LinkedIn, Reddit, Discord, TikTok, Snapchat, Quora, Pinterest, Tumblr und
Teams (Microsoft) mit einer festen Regel, nicht mit KI. Das Beispiel unten nennt GitHub; für die anderen elf gilt dasselbe. Massgebend
ist nur das Prüfergebnis, das dein eigener Mailanbieter in die Mail geschrieben hat.

- Bestätigt dein Anbieter, dass die Mail von GitHub kommt, merkt sich Distill das bei der Notiz. Benachrichtigungen von GitHub
  werden dann nie als Massenmail abgelegt.
- Sagt dein Anbieter, dass die Mail nur so tut, als käme sie von GitHub, schreibt Distill ohne KI eine Warnung: «Betrugsversuch:
  Jemand gibt sich als GitHub aus.» Diese Notiz hat nie einen Knopf zum Öffnen.
- Gibt es kein brauchbares Prüfergebnis, wird die Mail wie jede andere Mail behandelt.

Die Warnung erwischt nur plumpe Fälschungen. Wer die Regel kennt, kann seine gefälschte Mail zu einer normalen Notiz machen (zum
Beispiel mit einer kaputten GitHub-Signatur oder einem fremden Weiterleitungsstempel), aber nie zu einer Notiz mit dem Hinweis
«GitHub». Eine Mail, die Distill als Fälschung erkannt hat, bekommt nie einen Knopf zum Öffnen. Der Hinweis «GitHub» heisst nur:
Die Mail kommt wirklich von GitHub. Ob ihr Inhalt vertrauenswürdig ist, sagt er nicht.

Die elf Dienste ausser GitHub erkennt Distill zusätzlich an der Absenderadresse (zum Beispiel `linkedin.com`, `facebookmail.com`,
`discord.com` oder `teams.mail.microsoft`). Solche Mails werden immer zu einer Notiz und kommen nie in die Vorprüfung auf
Massenmail, auch Werbung und Hinweise dieser Dienste. Das gilt nur, wenn die Mail genau einen Absender nennt. Die Absenderadresse
allein beweist nichts: Die Zuordnung richtet sich nur nach dem angegebenen Absender. Eine gefälschte Mail, die zum Beispiel einen
Facebook-Absender vorgibt, wird deshalb ebenfalls zur Notiz, statt in die Vorprüfung auf Massenmail zu gehen. Die Betrugswarnung
erscheint nur bei einer erkannten Fälschung, und das geht erst, wenn das Prüfergebnis deines Mailanbieters ausgewertet wird (siehe
unten). Die Weboberfläche zeigt bei Mails noch keinen Dienstnamen an.

Noch ist kein Mailanbieter freigeschaltet: Jeder Anbieter wird erst nach einer gemeinsamen, nur lesenden Prüfung echter Mails
aufgenommen, die du selbst aus deinem Postfach exportierst; die Mails verlassen deinen Rechner dabei nicht. Bis dahin beurteilt
Distill keine Mail: Mails der elf Dienste mit erkannter Absenderadresse sind normale Notizen; Mails von GitHub ebenfalls, ausser sie
tragen Kennzeichen einer Massenmail (zum Beispiel einen Abmeldelink), dann entscheidet die Vorprüfung auf Massenmail. Wie viele
Mails einen dieser Dienste nennen, steht in den Zählern des Laufs (`serviceUnverified`); die Weboberfläche zeigt diese Zahl noch
nicht.

## Kanal-Tresor (Browser-Erweiterung)

Der Kanal-Tresor bewahrt die Web-Anmeldungen der Dienste auf, deren Nachrichten Distill zeigt (GitHub, Instagram, Slack und weitere),
verschlüsselt mit einem eigenen Tresor-Passwort in der Browser-Erweiterung «Distill Kanal-Tresor» (Chrome oder Edge am PC). Ein Klick auf
«Öffnen» in einer Notiz öffnet den Dienst und füllt das Anmeldeformular einmal aus; auf «Anmelden» klickst du selbst. Distill speichert
nur Verschlüsseltes und kann keine Anmeldung lesen; vergisst du das Tresor-Passwort, ist der Tresor verloren. Die Erweiterung gehört zum
Quellcode (Ordner `Klacks.Distill.Extension`, ohne Store). Einrichtung, Alltag, Grenzen und Risiken:
[`docs/channel-vault.md`](docs/channel-vault.md); Bau und Aufbau der Erweiterung:
[`Klacks.Distill.Extension/README.md`](Klacks.Distill.Extension/README.md); die Routen stehen in [`docs/api.md`](docs/api.md).

## Passwort vergessen

`pwsh -File C:\SourceCode\Klacks.Distill\scripts\reset-password.ps1`

Das Skript entfernt das Distill-Konto direkt in der Datenbank `distill` (es fragt vorher nach), zusammen mit der Verbindung zur
Authenticator-App, den Wiederherstellungscodes und allen Passkeys; so kommst du auch ohne Handy und ohne Code wieder hinein. Danach legst du im Browser oder mit
`smoke-setup.ps1` ein neues Passwort fest. Postfächer, Notizen, abgelegte Mails, KI-Schlüssel und Einstellungen bleiben unverändert;
wer gerade angemeldet ist, ist sofort abgemeldet, und alle Sperren nach falschen Passwörtern sind aufgehoben (das Anmeldeprotokoll
bekommt dazu einen Eintrag und bleibt sonst stehen). Wer auf die Datenbank dieses Rechners zugreifen kann, kann Distill also übernehmen:
schütze den Rechner entsprechend. Mit `-Pruefen` prüft das Skript nur die Verbindung und ändert nichts.

## Betrieb im Internet (in Vorbereitung)

Standard ist der lokale Modus: Distill läuft auf deinem Rechner unter `http://127.0.0.1:5080`, daran ändert sich nichts. Für einen
eigenen Server hinter einem Reverse Proxy (HTTPS) gibt es den Internet-Modus. Es gibt zwei Wege:

- **Eigener Server, native Installation (der Weg für eine Person):** Distill, Klacks.Stt, PostgreSQL und Caddy laufen als
  systemd-Dienste auf einem Ubuntu-26.04-Server, ohne Docker. Der Server baut nie selbst. `deploy/server-setup.sh` richtet ihn
  einmal ein, danach baut `deploy/deploy.ps1` auf deinem PC (PowerShell 7) ein Release und spielt es ein. Das Release enthält
  den WhatsApp-Helfer, die Spracherkennung und den Signal-Helfer aus dem gepinnten GitHub-Release; dafür braucht der PC ein
  angemeldetes `gh`. Caddy erreicht Distill über einen Unix-Socket, deshalb gibt es dort kein `TrustedProxyNetwork`. Alle Schritte,
  Sicherungen und das Zurückrollen stehen in [`docs/deployment.md`](docs/deployment.md). Ein älterer Server braucht nach einem
  Update von `deploy/` einmal `bash deploy/server-setup.sh <host>`; das Skript überschreibt kein Geheimnis.
- **Docker (für Firmen):** Distill und Caddy in Containern hinter einem eigenen Proxy-Netz, mit der Konfiguration unten.

Der Internet-Modus ist noch nicht für die Öffentlichkeit freigegeben:
Dort meldest du dich nie mit dem Passwort allein an, sondern mit Passkey oder mit Passwort und dem Code einer Authenticator-App (oder einem Wiederherstellungscode), aber
jemand Fremdes kann die Anmeldung mit Passwort sperren (auch mit App-Code oder Wiederherstellungscode); an der Sperre vorbei kommst du nur mit einem Passkey, der eine eigene
Bremse hat. **Stell den Internet-Modus bis zum Gate L7 nicht
öffentlich ins Netz:** Der Proxy lässt nur deine eigene Adresse durch, und Distill schreibt das beim Start als Warnung ins Log.
Die Konfiguration im Docker-Betrieb (Umgebungsvariablen mit `__` statt `:`; die native Installation setzt sie selbst, ohne
`TrustedProxyNetwork`):

```text
Distill__Deployment__Mode=Internet
Distill__Deployment__PublicOrigin=https://distill.klacks-software.ch
Distill__Deployment__TrustedProxyNetwork=172.30.0.0/24
```

Fehlt eine Angabe oder ist sie unsicher (keine https-Adresse, kein Proxy-Netz, ein zu weites Netz, ein abweichendes
`AllowedHosts`, ein Proxy-Netz ausserhalb der privaten Bereiche, `localhost` oder ein Name ohne Punkt als Adresse), startet Distill
nicht und nennt im Log, was fehlt. Für das Proxy-Netz empfiehlt sich ein eigenes Docker-Netz (`/24`), in dem nur Caddy und die
Api hängen. Bei der Ersteinrichtung verlangt Distill im Internet-Modus einen
Einrichtungscode. Er steht nur in der Datei `setup-code.txt` im Datenordner neben dem Schlüsselbund (nur für das Serverkonto
lesbar; nimm sie von Backups aus), nie im Log. Auf dem Linux-Server zeigt die Installation am Ende einen Einrichtungslink
(`https://<host>/setup#code=…`), der den Code schon enthält; `sudo distill-setup-link` zeigt ihn erneut. Ohne Link fragt die
Einrichtungsseite nach dem Code; mit Link prüft sie ihn still und geht gleich zum Passwort. Im Docker-Betrieb gibt es `distill-setup-link` nicht: Dort liest du den Code aus
`setup-code.txt` im Daten-Volume und tippst ihn auf der Einrichtungsseite ein. Der Code bleibt bis zur Einrichtung derselbe, auch über einen Neustart, höchstens aber 7 Tage; danach oder nach `distill-reset-owner --confirm` gibt es einen neuen, und `sudo distill-setup-link` zeigt den aktuellen Link. Nach sechs falschen Codes ist die Einrichtung 15 Minuten gesperrt, danach geht
es wieder. Danach wählst du im selben Ablauf den zweiten Weg: einen Passkey (empfohlen) oder die Authenticator-App (QR-Code, ein Code);
kann der Browser keine Passkeys, bleibt nur die App. Zum Schluss zeigt Distill einmal die
Wiederherstellungscodes. Nach der Einrichtung wird die Datei gelöscht. Ein Server im Internet-Modus,
dessen Konto weder eine Authenticator-App noch einen Passkey hat, startet nicht; setze das Konto dort mit `reset-password.ps1` zurück und richte
es mit dem neuen Einrichtungscode neu ein. Externe KI-Werkzeuge (MCP) sind im Internet-Modus ausgeschaltet, bis ihre eigene Anmeldung über das Internet gebaut
ist. Alle Schlüssel und Antworten stehen in [`docs/api.md`](docs/api.md), Abschnitt «Deployment mode».

## Microsoft-Postfach (Outlook.com, Hotmail, Live, Microsoft 365)

**Stand: gebaut und mit Test-Attrappen geprüft; am 2026-11-27 einmal gegen das echte Microsoft gelaufen.** Kein automatischer Test spricht mit
Microsoft. Beim ersten echten Durchlauf (ein persönliches hotmail.com-Konto, das schon ein Verzeichnis besass, kein Azure-Abonnement) liefen
die Registrierung im Portal, die Anmeldung per Gerätecode über die Weboberfläche und die Verbindungsprüfung des Postfachs durch; was genau
gesehen wurde, steht in [`docs/microsoft-app-registration.md`](docs/microsoft-app-registration.md). Ein einzelner Durchlauf mit einem Konto
beweist nichts über andere Konten, über Microsoft 365 oder über neu angelegte Verzeichnisse: Dort bleibt jede Aussage eine Erwartung. Der
Passwort-Weg ist davon nicht betroffen.

**Was es ist.** Für Microsoft-Postfächer meldet sich Distill nicht mit einem Passwort an, sondern über Microsofts OAuth2 (IMAP mit
XOAUTH2). Du gibst auf einer Seite von Microsoft einen Code ein und erlaubst den Zugriff; Distill sieht dein Passwort nie. Gelesen
wird bei `outlook.office365.com`, Port 993, nur der Ordner INBOX, nur lesend. Beantragt werden die Berechtigungen
`https://outlook.office.com/IMAP.AccessAsUser.All` und `offline_access`. Achtung: Diese Berechtigung ist bei Microsoft nicht auf
Lesen beschränkt. Dass Distill nur liest, sichert Distill selbst (Ordner nur lesend geöffnet, kein Code zum Senden oder Ändern, ein
Test prüft das), nicht Microsoft.

**Einrichtung** (ausführlich, mit allem, was noch zu prüfen ist: [`docs/microsoft-app-registration.md`](docs/microsoft-app-registration.md)):

1. Nichts zu tun: Die Anmeldung bei Microsoft ist eingebaut, Distill liefert die Anwendungs-ID seiner eigenen Registrierung
   «Klacks Distill» mit. Der Rest dieses Punkts gilt nur für eine eigene Kennung (freiwillig): die Anwendung bei Microsoft
   registrieren; das ergibt die Anwendungs-ID (kein Geheimnis). Die Registrierung braucht ein Verzeichnis (Microsoft Entra); beim ersten Durchlauf war eines schon vorhanden,
   und es brauchte kein Azure-Abonnement. Wer noch keines hat, braucht vermutlich ein (kostenloses) Azure-Konto; dieser Weg ist nicht ausprobiert.
   Eingetragen wird sie im Browser unter Einstellungen › Konten › «Erweitert» (gilt sofort) oder mit
   `start-distill.ps1 -MicrosoftEinrichten` (speichert sie als `MicrosoftSignIn:ClientId` in den User Secrets, gilt nach dem
   Neustart). Nur mit absichtlich geleerter ID lehnt Distill jede Microsoft-Anmeldung ab (409) und fragt Microsoft gar nicht erst.
   Nach einem Wechsel der ID muss sich jedes Microsoft-Postfach neu anmelden.
2. IMAP im Postfach prüfen und einschalten (bei Outlook.com unter Einstellungen, E-Mail, "Weiterleitung und IMAP", "Geräte und Apps die Verwendung von IMAP
   gestatten", englisch "Forwarding and IMAP", "Let devices and apps use IMAP"; beim Konto des ersten Durchlaufs stand der Schalter schon auf "an"; bei Microsoft 365 entscheidet die IT).
3. Weboberfläche: Seite "Konten", "Konto hinzufügen", "Postfach (E-Mail)", Mail-Adresse und Name, "Weiter"; der Dialog zeigt den Link und den Code von Microsoft. Oder
   `smoke-setup.ps1`: Anzeigename und Mail-Adresse eingeben. Das Skript zeigt eine Adresse von Microsoft und einen Code, bietet an, die
   Seite im Browser zu öffnen, und wartet. Du meldest dich dort mit genau dem Microsoft-Konto dieses Postfachs an und bestätigst. Danach
   prüft Distill einmal, ob der Mailserver den Zugang annimmt (nur lesend, bis etwa 20 Sekunden), speichert erst dann und testet das Postfach.
   Gibt es die Adresse schon, bietet das Skript "neu anmelden" an.

**Verlorene Anmeldung.** Nimmt Microsoft die gespeicherte Anmeldung nicht mehr an (Zugriff zurückgezogen, abgelaufen) oder lässt sie sich
nach einem Verlust des Schlüsselspeichers nicht mehr lesen, zeigt die Postfachliste "NEUE ANMELDUNG NÖTIG", der Verbindungstest meldet
`SignInRequired`, und ein Lauf überspringt dieses Postfach (letzter Fehlertyp `SignInRequired`); die anderen Postfächer laufen
weiter. Neu anmelden: `smoke-setup.ps1`, Postfach wählen, dann "a". Notizen und Lesestand bleiben erhalten.

**Aufrufe der API.** Alle drei sind `POST` und brauchen wie jeder Schreibaufruf den Header `X-Distill-Request: 1`:

- `POST /api/microsoft-sign-ins` (neues Postfach), JSON-Body `displayName` und `mailboxAddress` (beide Pflicht, höchstens 200 Zeichen,
  die Adresse ohne Leerzeichen):
  200 gestartet (`signInId`, `userCode`, `verificationUri`, `expiresUtc`, `intervalSeconds`), 400 ungültige Eingabe, 409 Microsoft-Anmeldung
  nicht eingerichtet (keine Anwendungs-ID), 415 kein JSON, 422 für diese Adresse gibt es schon ein Postfach, 429 drei Anmeldungen warten
  schon, 412 Microsoft lehnt die Anwendung selbst ab (falsche Anwendungs-ID oder App-Registrierung nicht richtig eingerichtet;
  `invalid_client` oder `unauthorized_client`), 502 Microsoft hat aus einem anderen Grund abgelehnt oder war nicht erreichbar.
- `POST /api/microsoft-sign-ins/accounts/{accountId}` (neue Anmeldung eines vorhandenen Microsoft-Postfachs, ohne Body):
  200 gestartet (gleiche Antwort), 400 kein Microsoft-Postfach, 404 unbekanntes Postfach, 409 nicht eingerichtet, 412, 429, 502.
- `POST /api/microsoft-sign-ins/{signInId}/complete` (ohne Body), frühestens alle `intervalSeconds` Sekunden:
  200 erneuert, 201 neues Postfach angelegt (Antwort jeweils `accountId`, `renewed`, `mailboxVerified`; `mailboxVerified: false` heisst gespeichert,
  aber der Mailserver liess sich gerade nicht prüfen, dann den Verbindungstest wiederholen), 202 noch nicht fertig (leere Antwort, weiter
  nachfragen), 404 unbekannte oder schon beendete Anmeldung oder das zu erneuernde Postfach wurde inzwischen gelöscht, 409 abgelehnt, 410 Code abgelaufen, 422 für die Adresse gibt es inzwischen
  ein Postfach, 424 Microsoft hat angemeldet, aber der Mailserver lehnt den Zugang ab (falsches Konto oder IMAP aus; nichts gespeichert),
  412 Microsoft lehnt die Anwendung selbst ab (falsche Anwendungs-ID oder App-Registrierung; auch wenn Microsoft das mit 401
  meldet, nichts gespeichert), 502 anderer endgültiger Fehler bei Microsoft. Eine Störung (5xx, 429, Zeitüberschreitung, unlesbare
  Antwort) beendet die Anmeldung nicht, sie bleibt 202. Der Aufruf kann bis etwa 20 Sekunden länger dauern, weil Distill vor dem Speichern einmal lesend
  am Mailserver anmeldet.
- Die Postfachliste (`GET /api/source-accounts`) hat dafür die Felder `authKind` (`Password` oder `MicrosoftOAuth`) und `needsSignIn`.

**Grenzen.** Höchstens drei Anmeldungen warten gleichzeitig; eine Anmeldung lebt höchstens 15 Minuten (danach 410, solange Distill sie noch
kennt; 404, wenn sie schon beendet ist, zum Beispiel nach einem 410, wenn der Start einer anderen Anmeldung sie als abgelaufen aufgeräumt hat oder
wenn die API inzwischen neu gestartet wurde); Distill fragt
Microsoft höchstens einmal pro Intervall; es gibt nur den Ordner INBOX.

**Datenschutz.** An Microsoft geht die Anmeldung selbst: Anwendungs-ID, Berechtigungen, später der Erneuerungs-Token und der
IMAP-Zugriff mit dem Zugangs-Token. Microsoft erfährt so, dass diese Anwendung für dein Konto angemeldet ist und wann sie auf das Postfach
zugreift. Mail-Texte gehen nicht an Microsoft, sondern wie bei jedem Postfach nur an den gewählten KI-Anbieter. Der Erneuerungs-Token
liegt verschlüsselt in der Datenbank (der Schlüssel ausserhalb), der Zugangs-Token nur im Arbeitsspeicher. Der angezeigte Benutzercode ist
kein Passwort; Distill schreibt ihn in keine Datei und kein Protokoll, und der Gerätecode verlässt den Server nie. Zugriff entziehen:
siehe die Anleitung (Löschen des Postfachs in Distill entfernt nur Distills Kopie, nicht die Zustimmung bei Microsoft).

## Slack-Konto (Direktnachrichten, Erwähnungen, Threads)

**Stand:** Die Einrichtung wurde am 27.11.2026 einmal mit einem echten Slack durchgespielt (Slack auf Englisch). Die Beschriftungen in
den Schritten unten («Create New App», «Paste a manifest», «Create and Install», «Go to App Settings», «OAuth & Permissions», «User OAuth
Token») sind die, die Slack dabei zeigte; Slack kann sie ändern. «Basic Information» und «Delete App» (zum Entfernen, weiter unten)
stammen weiter aus Slacks Dokumentation.

**Was Distill liest.** Nur, was an dich geht: Direktnachrichten, Gruppennachrichten, Antworten in Threads, in denen du mitschreibst, und
Erwähnungen von dir. Um eine Nachricht zu verstehen, liest Distill dazu bis zu drei frühere Nachrichten desselben Gesprächs; das können
Nachrichten anderer Leute sein. Allgemeines Kanalgeplauder liest Distill nicht. Distill sendet in Slack nie etwas und markiert dort nie
etwas als gelesen. Es ruft nur lesende Slack-Methoden auf (`auth.test`, `users.conversations`, `conversations.history`,
`conversations.replies`, `conversations.info`, `search.messages`, `users.info`), immer bei `https://slack.com/api/`.
`conversations.info` liefert nur, bis wohin du eine Direkt- oder Gruppennachricht schon gelesen hast (ohne neue Berechtigung).

**Was die App darf, ehrlich gesagt.** Die App heisst «Distill (nur lesen)». Der Schlüssel der App darf mehr, als Distill liest:

- `im:read`, `im:history`, `mpim:read`, `mpim:history`: deine Direkt- und Gruppennachrichten lesen.
- `channels:history`, `groups:history`: alle öffentlichen und privaten Kanäle lesen, in denen du Mitglied bist. Distill braucht das nur, um
  Antworten in Threads zu lesen, in denen du mitschreibst oder erwähnt wirst.
- `search:read`: alles durchsuchen, was du in Slack sehen kannst, auch öffentliche Kanäle, denen du nicht beigetreten bist. Distill sucht
  damit nur nach Erwähnungen von dir und nach deinen eigenen Beiträgen.
- `users:read`: die Liste der Mitglieder des Arbeitsbereichs mit ihren Namen lesen. Distill fragt damit nur einzelne Namen ab: deinen
  eigenen, die der Leute, die dir schreiben oder mit denen du direkt schreibst, und die der Absender der früheren Nachrichten, die es als
  Zusammenhang liest.

Wer diesen Schlüssel bekommt, könnte so viel lesen. Darum liegt er verschlüsselt in der Datenbank, und Distill zeigt ihn nie wieder an. Wer
die App in einem Firmen-Slack freigibt, sieht diese Liste.

**Einrichtung, Schritt für Schritt** (etwa fünf Minuten):

1. Seite «Einstellungen», Bereich «Konten», Plus-Symbol («Konto hinzufügen»), «Slack». Schritt 1 sagt, was Distill liest.
2. Schritt 2: App anlegen und installieren.
   - Der Knopf «Seite «Your Apps» bei Slack öffnen» öffnet https://api.slack.com/apps in einem neuen Tab. Klick dort auf «Create New App».
   - Wähl «Paste a manifest».
   - Slack zeigt das Feld für den Text und darunter die Wahl des Arbeitsbereichs. Klick auf den Reiter «YAML» (Slack wählt zuerst
     «JSON») und ersetze den Text dort durch den Text aus Distill (Knopf «Text kopieren»; geht das Kopieren nicht, markierst du den Text
     im Feld und kopierst ihn von Hand). Die App heisst «Distill (nur lesen)» und gehört dir.
   - Wähl deinen Arbeitsbereich.
   - Klick auf «Create and Install». Slack legt die App an und installiert sie in einem Schritt.

   Zeigt Slack stattdessen «From a manifest» oder «Create» und danach unter «OAuth & Permissions» «Install to Workspace» und «Allow», ist
   das derselbe Weg.
3. Schritt 3: Einstellungen der App öffnen.
   - Slack zeigt ein Fenster «… is ready!». Klick dort auf «Go to App Settings».
   - Die Seite kann ein bis zwei Minuten weiss bleiben. Nicht neu laden, warten.
   - Gehört dein Slack einer Firma, muss vielleicht jemand dort die App erst freigeben; Slack sagt dir das.
   - Schalte nie «Token Rotation» ein: Das lässt sich nicht rückgängig machen, und Distill könnte danach nicht mehr lesen.
4. Schritt 4: Klick in den Einstellungen der App links auf «OAuth & Permissions». Kopiere dort den «User OAuth Token» (er beginnt mit
   `xoxp-`) mit «Copy» und füge ihn in Distill ein. Wähle den Modus, die Vorschau und ob Distill auch Nachrichten von Bots und Apps
   liest (siehe unten), und klick «Speichern und prüfen». Distill prüft den Schlüssel bei Slack und sagt bei jedem
   Problem in einem Satz, was zu tun ist: fehlende Rechte mit ihren Namen, «Slack bremst» mit der Wartezeit, Schlüssel abgelehnt, Konto
   gibt es schon.
5. Danach auf der Seite «Abruf» «Abruf jetzt starten», oder auf den automatischen Abruf warten.

**Wie viel ein Abruf liest.** Ein Abruf liest zuerst alle Postfächer und danach die Chat-Konten (Slack und Telegram); ein langsames Slack hält deine Mails also
nicht auf. Distill holt höchstens 50 Nachrichten aus den 7 Tagen vor dem Verbinden nach: die neuesten aus den Gesprächen und
Erwähnungen, die es zuerst erreicht. Den Rest dieser Woche holt es nicht nach. Was ab dem Verbinden neu kommt, liest Distill laufend,
höchstens 50 Nachrichten pro Abruf: Direktnachrichten, Gruppennachrichten, Erwähnungen und Antworten in Threads, denen es folgt. Dabei
kommen die ältesten zuerst; was übrig bleibt, kommt beim nächsten Abruf dran. Ein Slack-Konto liest Distill je Abruf höchstens zwei
Minuten lang (die Arbeit der KI zählt nicht dazu) und macht danach beim nächsten Abruf weiter. Beim Konto steht dann, dass Slack Distill
gebremst hat oder das Lesen zu lange dauerte; das ist eine Warnung, kein Fehler.

**Was der Slack-Abruf nicht kann:**

- Je Abruf liest Distill höchstens 50 Nachrichten und höchstens 40 Gespräche mit Erwähnungen von dir (dazu höchstens 40 Threads, denen
  es folgt). Der Rest folgt in den nächsten Abrufen.
- Einem Thread folgt Distill 7 Tage, nachdem du zuletzt darin geschrieben hast oder darin erwähnt wurdest. Einem Thread unter einer
  Direkt- oder Gruppennachricht folgt es 7 Tage, nachdem es die Nachricht darüber gelesen hat (oder nach deiner letzten Antwort darin,
  wenn die später ist). Einem eigenen neuen Beitrag in einem Kanal, auf den noch niemand geantwortet hat, folgt es 1 Tag. Danach liest es
  die Antworten dort nicht mehr. Schreibst du später wieder darin oder wirst du dort erwähnt, folgt es dem Thread wieder, aber erst ab
  dieser Nachricht; die Antworten dazwischen fehlen.
- Ein Thread, der erst später unter einer Direkt- oder Gruppennachricht beginnt, die Distill schon gelesen hat, wird nicht gelesen.
- Kommen in einem Gespräch mehr als 1000 Nachrichten zusammen, bevor Distill sie abarbeiten kann, überspringt es die ältesten davon (das
  Protokoll von Distill vermerkt das).
- Eine Erwähnung, die Slacks Suche erst verspätet findet, kann fehlen. Erwähnungen in Direkt- und Gruppennachrichten und in Threads,
  denen Distill folgt, betrifft das nicht, weil es sie dort direkt liest.
- Wird ein Konto erst 7 Tage oder später nach dem Verbinden zum ersten Mal gelesen (etwa weil es so lange ausgeschaltet war), holt Distill
  nichts aus der Woche davor nach. Es liest dann alles seit dem Verbinden, die ältesten zuerst und 50 je Abruf, soweit Slack so weit
  zurück liefert.
- Wo die Suche in einem Arbeitsbereich nicht erlaubt oder eingeschränkt ist, findet Distill keine Erwähnungen in Kanälen (ausser in
  Threads, denen es schon folgt) und keine neuen Threads zu deinen eigenen Beiträgen; beim Konto steht dann «Erwähnungen sind gerade aus».
  Direktnachrichten, Gruppennachrichten und Threads, denen es schon folgt, liest es weiter.

**Modus pro Konto.** Du wählst ihn beim Verbinden und kannst ihn später beim Konto mit dem Modus-Symbol («Modus von … ändern») wechseln. Die Änderung gilt sofort,
auch während eines Abrufs, der gerade läuft.

- **Mit KI verdichten** (Standard): An den KI-Anbieter, den du in den Einstellungen im Bereich «KI» gewählt hast, gehen bei jeder Nachricht:
  - der Text der Nachricht;
  - als Zusammenhang bis zu drei frühere Nachrichten desselben Gesprächs (auch von anderen Leuten), jede mit dem Anzeigenamen ihres
    Absenders;
  - der Anzeigename der Person, die geschrieben hat;
  - der Zeitpunkt, zu dem die Nachricht ankam;
  - die Art des Gesprächs (Direktnachricht, Gruppennachricht, Antwort im Thread, Erwähnung) und, nur bei Antworten in Threads und bei
    Erwähnungen, der Name des Gesprächs, etwa des Kanals (bei Direkt- und Gruppennachrichten kein Name).

  Slack-Kennungen (die internen Nummern von Personen, Kanälen und Arbeitsbereichen) gehen nie an die KI.
- **Nur melden:** Nichts geht an einen KI-Anbieter. Distill schreibt nach einer festen Regel, wer dir wo geschrieben hat; die Notiz trägt
  das Zeichen «ohne KI». Eine Nachricht, die Distill ohne KI notiert hat, bleibt für immer von der KI ausgeschlossen, auch nach einem
  Wechsel zurück zu «Mit KI verdichten».
- **Vorschau speichern** (Schalter, Standard an): Bei einer Notiz ohne KI speichert Distill den Anfang der Nachricht, höchstens 280
  Zeichen, so wie Slack ihn zeigt. In der Notiz steht er als Zitat unter «Anfang der Nachricht». Keine KI sieht diese Vorschau, aber sie
  liegt in der Datenbank wie die Notizen aus Mails, und die Suche findet sie. Ist der Schalter aus, steht in einer Notiz ohne KI nie Text
  der Nachricht, nur ein fester Satz von Distill unter «Hinweis von Distill». Diesen festen Satz gibt es auch bei eingeschaltetem
  Schalter, wenn Distill den Text der Nachricht nicht mehr zur Hand hat. Der Schalter gilt für jede Notiz ohne KI dieses Kontos, auch für
  Nachrichten, die im Modus «Nur melden» ankamen und nach einem Wechsel zu «Mit KI verdichten» noch einmal geliefert werden.
- **Auch Nachrichten von Bots und Apps lesen** (Schalter, Standard an, in beiden Modi): Gilt für Direktnachrichten von Apps, für
  Erwähnungen von dir und für Antworten in Gesprächen, an denen du beteiligt bist. Was ein Bot nur in einen Kanal schreibt, ohne dich zu
  erwähnen, liest Distill nicht. Ausschalten wirkt sofort. Einschalten wirkt ab dem nächsten Abruf; was Bots in der Zwischenzeit
  geschrieben haben, holt Distill nicht nach. In der Liste der Konten steht «Ohne Bots und Apps», wenn der Schalter aus ist.

**In den Notizen** steht bei einer Slack-Nachricht die Art des Gesprächs (Direktnachricht, Gruppennachricht, Antwort im Thread, Erwähnung)
und sein Name statt eines Betreffs. «Im Original öffnen» öffnet die Nachricht in Slack in einem neuen Tab; Distill zeigt den Knopf nur für
eine https-Adresse unter `slack.com`. Eine Slack-Nachricht steht unter «Abgelegt und aufgegeben», «Aufgegeben», wenn Distill nach drei
Versuchen keine Notiz zu ihr schreiben oder sie nicht noch einmal lesen konnte (die drei Versuche gelten für jede Art von Konto), oder
sofort, wenn es sie in Slack nicht mehr gibt. In Slack ändert Distill nichts.

**Schlüssel erneuern.** Nimmt Slack den Schlüssel nicht mehr an (App entfernt, Schlüssel zurückgezogen), steht beim Konto (in den Einstellungen, Bereich «Konten», und auf der Seite
«Abruf»), dass es neu verbunden werden muss. Nimm beim Konto das Schlüssel-Symbol («Schlüssel von … erneuern»), öffne bei Slack auf https://api.slack.com/apps deine App «Distill (nur
lesen)», links «OAuth & Permissions», und kopiere den «User OAuth Token». Hast du die App in Slack entfernt, leg sie zuerst wieder an und
installiere sie (Schritte 2 und 3 oben). Der neue Schlüssel muss zum selben Arbeitsbereich und zu dir gehören; einen anderen lehnt Distill
ab und ändert nichts. Notizen und Lesestand bleiben erhalten.

**Entfernen.** Das Papierkorb-Symbol beim Konto (Hinweis «… aus Distill entfernen») entfernt das Konto mit seinen Notizen, seinen aufgegebenen und noch wartenden Nachrichten und seinem
Lesestand, aber nur in Distill. In Slack wird nichts gelöscht: Die App «Distill (nur lesen)»
bleibt in deinem Arbeitsbereich und ihr Schlüssel gültig, bis du die App dort selbst entfernst: auf https://api.slack.com/apps die App
öffnen, Seite «Basic Information», ganz unten «Delete App».

**Grenzen, ehrlich gesagt:**

- Eine Notiz ist auch im Modus «Nur melden» eine Information über die Menschen, die dir geschrieben haben: Name, Zeitpunkt, Gespräch, und
  mit Vorschau der Anfang ihres Textes.
- Erwähnungen findet Distill über die Suche von Slack (was das heisst, steht oben unter «Was der Slack-Abruf nicht kann»). Diese Suche
  ist bei Slack als veraltet markiert.
- Kennt Distill den Namen einer Person noch nicht (es fragt je Abruf höchstens 30 neue Namen ab), steht in der Notiz «Von jemandem».
  Diese Notiz behält das; spätere Nachrichten der Person tragen ihren Namen, sobald Distill ihn kennt.
- Enterprise Grid (Slack-Organisationen mit mehreren Arbeitsbereichen) ist nicht ausprobiert.
- Distill gilt bei Slack als eigene, interne App, solange jede Person ihre App selbst aus der Vorlage anlegt, niemand einen
  Installations-Link oder eine Client-ID weitergibt und Distill nichts kostet. Das Repository liefert nur die Vorlage, keine fertige App.

## WhatsApp und Signal (Hilfsprogramme)

WhatsApp und Signal liest Distill als verknüpftes Gerät über je ein kleines Hilfsprogramm (`distill-wa`, `distill-sm`), nur
lesend und nur zum Benachrichtigen. Auf dem Distill-Server bringt das Release beide mit. Auf einem eigenen Windows-PC oder Server
spielst du das Signal-Programm mit einem Klick ein: Wo Signal «nicht installiert» meldet (Dialog «Konto hinzufügen» und
Kanal-Führung), steht «Hilfsprogramm einspielen». Distill lädt das Programm für dein System aus dem GitHub-Release des Projekts,
prüft es vor dem Einspielen (eine neuere Version nur mit gültiger Signatur des Distill-Projekts, deren öffentlicher Schlüssel in
Distill eingebaut ist; die Version, mit der Distill gebaut wurde, über die eingebaute Prüfsumme) und nimmt es ohne Neustart in
Betrieb; ältere Versionen spielt es nie ein. Ist eine neuere signierte Version veröffentlicht, zeigt Distill «Neue Version
einspielen». Hast du einen eigenen Pfad (`Helpers:Signal:Path`) eingetragen, ersetzt Distill ihn nie. Den WhatsApp-Helfer
installierst du weiterhin von Hand: Release laden, SHA-256 prüfen, mit `THIRD-PARTY-NOTICES.txt` in einen Ordner legen, in den
nur Administratoren schreiben dürfen, Pfad und Hash eintragen (`Helpers:WhatsApp:Path`, `Helpers:WhatsApp:Sha256`) und Distill
neu starten. Die Schritte im Einzelnen, die Grenzen und die
Lizenzangaben stehen in [`Klacks.Distill.Helpers/README.md`](Klacks.Distill.Helpers/README.md), Abschnitt «Installing».

## Telegram verbinden (freiwillig)

**Was es ist.** Distill kann dir melden, wenn dir jemand auf Telegram schreibt: in einem privaten Chat, und in einer Gruppe mit einer
Erwähnung von dir oder (soweit Telegrams Suche sie liefert) einer Antwort auf deine Nachricht. Es liest dafür dein eigenes Telegram-Konto
nur lesend, mit einem eigenen Zugang (api_id und api_hash), den du bei `my.telegram.org` selbst holst. Das Verbinden ist freiwillig, und
Aus Telegram-Nachrichten macht Distill Notizen am Anfang nach einer festen Regel, ohne KI (Modus «Nur melden»). Nur wenn du das Konto selbst auf «Mit KI verdichten» stellst, fasst die KI neue Nachrichten zusammen; die Einzelheiten stehen in [`docs/telegram-setup.md`](docs/telegram-setup.md).

**Stand:** gebaut und mit Test-Attrappen geprüft, noch nicht an einem echten Telegram-Konto. Der erste Lauf damit wird zusammen
gemacht und am Handy geprüft; was bis dahin offen ist, steht am Ende von [`docs/telegram-setup.md`](docs/telegram-setup.md).

**Das Risiko zuerst.**

- Distill meldet sich bei Telegram mit deinem Konto an, als **zusätzliches Gerät**, mit einem **inoffiziellen** Programm (der
  Bibliothek WTelegramClient). Diese Anmeldung hat **vollen Zugriff auf die Nachrichten deines Kontos**. Distill nutzt davon nur
  Anfragen aus einer festen Erlaubnisliste, aber die Anmeldung selbst könnte mehr.
- Distill speichert die Anmeldung **verschlüsselt in seiner Datenbank auf deinem Rechner**. Wer die Datenbank und den Schlüssel dazu
  hat, kann so lesen und schreiben wie du.
- **Telegram kann dein Konto einschränken.** Telegrams API-Bedingungen verlangen von Programmen Dritter, sie einzuhalten («all
  third-party client apps must comply with the following Terms of Service», `https://core.telegram.org/api/terms`). Auf Telegrams
  Seite zum Zugang steht: «all accounts that log in using unofficial Telegram API clients are automatically put under observation»,
  und bei Missbrauch der Schnittstelle (genannt werden Fluten, Spam und gefälschte Zähler) droht Telegram einen dauerhaften Bann an
  (`https://core.telegram.org/api/obtaining_api_id`). Die Bedingungen selbst enthalten keine Regel, wann Telegram ein Nutzerkonto
  einschränkt; eine Aussage von Telegram dazu wurde nicht gefunden (Seiten gelesen am 2026-11-28). Dass Telegram dein Konto einschränkt, kann
  also niemand ausschliessen. **Das Risiko trägst du.**
- Eine zweite offene Frage betrifft Klausel 1.4 der Bedingungen, die verbietet, dass Online-Anzeige («last seen and online
  statuses») und Lesestatus verfälscht werden. Distill ändert beides nicht; ob Telegram trotzdem etwas beanstandet, ist offen.
- **Telegram verbietet den Einsatz seiner Daten für KI**, und Distill schaltet ihn nie von sich aus ein: «you are prohibited from using, accessing or aggregating data
  obtained from the Telegram platform to train, fine-tune or otherwise engage in the development, enhancement or deployment of
  artificial intelligence, machine learning models and similar technologies» (Klausel 1.5, `https://core.telegram.org/api/terms`).
  Ein Telegram-Konto beginnt darum im Modus «nur melden, ohne KI». Nur du kannst es pro Konto auf «Mit KI verdichten» stellen; die
  Bedingungen ändert das nicht, und die Verantwortung dafür trägst du.
- Distill ist kein offizielles Telegram-Programm; es benutzt Telegrams Schnittstelle.

**Was es liest, und was nie.**

- Liest: private Chats, und in Gruppen nur Erwähnungen von dir und Antworten auf deine Nachrichten; ab dem Verbinden, dazu beim
  Verbinden höchstens 50 Nachrichten aus den 7 Tagen davor.
- Liest nie: Kanäle, archivierte und geheime Chats, deine «Gespeicherten Nachrichten», dein eigenes Geschriebenes.
- Tut nie: eine Nachricht senden, etwas als gelesen markieren, eine Anfrage stellen, die deinen Online-Status setzt. Die einzige
  Anfrage, mit der Distill bei Telegram etwas ändert, ist das Beenden seiner eigenen Anmeldung. Ob Telegram dich trotzdem als online
  zeigt, solange Distill verbunden ist, ist nicht geprüft.
- Eine Notiz ist ein fester Satz von Distill (wer dir wo geschrieben hat). Mit der **Vorschau**, die am Anfang an ist, zeigt sie
  auch höchstens 280 Zeichen vom Anfang der Nachricht, und Distill speichert diesen Text in seiner Datenbank auf deinem Rechner. Du
  kannst die Vorschau pro Konto ausschalten (Modus-Symbol beim Konto).

**Wo die Anmeldung liegt, und wie du sie beendest.** Die Anmeldung (Sitzung und api_hash) liegt verschlüsselt in der Datenbank von
Distill, die Telefonnummer, der Anmeldecode und das Passwort der zweistufigen Bestätigung werden nicht gespeichert. Beenden kannst du
sie jederzeit in der Telegram-App unter «Einstellungen › Geräte» (bei Telegram: «Settings > Devices»): Dort sollte ein Eintrag
`Klacks Distill (read-only)` stehen. Oder du entfernst das Konto in Distill (Seite «Einstellungen», Bereich «Konten», Papierkorb-Symbol beim Konto): Distill bittet Telegram dann
einmal, seine Anmeldung zu beenden, und sagt dir, wenn es das nicht bestätigen konnte; beende den Eintrag dann selbst.

**Die Schritte, ausführlich:** [`docs/telegram-setup.md`](docs/telegram-setup.md). **Die Technik und alle Grenzen:** [`docs/api.md`](docs/api.md).
