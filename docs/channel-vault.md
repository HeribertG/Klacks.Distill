# Kanal-Tresor

Der Kanal-Tresor bewahrt die Web-Anmeldungen (Benutzername und Passwort) der Dienste auf, deren Nachrichten Distill zeigt: GitHub,
Facebook, Instagram, LinkedIn, Reddit, Discord, TikTok, Snapchat, Quora, Pinterest, Tumblr, Teams, Slack, Mastodon, Misskey, Hacker
News und Discourse. Er besteht aus der Browser-Erweiterung «Distill Kanal-Tresor» (Chrome oder Edge am PC, Manifest V3, ab Chrome 120)
und einem verschlüsselten Speicher in Distill. Distill sieht nur Verschlüsseltes und kann keine Anmeldung lesen.

Dieses Dokument ist für dich als Owner geschrieben. Die technischen Teile (der Vertrag zwischen der Distill-Seite und der Erweiterung,
die vor dem Bau geprüften Fakten) stehen weiter unten; die Sicht der Erweiterung steht in `Klacks.Distill.Extension/README.md`, die
Routen in `docs/api.md`.

## Was er ist und was nicht

- **Ist:** ein kleiner Tresor nur für die Web-Anmeldungen deiner Kanäle. Ein Klick auf «Öffnen» in einer Notiz öffnet den Dienst, und
  ist die Sitzung dort abgelaufen, ist das Anmeldeformular schon ausgefüllt. Auf «Anmelden» klickst du selbst.
- **Ist nicht:** ein allgemeiner Passwortmanager. Es gibt keinen Passwort-Generator, kein Teilen, keinen Import aus anderen
  Programmen, keine Version fürs Handy, keine Einmalcodes (TOTP) und keine Passkeys. Distill drückt nie selbst auf «Anmelden» und
  füllt nie beim Laden einer Seite aus. Ein Passwort tippst du nie in Distill, nur in die Erweiterung.

## Die Erweiterung beschaffen

Es gibt keinen Eintrag in einem Store. Ein installiertes Distill-Release bringt die gebaute Erweiterung als ZIP-Datei mit
(`deploy/build-release.sh` packt sie neben die API, ausserhalb des Web-Ordners). Du lädst sie in Distill herunter: Einstellungen,
Karte «Kanal-Tresor», Symbol «Erweiterung herunterladen (ZIP)» (nur angemeldet; eine Entwicklungsinstallation hat kein Paket und sagt
das). Die Schritte stehen dort auch im Aufklapper «Erweiterung beschaffen»:

1. Die ZIP-Datei in einen Ordner entpacken, den du behältst (der Browser lädt die Erweiterung bei jedem Start von dort).
2. In Chrome die Seite `chrome://extensions` öffnen (Edge: `edge://extensions`) und oben rechts den **Entwicklermodus** einschalten.
3. Die Schaltfläche «Entpackte Erweiterung laden» anklicken (nicht ins Suchfeld tippen) und den entpackten Ordner wählen, in dem
   `manifest.json` liegt. Es soll kein Fehler erscheinen.
4. Die Erweiterung über das Puzzle-Symbol neben der Adresszeile anheften; ihr Symbol ist der Trichter von Distill.
5. Rechtsklick auf das Symbol, «Optionen»: Das ist die Verwaltungsseite.

Nach einem Update von Distill lädst du die ZIP-Datei neu herunter, ersetzt den Inhalt des Ordners und klickst auf
`chrome://extensions` bei der Erweiterung auf «Neu laden». Wer aus dem Quellcode baut: im Ordner `Klacks.Distill.Extension`
`npm ci` und `npm run build` (Node.js 22.22.3+ oder 24.15.0+), dann den Ordner `dist` laden.

## Die Verwaltungsseite

Oben steht der Zustand mit dem einen nächsten Schritt: «Nicht mit Distill verbunden», «Mit Distill verbunden, noch kein
Tresor-Passwort», «Tresor gesperrt» oder «Tresor entsperrt» (dann mit dem Schloss-Symbol zum Sperren). Darunter drei Karten mit je
einer zugeklappten Hilfe «Was ist das?»: «Verbindung zu Distill» (Kopplung in drei Schritten, oder die gekoppelte Adresse mit dem
Symbol zum Trennen), «Tresor-Passwort» (festlegen, entsperren, oder zugeklappt «Tresor-Passwort ändern») und «Anmeldungen» (Liste mit
Dienst, Benutzername und Login-Adresse, nie ein Passwort; Bearbeiten und Löschen je Zeile; das Plus-Symbol «Anmeldung hinzufügen»
öffnet das Formular, nach dem Speichern bestätigt eine grüne Zeile). Trennen und Löschen fragen auf der Seite nach. Das Fenster des
Symbols zeigt denselben Zustand und ein Symbol zur Verwaltungsseite.

## Einrichten

1. **Kopplungscode erzeugen.** In Distill: Einstellungen, Abschnitt «Kanal-Tresor», «Kopplungscode erzeugen». Verlangt Distill eine
   frische Anmeldung, meldest du dich noch einmal an. Eine Sitzung, die mit einem Wiederherstellungscode geöffnet wurde, darf keinen
   Code erzeugen. Der Code besteht aus zwei Vierergruppen, gilt **10 Minuten** und nur **einmal**. Ein neuer Code ersetzt den
   wartenden. Ein Neustart von Distill (auch durch ein Update) beendet einen wartenden Code ebenfalls; dann erzeugst du einen
   neuen. Nach **fünf falschen Eingaben** ist der wartende Code verbraucht, auch wenn danach der richtige eingegeben wird; das
   gilt auch, wenn viele Eingaben gleichzeitig eintreffen. Sind schon **10 Browser** gekoppelt, lehnt Distill das Koppeln ab, ohne den
   Code zu verbrauchen: Nach dem Widerrufen eines Browsers funktioniert derselbe Code noch, solange er gilt. Neben dem Code und neben
   der Adresse von Distill steht je ein Kopier-Symbol; ein Klick legt den Text in die Zwischenablage (kurz erscheint ein Häkchen).
2. **Verbinden.** In der Erweiterung die Optionen öffnen (Rechtsklick auf das Symbol, «Optionen», oder im Fenster des Symbols das
   Symbol «Verwaltung öffnen»). Dort die Adresse von Distill (`https`; auf demselben PC `http://127.0.0.1:5080`), den Code und einen
   Namen für diesen Browser eintragen und das Ketten-Symbol «Verbinden» wählen. Der Browser fragt, ob die
   Erweiterung auf die Distill-Adresse zugreifen darf: erlauben. In den Einstellungen von Distill erscheint der Browser danach von selbst
   in der Liste «Gekoppelte Browser» (die Karte fragt nach, solange der Code angezeigt wird) und der verbrauchte Code verschwindet.
   Stand und Anzahl der Anmeldungen liest die Karte neu, wenn du zum Fenster von Distill zurückkehrst.
   Die Erweiterung füllt die Adresse nicht von selbst aus einem offenen Tab: Eine Seite, die sich als Distill ausgibt, bekäme sonst
   den Code. Nur nach einer abgelehnten Kopplung steht die zuletzt gekoppelte Adresse schon im Feld.
3. **Tresor-Passwort festlegen.** Mindestens 12 Zeichen, eigenes Passwort, nicht das Passwort von Distill. Es wird nie gesendet und nie
   gespeichert; mit ihm entschlüsselt die Erweiterung den Tresor. Das Entsperren kann einen Moment dauern (die Ableitung
   des Schlüssels ist absichtlich rechenintensiv; die Abnahme misst die Dauer).
4. **Anmeldungen anlegen.** Plus-Symbol «Anmeldung hinzufügen», Dienst wählen, Login-Adresse (`https`; für Instagram, Discord, Hacker News und GitHub schlägt die
   Erweiterung eine vor, bei den anderen tippst du sie), Benutzername und Passwort. Freiwillig: weitere Adressen des Dienstes, eine
   pro Zeile (höchstens acht mit der Login-Adresse). Der Browser fragt je Dienst einmal nach der Freigabe für die Login-Adresse:
   erlauben. Beim Ändern steht das gespeicherte Passwort verdeckt im Feld; das Augen-Symbol zeigt es an und verdeckt es wieder. Änderst
   du die Login-Adresse oder die weiteren Adressen, nimmt die Erweiterung das eingesetzte Passwort wieder heraus, und du gibst es neu ein.

Grenzen: **eine Anmeldung je Dienst** (ein zweiter Mastodon-Server oder ein zweiter Slack-Workspace kann in dieser Version keine eigene
haben), höchstens **100 Anmeldungen** und **10 gekoppelte Browser**. Benutzername bis 256, Passwort bis 1024 Zeichen.

## Täglich benutzen

- **Ein Knopf.** Es gibt kein eigenes Symbol: Der vorhandene «Öffnen»-Link einer Notiz trägt den Tresor. Klickst du ihn, ist der
  Tresor entsperrt, gibt es für den Dienst eine Anmeldung und gehört die Adresse des Links zu den gespeicherten Seiten dieses
  Eintrags, dann öffnet die Erweiterung den Link in einem neuen Tab und füllt Benutzername und Passwort **einmal** ein. Das geschieht
  nur auf der gespeicherten Login-Adresse, innerhalb von 60 Sekunden, nur im obersten Fenster der Seite. Bei einer zweistufigen
  Anmeldung (erst der Benutzername, dann das Passwort) füllt sie Schritt für Schritt. Danach zeigt das Symbol der Erweiterung
  ein Häkchen; du prüfst und klickst selbst auf «Anmelden». Bestätigungscodes und Captchas bleiben bei dir.
- **Gibt es keine Anmeldung, die Adresse ist eine andere oder der Tresor ist gesperrt:** der Link öffnet wie immer, ungefüllt. Ist
  der Tresor gesperrt und gibt es eine Anmeldung für den Dienst, zeigt das Symbol der Erweiterung ein «!»; du entsperrst im Fenster
  des Symbols und klickst erneut.
- **Dienst-Mails.** Hat Distill eine Mail als wirklich von GitHub, Instagram usw. bestätigt, öffnet «Öffnen» die feste Einstiegsseite
  des Dienstes, nicht die Mail. Daneben steht ein kleines Briefumschlag-Symbol «Mail öffnen», das die Mail öffnet (wie bisher). Eine
  unbestätigte oder als Fälschung erkannte Dienst-Mail öffnet weiter die Mail und benutzt den Tresor nie.
- **Anderer Weg zum Ausfüllen.** Auf der Login-Seite des Dienstes: Symbol der Erweiterung, «Diesen Tab ausfüllen» (oder
  Alt+Umschalt+L). Das füllt den offenen Tab einmal, wenn dessen Adresse genau zu einer Anmeldung passt. Das ist auch der Weg, wenn ein
  Dienst seine Anmeldung auf einer anderen Seite zeigt als gespeichert: «Öffnen» füllt dann nicht aus.
- **Wenn nichts ausgefüllt wird**, sagt das Fenster des Symbols, welcher Fall vorliegt: für diese Seite ist keine Anmeldung
  gespeichert; die Seite liegt nicht auf der Adresse der gespeicherten Anmeldung; kein Anmeldeformular gefunden; das Formular würde an
  eine andere Adresse senden; der Browser hat den Zugriff nicht erlaubt (dann die Anmeldung einmal neu speichern und erlauben). Mehr
  steht in der Konsole des Service Workers (`chrome://extensions`, bei der Erweiterung «Service Worker»): Ergebnis, Ursprung der
  Seite und, wenn keine Anmeldung passte, wie viele Anmeldungen es gibt und ihre Login-Ursprünge; nie ein Benutzername oder Passwort.
- **Was nie geschieht:** Ausfüllen ohne deinen Klick, auf einer anderen Adresse als der gespeicherten (auch nicht nach einer
  Weiterleitung), in eingebetteten Rahmen, ein zweites Mal, Absenden des Formulars, Anzeige eines Passworts in Distill.

## Sperren

Der Tresor sperrt sich nach **15 Minuten ohne Benutzung**, wenn der Computer sich sperrt oder 15 Minuten ruht, und von Hand («Sperren»
im Fenster des Symbols). Ein geöffneter Tresor, der benutzt wird (ein Klick auf «Öffnen», der ausfüllt), verlängert die Zeit. Der
Browser-Neustart sperrt ebenfalls. Fünf falsche Tresor-Passwörter in Folge lösen eine Pause aus: eine Minute, mit jedem weiteren
falschen Passwort doppelt so lang, höchstens eine Stunde; nur das richtige Passwort setzt den Zähler zurück.

## Passwort vergessen, PC verloren, «Tresor löschen»

- **Tresor-Passwort vergessen = Tresor verloren.** Niemand, auch nicht Distill, kann ihn wiederherstellen. Du löschst ihn in den
  Einstellungen von Distill («Tresor löschen», frische Anmeldung nötig), legst in der Erweiterung ein neues Tresor-Passwort fest und
  legst die Anmeldungen neu an. Die Passwörter der Dienste selbst setzt du beim jeweiligen Dienst zurück, falls du sie nicht mehr
  weisst. «Tresor löschen» löscht alle gespeicherten Anmeldungen; die gekoppelten Browser bleiben gekoppelt, sehen einen neuen, leeren
  Tresor und verlangen ein neues Tresor-Passwort.
- **PC verloren oder nicht mehr benutzt:** in den Einstellungen von Distill beim Browser das Trennen wählen. Ab der nächsten Anfrage
  kann dieser Browser keine Anmeldungen mehr laden; die Erweiterung dort meldet «Die Verbindung zu Distill gilt nicht mehr». Das
  «Verbindung trennen» in der Erweiterung selbst vergisst die Kopplung nur im Browser und widerruft sie in Distill nicht; bei einem
  verlorenen PC trennst du also immer in Distill. Wer den PC hat, bekommt von Distill nie Klartext, aber Verschlüsseltes; hast du ein
  schwaches Tresor-Passwort gewählt, ändere zusätzlich die Passwörter der wichtigen Dienste.
- **Tresor-Passwort ändern:** in der Erweiterung; nur der Schlüssel wird neu eingepackt, die Anmeldungen bleiben.
- **Eine Anmeldung löschen:** in der Erweiterung, bei der Anmeldung (zweimal klicken zum Bestätigen).

## Angenommene Risiken in einfachen Worten

- Ein **bösartiger Distill-Server** (oder wer ihn übernimmt) kann Klartext nicht lesen, aber er kann einen **älteren Stand** des Tresors
  zurückgeben (ein altes Passwort oder eine alte Login-Adresse). Das wird bewusst hingenommen (Entscheid im Design). Wer das Geräte-Token
  hat, kann den Tresor zerstören und das Tresor-Passwort offline raten; deshalb ist ein langes Tresor-Passwort wichtig.
- Eine **verseuchte Login-Seite eines Dienstes**, ein **übernommener Browser oder Browser-Profil** oder ein Schadprogramm auf deinem
  PC liegen ausserhalb dessen, was ein Passwortmanager schützen kann. Das gilt für jeden Passwortmanager.
- Eine **manipulierte Distill-Seite** (zum Beispiel nach einem Fehler, der fremdes Skript einschleust) könnte dich bei einem Klick auf
  eine Seite des Dienstes leiten und dort einmal ausfüllen lassen, aber nur auf der gespeicherten Login-Adresse, und sie liest das
  Ausgefüllte nicht (Einzelheiten im technischen Teil unten).
- **Das Koppeln braucht keine Anmeldung.** Die Prüfung auf die Herkunft «Browser-Erweiterung» hält Webseiten fern, aber kein Programm
  ausserhalb eines Browsers: Es kann jede Herkunft angeben. Wer Distill erreicht, kann den Code darum nicht erraten (40 Bit, höchstens
  fünf Versuche), aber mit fünf falschen Eingaben einen wartenden Code verbrauchen; du erzeugst dann einen neuen. Im Internet-Betrieb
  bremst Distill zu viele Anfragen einer Adresse (429), und auf deinem Internet-Server lässt die Adressliste von Caddy ohnehin nur
  deine eigenen Adressen zu Distill durch.
- Host-Freigaben des Browsers bleiben nach dem Trennen und nach dem Löschen einer Anmeldung bestehen; du entziehst sie in den
  Einstellungen der Erweiterung.
- Der Tresor hat **noch keinen Blick von aussen** erhalten. Vor wirklich wichtigen Passwörtern ist eine externe Prüfung offen (Owner-Entscheid
  noch nicht gefallen).

## Abnahme

Die Abnahme im echten Browser (Laden, Koppeln, PBKDF2-Dauer, Ausfüllen, gesperrter Klick, Trennen) hat noch nicht stattgefunden. Ihre
Ergebnisse trägt eine spätere Sitzung hier unter «Abnahme <Datum>» ein, aus deinen Notizen. Bis dahin gilt der Abschnitt «Offen für
die Abnahme» am Ende dieses Dokuments.

## Technischer Vertrag: ein Knopf zwischen Distill-Seite und Erweiterung (Owner-Entscheid 2026-12-07)

Es gibt keinen eigenen Schlüssel-Knopf. Der vorhandene "Öffnen"-Link einer Notiz trägt zusätzlich das Attribut
`data-distill-vault-service="<Dienstschlüssel>"` (einer der 17 Schlüssel aus `vault-service-keys.ts`). Mehr braucht die Seite nicht:
die Adresse nimmt die Erweiterung aus dem `href` des Links.

| Schritt | Wer | Was |
|---|---|---|
| 1 | Seite | `<a href="https://…" target="_blank" rel="noopener noreferrer" data-distill-vault-service="instagram">` |
| 2 | Content-Script | Nur echter Klick (`isTrusted`), linke Taste, ohne Zusatztaste, nur `<a>` mit `https://`-Adresse: Klick anhalten, `{ type: 'open-entry', serviceKey, url }` senden |
| 3 | Service Worker | Öffnet den Link nur selbst, wenn alles gilt: Tresor entsperrt, Eintrag für den Dienst entschlüsselt, Ursprung der Adresse steht genau in den Seiten des Eintrags (`siteOrigins`), Host-Freigabe für den Login-Host vorhanden, Entscheid innert 1,5 s |
| 4 | Service Worker | Antwort `{ handled: true }`: neuer Tab, wartendes Ausfüllen für 60 s. Sonst `{ handled: false }` |
| 5 | Content-Script | Bei allem ausser `handled: true` (auch ohne Antwort nach 3,5 s): den angehaltenen Klick einmal nachholen, der Link öffnet wie bisher |

Regeln beim Ausfüllen im geöffneten Tab:

- Nur das oberste Fenster, nur der genaue Login-Ursprung des Eintrags, an das Dokument gebunden (`documentId`).
- Das erste Ausfüllen geschieht nur auf dem genauen Pfad der gespeicherten Login-Adresse (zum Beispiel `/accounts/login/`; Abfrage
  und Anker zählen nicht). Der geöffnete Link stammt aus einer Notiz, sein Pfad gilt deshalb nie als Anmeldeseite: Auf jeder anderen
  Seite des Login-Ursprungs wird gar nichts eingeschleust, auch kein Probelauf. Leitet der Dienst selbst auf seine Anmeldeseite
  weiter, wird dort ausgefüllt.
- Zuerst ein Probelauf ohne Geheimnis; erst wenn er ein Login-Formular findet, wird der Eintrag entschlüsselt und einmal eingesetzt.
  Sperre und Frist werden unmittelbar vor dem Einsetzen noch einmal geprüft.
- Nur der Passwort-Schritt nach einem Benutzernamen-Schritt (zweistufige Anmeldung) darf auf einem anderen Pfad des Login-Ursprungs
  liegen. "Diesen Tab ausfüllen" (Symbol oder Alt+Umschalt+L) ist an keinen Pfad gebunden: Dort entscheidet die Person selbst.
- Meldet sich ein Dienst auf einem anderen Pfad an als gespeichert, füllt der Öffnen-Knopf nicht aus. Dann hilft "Diesen Tab
  ausfüllen" oder die genaue Login-Adresse im Eintrag.
- Navigiert das oberste Fenster zu einem Ursprung ausserhalb der Seiten des Eintrags, endet das Ausfüllen still.
- Nach dem Ausfüllen passiert nichts mehr, auch nicht nach der Rückleitung des Dienstes.
- Gesperrter Tresor: Der Link öffnet wie bisher. Gibt es für den Dienst einen Eintrag, zeigt das Symbol der Erweiterung "!".

Die Seiten eines Eintrags (`siteOrigins`) stehen verschlüsselt im Eintrag, neben der Login-Adresse: genaue `https`-Ursprünge, höchstens
acht, der Login-Ursprung ist immer dabei. Vorgabe ist nur der Login-Ursprung; weitere trägt die Owner-Person in der Erweiterung ein.

Was die Seite damit kann und was nicht: Sie schlägt eine Adresse vor, mehr nicht. Wo ausgefüllt wird (Ursprung und Pfad), bestimmt
allein der entschlüsselte Eintrag. Die Adresse eines Notiz-Links baut der Distill-Server aus der Nachricht, und die Oberfläche prüft
sie pro Dienst gegen eine Host-Liste (`note-open-link.helper.ts`). Die Erweiterung verlässt sich darauf nicht: Die Adresse entscheidet
nur, welche Seite sich öffnet.

Stand der Oberfläche am 2026-12-08: Der Öffnen-Knopf hat drei Formen. Das Attribut `data-distill-vault-service` trägt nur der
direkte `https`-Link (`<a target="_blank">`) und erreicht so den Tresor. Nie tragen es der Programm-Link (`tg://`), der Knopf, der die
Adresse erst auf Anfrage holt (`<button>`, Outlook, samt seinem Ersatzlink), und das Briefumschlag-Symbol der Mail. Bei einer
bestätigten Dienst-Mail (`serviceAuthenticity` `Verified`) ist der Hauptlink die feste Einstiegsseite des Dienstes (`serviceEntryUrl`
der Notiz, nur `https`; die Oberfläche prüft den Host zusätzlich pro Dienst gegen `SERVICE_ENTRY_HOSTS`) und trägt das Attribut mit
dem Dienstschlüssel. Sein Text sagt es ehrlich: «{Dienst} öffnen (die Seite des Dienstes, nicht die Mail)». Die Mail selbst öffnet
das kleine Briefumschlag-Symbol daneben, mit dem Text, den die Mail sonst hat («Im Original öffnen (Outlook markiert die Mail dann als
gelesen)», «In Gmail suchen (Gmail zeigt die Mail als Suchtreffer)» oder «Postfach öffnen (nur die Startseite, nicht die Mail)»).
Eine unbestätigte oder als Fälschung erkannte Dienst-Mail öffnet wie bisher die Mail und trägt das Attribut nie. Bei Chat-Notizen
trägt der direkte Link den Schlüssel der Plattform (`slack`, `mastodon`, `misskey`, `hackernews`, `discourse`). Dass Server,
Erweiterung und Oberfläche dieselben Schlüssel, Zahlen und Hosts führen, sichern die Spiegel-Tests `VaultMirrorTests`.

Ehrlich zu den Grenzen ("echter Klick"):

- "Echt" heisst für den Browser: irgendein Klick oder die Eingabetaste auf irgendeinem Link mit dem Attribut. Eine manipulierte
  Distill-Seite (zum Beispiel nach einem Fehler, der fremdes Skript einschleust) kann einen unsichtbaren Link über die Seite legen.
  Jeder Klick der Person kann dann eine von der Seite gewählte Adresse auf einer Seite des Dienstes öffnen und das wartende
  Ausfüllen starten. Das erste Ausfüllen geschieht trotzdem nur auf der gespeicherten Login-Adresse (der Passwort-Schritt einer
  zweistufigen Anmeldung auf dem Login-Ursprung, siehe oben); die Seite liest das Ausgefüllte nicht und wählt weder Ursprung noch
  Pfad.
- Die Seite erfährt pro Klick ein Bit und die Dauer: ob die Erweiterung den Link selbst geöffnet hat. Daraus lässt sich ablesen, ob
  der Tresor offen ist und ob es für (Dienst, Ursprung) einen Eintrag gibt.
- Ein Klick, den die Erweiterung übernimmt, zählt als Benutzung und verlängert die Zeit bis zur automatischen Sperre.
- Bei gesperrtem Tresor fragt die Erweiterung pro Klick einmal bei Distill nach, ob es für den Dienst einen Eintrag gibt (für das "!").

Automatische Sperre: Neben dem Wecker (Alarm) steht beim Schlüssel ein Ablaufzeitpunkt. Er wird bei jedem Lesen geprüft, der
Schlüssel wird also auch dann nicht mehr benutzt, wenn der Wecker ausbleibt. Lässt sich der Wecker nicht stellen, bleibt der Tresor
gesperrt. Nach dem Lesen des Tresors, nach dem Reservieren eines Eintrags und vor jedem aufgelisteten Eintrag wird der Schlüssel
neu gelesen; ist er inzwischen weg oder ein anderer, wird nichts entschlüsselt, gespeichert oder aufgelistet. (Nach einem
Passwortwechsel wird bewusst mit dem neuen Schlüssel wieder entsperrt.) Jede Anfrage an Distill endet nach 15 Sekunden.

Weitere Regeln seit der Sicherheitsprüfung:

- Falsches Tresor-Passwort: Versuche laufen einzeln nacheinander. Ab dem fünften falschen Passwort in Folge ist das Entsperren
  gesperrt, zuerst eine Minute, mit jedem weiteren falschen Passwort doppelt so lange, höchstens eine Stunde. Nur das richtige
  Passwort setzt den Zähler zurück. Der Zähler liegt im lokalen Speicher der Erweiterung (eine Sperre oder ein Neustart des
  Browsers leert den Sitzungsspeicher und würde ihn sonst zurücksetzen). Wer den lokalen Speicher der Erweiterung schreiben kann,
  kann den Zähler löschen; ein Server, der den gewickelten Schlüssel tauscht, kann die Person über die Bremse bis zu einer Stunde
  aussperren.
- Ein gespeichertes Passwort bleibt bei seiner Login-Adresse und seinen Seiten: Wer eines von beiden ändert, gibt das Passwort neu
  ein. Ein leeres Passwortfeld behält das gespeicherte nur, wenn beides gleich bleibt.
- Ein Formular, dessen eigene Adresse (`action`) oder dessen Absende-Knopf (`formaction`) auf einen anderen Ursprung zeigt, wird nicht
  ausgefüllt, auch nicht im Probelauf. Eine `javascript:`-Adresse zählt als anderer Ursprung. Nicht erfasst: Seiten, die das
  Formular per Skript an einen anderen Ort senden; Ziele auf demselben Ursprung, die Eingaben veröffentlichen (etwa ein Such- oder
  Kommentar-Endpunkt); ein Passwortfeld ganz ohne Formular (ohne Skript sendet es nichts ab). Nebenwirkung: Ein echtes
  Login-Formular, das an einen anderen Ursprung desselben Dienstes sendet, wird nicht ausgefüllt, und das wartende Ausfüllen endet
  still.
- Längen sind fest: Salt 16, Nonce 12, gewickelter Schlüssel 48 Bytes, Chiffrat eines Eintrags 17 bis 4096 Bytes. Ein Tresor mit
  anderen Schlüssel-Längen gilt als Server-Fehler. Ein Eintrag mit anderen Längen bleibt sichtbar ("nicht lesbar") und lässt sich
  ersetzen oder löschen. Gesendet wird nie etwas mit anderen Längen. Eine Anmeldung, die zu gross für einen Eintrag ist, wird
  abgelehnt, bevor bei Distill ein Platz reserviert wird. Nicht begrenzt: Anzahl der Einträge und Gesamtgrösse einer Antwort.
- Liegen für einen Dienst zwei Einträge vor, wird nicht gespeichert, bis einer gelöscht ist. Gelesen wird weiter der erste.

Was die Erweiterung dem Server glauben muss (angenommene Risiken):

- Einen älteren Stand erkennt sie nicht. Liefert der Server einen früheren Eintrag (altes Passwort, alte Login-Adresse, alte Seiten)
  oder zwei Einträge für denselben Dienst, entschlüsseln beide gültig; es gilt der erste. Das Design nimmt den Rückfall auf einen
  älteren Gesamtstand hin; für einzelne Einträge gilt dasselbe.
- Das Geräte-Token darf nicht nur lesen, sondern auch den gewickelten Schlüssel und Einträge überschreiben und löschen. Es liegt in
  `chrome.storage.local`; dieser Speicher ist laut Chrome-Dokumentation standardmässig auch für Content-Scripts der Erweiterung
  sichtbar. Die Erweiterung schliesst ihn deshalb bei jedem Start des Service Workers für alles ausser ihren eigenen Seiten
  (`setAccessLevel` mit `TRUSTED_CONTEXTS`); ob das im Browser greift, zeigt die Abnahme. Wer das Token hat, bekommt nur
  Verschlüsseltes, kann den Tresor aber zerstören und das Tresor-Passwort offline raten.
- Host-Freigaben bleiben nach "Verbindung trennen" und nach dem Löschen einer Anmeldung bestehen; die Person entzieht sie in den
  Einstellungen der Erweiterung. Eine Freigabe gilt für alle Ports des Hosts.
- Lokaler Betrieb: Distill leitet `http://localhost` bei jedem Aufruf (308, nicht gespeichert) auf seine eigene Adresse `http://127.0.0.1:5080` weiter. Die
  Erweiterung folgt keiner Weiterleitung; eine früher mit `http://localhost` gekoppelte Erweiterung erreicht Distill deshalb nicht
  mehr (Netzwerkfehler) und erkennt die Distill-Seite nicht mehr. Abhilfe: in der Erweiterung «Verbindung trennen», in Distill einen
  neuen Code erstellen und mit `http://127.0.0.1:5080` neu koppeln; den alten Eintrag unter «Gekoppelte Browser» widerrufen. Nur wenn
  Distill selbst unter dem Namen `localhost` lauscht (Einstellung `urls`), wird nichts weitergeleitet.
- Lokaler Betrieb über `http://localhost` oder `http://127.0.0.1`: Übernimmt ein anderes Programm auf diesem Computer den Port von
  Distill, erhält es das Geräte-Token und gilt für die Erweiterung als Distill-Seite. Es bekommt damit Verschlüsseltes und kann Links
  vorschlagen, aber keine Anmeldung lesen.

Für die Abnahme (E3) zusätzlich offen:

- Der nachgeholte Klick ist nicht vertrauenswürdig (`isTrusted` ist falsch). Ob Chrome und Edge den Link dann noch in einem neuen Tab
  öffnen, hängt an der Nutzeraktivierung des echten Klicks (rund fünf Sekunden) und wurde ohne Browser nicht geprüft.
- Ob `scripting.executeScript` sofort endet, wenn das Dokument während des Probelaufs wegnavigiert. Sonst wartet das nächste
  Dokument bis zu acht Sekunden auf sein Ausfüllen.
- Anmeldeformulare, die eine Seite ohne Navigation einblendet (nur Verlaufseintrag), löst kein neues Dokument aus. Dort greift nur
  "Diesen Tab ausfüllen" (Symbol oder Alt+Umschalt+L).

## Geprüfte Fakten (Stand 2026-12-07)

Geprüft mit `curl` (Weiterleitungen) und durch Lesen der Chrome-Dokumentation im Rohtext (`….md.txt`) sowie des Chromium-Quelltexts.
Kein Browser war beteiligt. Was nur ein echter Browser zeigen kann, steht am Ende unter "Offen für die Abnahme".

### Login-Adressen und Weiterleitungen (nur HTTP)

Nur HTTP; JavaScript-Weiterleitungen prüft der Owner (E3).

| Start-Adresse | `Location`-Sprünge | End-Adresse | Status | End-Origin |
|---|---|---|---|---|
| `https://instagram.com/accounts/login/` | 301 → `https://www.instagram.com/accounts/login/` | `https://www.instagram.com/accounts/login/` | 200 | `https://www.instagram.com` |
| `https://www.instagram.com/accounts/login/` | keine | dieselbe | 200 | `https://www.instagram.com` |
| `https://discord.com/login` | keine | dieselbe | 200 | `https://discord.com` |
| `https://slack.com/signin` | keine | dieselbe | 403 | nicht prüfbar mit curl |
| `https://mastodon.social/auth/sign_in` | keine | dieselbe | 200 | `https://mastodon.social` |
| `https://news.ycombinator.com/login` | keine | dieselbe | 200 | `https://news.ycombinator.com` |
| `https://github.com/login` | keine | dieselbe | 200 | `https://github.com` |

Folgen für die Voreinstellungen der Erweiterung (`LOGIN_PRESETS`):

- Voreinstellung erhalten: `instagram` (`https://www.instagram.com/accounts/login/`, die Adresse ohne `www` leitet dorthin um),
  `discord` (`https://discord.com/login`), `hackernews` (`https://news.ycombinator.com/login`), `github` (`https://github.com/login`).
- Keine Voreinstellung: `slack` (curl bekommt 403, und die Anmeldung läuft ohnehin auf der Adresse des eigenen Workspace),
  `mastodon` (jede Instanz hat ihre eigene Adresse; `mastodon.social` war nur ein Beispiel) und alle übrigen Dienste (nicht geprüft).

### Chrome-Schnittstellen, auf die sich die Erweiterung stützt

Quelle ist jeweils die Seite unter `https://developer.chrome.com/docs/extensions/…`, gelesen am 2026-12-07.

| # | Annahme | Ergebnis | Beleg (wörtlich) |
|---|---|---|---|
| F1 | `scripting.executeScript` nimmt `documentIds` (Chrome 106+), nicht zusammen mit `frameIds` | bestätigt | `reference/api/scripting`: "documentIds string[] optional, Chrome 106+ … The IDs of specific documentIds to inject into. This must not be set if `frameIds` is set." und "You cannot specify both the `"frameIds"` and `"allFrames"` properties." Zur Kombination `documentIds` + `allFrames` sagt die Seite nichts; die Erweiterung setzt `allFrames` nie. |
| F2 | `webNavigation.onCommitted` / `onDOMContentLoaded` liefern `documentId` und `frameId` | bestätigt | `reference/api/webNavigation`: "documentId … Chrome 106+ … A UUID of the document loaded." und "frameId … 0 indicates the navigation happens in the tab content window; a positive value indicates navigation in a subframe." |
| F3 | `scripting.registerContentScripts`: `persistAcrossSessions` Standard true; `matches` nur mit erteilter Host-Freigabe; `runAt` | teilweise bestätigt | `reference/api/scripting`: "Specifies if this content script will persist into future sessions. The default is true." und "The preferred and default value is `document_idle`." und "allFrames … Defaults to false, meaning that only the top frame is matched." `develop/concepts/content-scripts`: "To inject a content script programmatically, your extension needs host permissions for the page it's trying to inject scripts into." **Nicht gefunden:** ein Satz, dass eine zur Laufzeit erteilte optionale Host-Freigabe für `registerContentScripts` genügt. Das entscheidet Abnahme-Prüfung 2. Die Erweiterung registriert mit `document_idle`. |
| F4 | `storage.session` ist für Content-Scripts nicht sichtbar, solange `setAccessLevel` dafür nie aufgerufen wird (die Erweiterung ruft es nur für `storage.local` auf, mit `TRUSTED_CONTEXTS`) | bestätigt | `reference/api/storage`: "Session storage holds data in memory while an extension is loaded. The storage is cleared if the extension is disabled, reloaded, updated, and when the browser restarts. By default, it's not exposed to content scripts, but this behavior can be changed by calling `browser.storage.session.setAccessLevel()`." |
| F5 | `alarms.create` mit `delayInMinutes` ≥ 0,5 (Chrome 120+) | in dieser Form nicht gefunden, ohne Folgen | `reference/api/alarms` nennt heute eine andere Grenze: "Chrome limits alarms to at most once every second but may delay them an arbitrary amount more." Die Erweiterung braucht nur 15 Minuten, das liegt über jeder genannten Grenze. |
| F6 | `runtime.MessageSender` hat `origin` (Chrome 80+), `frameId`, `tab`, `url`, `id` | bestätigt | `reference/api/runtime`: "origin string optional, Chrome 80+ … The origin of the page or frame that opened the connection." "frameId … 0 for top-level frames, positive for child frames. This will only be set when `tab` is set." "id … The ID of the extension that opened the connection, if any." "tab … will only be present when the connection was opened from a tab (including content scripts)". "url … The URL of the page or frame that opened the connection." |
| F7 | `idle.onStateChanged` meldet `"locked"` | bestätigt | `reference/api/idle`: "Fired when the system changes to an active, idle or locked state. The event fires with "locked" if the screen is locked or the screensaver activates, "idle" if the system is unlocked and the user has not generated any input for a specified number of seconds, and "active" when the user generates input on an idle system." Der Standard für "idle" sind 60 Sekunden ("The default interval is 60 seconds."); die Erweiterung stellt das Intervall deshalb auf die Sperrzeit von 15 Minuten. |
| F8 | `action.setBadgeText` / `setTitle` nehmen `tabId` | bestätigt | `reference/api/action`: "tabId … Limits the change to when a particular tab is selected. Automatically resets when the tab is closed." |
| F9 | `permissions.request` nur aus einer Nutzeraktion; Host-Muster müssen in `optional_host_permissions` stehen | bestätigt | `reference/api/permissions`: "Permissions must be requested from inside a user gesture, like a button's click handler." und "If you want to request hosts that you only discover at runtime, include `"https://*/*"` in your extension's `optional_host_permissions` field. This lets you specify any origin in `Permissions.origins` as long as it has a matching scheme." |
| F10 | Mit Host-Freigabe unterliegt der `fetch` der Erweiterung für diesen Host nicht CORS | bestätigt | `develop/concepts/network-requests`: "Extension origins aren't so limited. A script executing in an extension service worker or foreground tab can talk to remote servers outside of its origin, as long as the extension requests host permissions." und "If the extension attempts to request content from a security origin other than its own, … this will be treated as a cross-origin request unless the extension has host permissions." Dazu der Quelltext unter F11. |
| F11a | Ein `fetch` des Service Workers mit POST/PUT/DELETE trägt `Origin: chrome-extension://<id>` | Doku: nicht gefunden. Chromium-Quelltext: bestätigt | siehe unten |
| F11b | Vor einer solchen Anfrage kommt kein CORS-Preflight (`OPTIONS`) | Doku: nicht gefunden. Chromium-Quelltext: bestätigt | siehe unten |

Zu den Match-Mustern (für `hostPattern`): `develop/concepts/match-patterns`: "Match patterns match all ports unless an explicit
port is specified." Ein Muster ohne Port gilt also für jeden Port des Hosts. Die Erweiterung vergleicht deshalb bei jeder Nachricht
der Distill-Seite zusätzlich den vollständigen Origin samt Port.

### F11 im Chromium-Quelltext

Die Chrome-Dokumentation sagt zu `Origin`, Preflight und `Sec-Fetch-Site` bei Anfragen einer Erweiterung nichts. Gelesen wurde
deshalb der Chromium-Quelltext, Stand `main` bei Commit `a357d31e` (2026-12-07), und zur Kontrolle derselbe Code im Stand der
Mindestversion Chrome 120 (Tag `120.0.6099.109`).

- **Host-Freigabe → Erlaubnisliste.** `extensions/common/cors_util.cc`, Zeilen 73–80: `CreateCorsOriginAccessAllowList` füllt die
  Liste aus `extension.permissions_data()->GetEffectiveHostPermissions()`. `extensions/browser/url_loader_factory_manager.cc`,
  Zeilen 109–125: für Erweiterungsprozesse und ihren Service Worker gilt `params->unsafe_non_webby_initiator = true`, mit dem
  Kommentar "This will allow CORS and ORB implementations to consult `OriginAccessList` for extension-origin-specific permissions."
- **Kein CORS-Kennzeichen, also kein Preflight (F10, F11b).** `services/network/cors/cors_url_loader.cc`, Zeilen 1566–1592:
  `SetCorsFlagIfNeeded` kehrt zurück, ohne `fetch_cors_flag_` zu setzen, wenn `HasSpecialAccessToDestination()` gilt, und das gilt
  bei `OriginAccessList::AccessState::kAllowed`. Zeilen 1305–1311: `CheckPreflightRequired` liefert
  `needs_preflight.has_value() && fetch_cors_flag_`. Ohne Kennzeichen gibt es keinen Preflight, auch nicht wegen der Kopfzeilen
  `Authorization` und `X-Distill-Request` oder des JSON-Körpers.
- **`Origin` bei Schreibzugriffen (F11a).** Dieselbe Datei, Zeilen 1198–1254: `ShouldIncludeOriginHeader` liefert true, wenn die
  Methode weder `GET` noch `HEAD` ist; `MaybeSetOriginHeader` setzt dann `request_.request_initiator->Serialize()`, bei einem
  Service Worker der Erweiterung also `chrome-extension://<id>`.
- **Chrome 120:** dieselbe Logik in `cors_url_loader.cc` (Tag `120.0.6099.109`), Zeilen 817–835 (`Origin`), 859–863 (Preflight) und
  1188–1213 (Kennzeichen).

Zwei Folgen für den Server (Aufgabe A4) und die Abnahme:

1. Ein **GET** der Erweiterung trägt **kein** `Origin`. Der Server darf `Origin` auf `GET /api/vault/device/vault` nicht verlangen,
   sondern nur prüfen, wenn die Kopfzeile da ist (so plant es V6).
2. `Sec-Fetch-Site` ist bei diesen Anfragen voraussichtlich `none`: `services/network/sec_header_helpers.cc`, Zeilen 117–135
   ("Privileged requests initiated from a "non-webby" context will send `Sec-Fetch-Site: None` while unprivileged ones will send
   `Sec-Fetch-Site: cross-site`."); in Chrome 120 Zeilen 92–101.

### Offen für die Abnahme (E3)

Quelltext ist kein laufender Browser. Diese Punkte zeigt erst die Abnahme:

- Die echten Kopfzeilen `Origin` und `Sec-Fetch-Site` von `POST /api/vault/device/pair` und `GET /api/vault/device/vault`, und dass
  kein `OPTIONS` erscheint (Prüfung 3).
- Lokaler Betrieb (`http://127.0.0.1` oder `http://localhost`): In Chrome 120 kann zusätzlich ein Preflight wegen "Private Network
  Access" entstehen (`cors_url_loader.cc`, Tag `120.0.6099.109`, Zeilen 861–864), neuere Versionen kennen dafür die Freigabe
  "Local Network Access". Ob das eine Anfrage der Erweiterung an die eigene Maschine betrifft, wurde nicht geprüft.
- Die Registrierung des Content-Scripts mit einer zur Laufzeit erteilten Host-Freigabe (Prüfung 2).
- Die Dauer von PBKDF2 mit 1 000 000 Runden in Chrome (Prüfung 1).
- JavaScript-Weiterleitungen der Login-Seiten (Prüfung 4).
