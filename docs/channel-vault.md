# Kanal-Tresor

Der Kanal-Tresor ist eine Browser-Erweiterung (Chrome/Edge, Manifest V3), die deine Web-Anmeldungen für die Dienste speichert, deren
Nachrichten Distill zeigt. Dieses Dokument wird mit dem Bau vervollständigt. Der erste Abschnitt hält fest, was vor dem Bau ohne
Browser geprüft wurde.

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

## Ein Knopf: Vertrag zwischen Distill-Seite und Erweiterung (Owner-Entscheid 2026-12-07)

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

Stand der Oberfläche am 2026-12-07 (für Gruppe A): Der Öffnen-Knopf hat drei Formen. Nur der direkte `https`-Link (`<a target="_blank">`)
erreicht den Tresor. Der Programm-Link (`tg://`) und der Knopf, der die Adresse erst auf Anfrage holt (`<button>`, Outlook), tun es
nicht. Bei Mail-Benachrichtigungen eines Dienstes führt der heutige Link ins Postfach (Gmail), nicht zum Dienst; ein solcher Link
liegt nie in den Seiten des Eintrags und wird deshalb nie vom Tresor geöffnet.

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
