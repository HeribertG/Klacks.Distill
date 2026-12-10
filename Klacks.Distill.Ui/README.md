# Klacks.Distill.Ui

Angular web UI of Klacks Distill, served by the API on its own origin (`http://127.0.0.1:5080`). Licence: AGPL-3.0-only.

- Install: `npm ci`
- Development: start the API, then `npm start` and open `http://localhost:4200` (the dev server forwards `/api` to the API, so the session cookie stays on one origin).
- Production build: `npm run build` first checks the tab icons in `public/` against their generator, then writes into `../Klacks.Distill.Api/wwwroot` (git-ignored) and checks the index file against the API's Content-Security-Policy.
- Tab icons: `node scripts/generate-favicons.mjs` draws `public/favicon.svg`, `favicon.ico` (32 px) and `apple-touch-icon.png` (180 px) from the logo paths of `icon-logo.component.ts` (badge like the vault extension icon); run it again after changing the logo, `--check` only compares.
- Staging build: `npm run build:staging` writes into `dist/staging` (git-ignored) and checks that index file; `scripts/start-distill.ps1` uses it and moves the result into `wwwroot` only after it succeeded, because the Angular builder empties its output folder before it builds.
- Checks: `npx ngc -p tsconfig.app.json --noEmit`, `npx tsc --noEmit -p tsconfig.spec.json`, `npm test`, `npm run lint`.

## Manual checks

Real browser behaviour cannot be proven by the unit specs (they check the attributes and the separate hidden identity of the secret fields, not what Chrome or Edge do with them).

- After adding a mailbox with a password and after saving an API key, the browser must not offer to update the saved password of `owner` (the Distill sign-in).
- After connecting a Slack account and after renewing its key, the browser must not offer to save or update any password; the key field is empty again after every answer.
- Microphone test card (settings, section "Sprache"), in a real browser (the specs use fakes, jsdom has no audio): the permission prompt appears once, the device names appear afterwards, the level meter moves while speaking, the playback is audible, and after leaving the settings page the browser shows no recording indicator any more. In Firefox the recording still works when the microphone does not allow 16 kHz.
- "Open the original" on a Slack note opens Slack in a new tab; the Distill tab stays where it was and the new tab gets no referrer (check in the developer tools that `document.referrer` is empty there).
- "Im Original öffnen" on a note of a Microsoft mailbox with "Öffnen in Outlook" set up (the icon button of the card, the same on every tab): a blank tab opens at once and turns into Outlook on the web with exactly that mail; the Distill tab stays; the new tab has no opener (`window.opener` is `null` in its developer tools) and no referrer. With the pop-up blocker set to block everything, a toast says that the browser blocked the new tab and the icon becomes a plain link: pressing it again opens the mail.
- Settings, section "Konten", Microsoft mailbox: the envelope icon ("Öffnen in Outlook einrichten") opens the code dialog with the explanation of "Read user basic mail"; after entering the code at Microsoft the list shows "Open in Outlook: set up" and the Outlook note button works without any further step. If Microsoft shows `invalid_request` / `redirect_uri` on the first pass, entering the same code again must work. The icon is disabled while the mailbox needs a new sign-in.
- Settings, section "Konten", plus icon, "Mastodon" (needs the owner's own instance, no token is touched by the build or the specs): the three steps read well in all four languages; the instance field refuses `http://`, a port, a path, an IP address, a one-word name and `.local` names with a sentence before anything is sent; the access token field is a password field that the browser does not offer to save; after a refused or an accepted answer it is empty. The rights `read:notifications` and `profile` can be selected and copied. After connecting, the last screen names the account and the instance, and says that Distill cannot prove that the key only reads when `scopesProven` is false. A note of that account on the notes page and on the dashboard has the open icon on the instance of its account only; whether `/web/statuses/<id>` really opens the post is the open question U6 of the supervised run (the tooltip promises nothing).
- Mastodon account row: instance host shown as text, key icon (highlighted after "Needs reconnecting"), mode icon with the Mastodon sentence, delete text says nothing is deleted at Mastodon and that the application stays in the instance.
- "In Gmail suchen" opens Gmail with a search whose result is the mail; "Postfach öffnen" (GMX, WEB.DE, iCloud) opens only the provider's start page, and its tooltip says so.
- Licence page `/licence` (open without a session; linked from the footer and from the sign-in page): names AGPL-3.0-only, links the source code (a development build links the repository, a release build the tag `v<version>`), the full licence text and the page `/licence/third-party` "Lizenzen der verwendeten Bausteine" (also open without a session). The repository link points to a repository that is still private until the owner makes it public; check all three links in a built and served bundle, also from a deep route such as `/notes`.
- The same small icon sits at the end of each row of "Wichtigste Notizen" on the dashboard (before the arrow to the notes); a row without an open action keeps the empty room of the icon, so no row is shifted against another.

## Note retention hint

The texts that name the 90 days of the note retention (`NOTE_RETENTION_DAYS`) always show the number; they do not know the emergency brake `Distill:NotePurgeEnabled` (the API does not expose it), so with the purge switched off they are wrong.

## Speech input: microphone test and the section "Sprache"

The card "Mikrofon & Spracherkennung Test" in the settings section "Sprache" (a third card next to "Spracherkennung" and "Sprachausgabe"; it used to be a tile of the profile page) lets the owner choose a microphone (kept in the browser under `distill.audio-input-device`; names appear after the microphone was allowed once), run a check of four lines (secure context, `getUserMedia`, a real microphone request, the speech recognition from `GET /api/speech/status`), and record at most 5 seconds. The recording is cut to mono 16-bit PCM WAV at 16 kHz (resampled when the browser cannot open a 16 kHz context), checked against the 10 485 760 bytes of the API, sent once to `POST /api/speech/transcribe` in the language of the page, and the returned text is shown. The audio lives in memory only: it is replaced by the next recording and dropped, with the microphone, the timer and the playback, when the card ends, also while the permission prompt is still open. Nothing is written to the browser except the chosen microphone id.

The settings section "Sprache" has these cards side by side (they wrap only in a narrow window and grow with their content): "Spracherkennung" with the engine ("Keine" or "Lokal (Klacks.Stt)"; no cloud engine exists), the speech pause and the state of the service from `GET /api/speech/status`, and "Sprachausgabe", plus the microphone test described above. There is no address, no key and no save button: the API knows the address of Klacks.Stt from its configuration (the start script hands it over), and every change saves itself (a select on change, the slider when it is let go). Without a stored row the engine is "Lokal (Klacks.Stt)" and answers are read aloud. **Klacks.Stt is not part of Distill: it has to be installed separately** (see its README; `start-distill.ps1` starts it together with Distill when it is set up under `%USERPROFILE%\.klacks\stt\app`); without it the cards say that the speech recognition on this computer is not running and that the Distill start script starts it.

Content-Security-Policy findings (`SecurityHeaderValues.cs`: `default-src 'self'; script-src 'self'; …`, no `media-src`, no `worker-src`): an `<audio>` element with a blob address is blocked, so the playback uses the Web Audio API (`AudioBufferSourceNode`). An AudioWorklet module is governed by `script-src 'self'`, so a blob or data module is blocked and only a separately served JavaScript file would load; the capture therefore uses a `ScriptProcessorNode` (deprecated, but supported by every current browser and free of an extra script file).

## Third-party code and origin of copied files

Checked on 2026-11-27 against the installed packages in `node_modules` and the files of `Klacks.Ui` (same author, AGPL-3.0-only). Paths below `src/` here and below `C:\SourceCode\Klacks.Ui\src\` there are the same unless a different source path is named. "Unchanged lines" is the share of non-blank lines of our file that also occur in the source file.

### Copied from Klacks.Ui and trimmed

| File here (below `src/`) | Source (below `Klacks.Ui/src/`) | What was changed |
|---|---|---|
| `assets/standard-styles/modal-buttons.scss`, `pagination.scss`, `required-field.scss`, `standard-bootstrap-accents.scss`, `standard-button.scss`, `standard-controls.scss`, `standard-modal.scss`, `standard-tabs.scss`, `typography.scss` | same paths | none (byte-identical, checked by hash) |
| `assets/standard-styles/standard-search-input.scss` | same path | none (byte-identical, checked by hash); included once in `src/styles.scss` instead of by the component |
| `assets/standard-styles/colors.scss` | same path | the six `$voiceState…` variables removed |
| `assets/standard-styles/color-themes.scss` | same path | none (byte-identical, checked by hash): all eight themes since 2026-11-27 (light, dark, high-contrast, blue, warm, oled, dimmed, klacks) |
| `assets/standard-styles/standard-home-page.scss`, `standard-card-interior.scss`, `standard-dashboard.scss`, `nav-collapse.scss` | same paths | none (byte-identical, checked by hash); `standard-dashboard.scss` has no user yet (the sister product's profile page does not load it either) |
| `styles.scss` (rule `.bottom-border-space`) | `styles.scss` lines 100-102 | none |
| `app/presentation/auth/_auth-card.scss` | same path | the background image replaced by `var(--backgroundColorWindow)` (95% unchanged lines) |
| `app/presentation/shared/password-input/` (`.ts`, `.html`; `.scss` byte-identical) | same folder | translated aria-labels, `signal` for the shown state, `name` and `maxLength` inputs, later the toggle labels as inputs (44% and 68% unchanged lines at the copy) |
| `app/presentation/shared/simple-pagination/` (`.ts`, `.html`; `.scss` byte-identical) | same folder | `page` is a `model()` signal, default label key, later the translated labels of the direction links (54% and 78% unchanged lines at the copy) |
| `app/presentation/shared/refresh-button/refresh-button.component.ts` (`.html` byte-identical) | same folder | one comment shortened, `standalone: true` removed (96% unchanged lines) |
| `app/presentation/shared/search-input/` (`.ts`, `.html`, `.spec.ts`; `.scss` without the `@use` of the style partial) | same folder | `klacksyTarget` input and both `data-klacksy-target` attributes removed; translated `aria-label` of the input (new input `ariaLabelKey`) and of the button (`search.submit`); `maxLength` input; the debounce waits through the `WAIT` token instead of `timer()`, so the spec needs no fake timers; `standalone: true` and `CommonModule` removed (82%, 90% and 66% unchanged lines) |
| `app/presentation/toast/toast.service.ts`, `toast.interface.ts` | same files | interface trimmed to text, class name and delay and renamed from `IToast` to `Toast`; service logic kept (68% and 86% unchanged lines at the copy) |
| `app/color-themes-global-only.guard.spec.ts`, `copyright-header.guard.spec.ts`, `one-class-interface-per-file.guard.spec.ts`, `source-file-size.guard.spec.ts`, `toast-translated-text.guard.spec.ts` | `app/` with the same names | adapted to the folders and rules of this app (65% to 91% unchanged lines) |
| `app/testing/source-files.testing.ts`, `one-class-interface-per-file.testing.ts`, `source-file-size.testing.ts` | `app/source-files.testing.ts`, `app/one-class-interface-per-file.testing.ts`, `app/source-file-size.testing.ts` | the first with all lines unchanged, the other two with small adaptations (95% and 90% unchanged lines) |

### Modelled on Klacks.Ui, largely rewritten

These files started from a Klacks.Ui file but share less than 60% of their lines with it; they are listed because their structure comes from there.

| File here (below `src/`) | Model (below `Klacks.Ui/src/`) | Unchanged lines |
|---|---|---|
| `app/presentation/auth/login/` and `app/presentation/auth/setup/` (`.ts`, `.html`, `.scss`, `.spec.ts`) | the files of the same names | 19% to 50% |
| `app/layer-dependencies.guard.spec.ts`, `app/testing/layer-dependencies.testing.ts` | `app/layer-dependencies.guard.spec.ts`, `app/layer-dependencies.testing.ts` | 33% and 29% |
| `app/cookie-only-session.guard.spec.ts`, `app/write-retry.guard.spec.ts` | the files of the same names | 47% and 54% |
| `app/presentation/shared/confirm-dialog/` | `app/presentation/modal/deletewindow/` | new component, only the idea of the dialog follows the model |
| `app/presentation/workplace/profile/profile-home/`, `profile-custom-setting/` (`.html`, `.scss`) | `app/presentation/workplace/profile/profile-home/`, `profile-custom-setting/` | 50% to 97%; two tile rows (the second under the heading "Anmeldung und Sicherheit") instead of one, `h1`/`h2` with `margin: 0`, no `standard-controls` (global here) and no `toggle-switch` (not in Distill) |
| `app/presentation/workplace/profile/profile-password/` | the custom-setting card | new tile in the same frame |
| `app/presentation/workplace/speech/speech-microphone-test-card.*` | `app/presentation/workplace/profile/profile-microphone-test/` | only the idea (device picker, four check lines, record and play); no code copied: no Whisper and no browser speech engine, a service with the page logic, the WAV encoder and the audio access in separate files, icon commands, the result from Distill's own route |
| `app/presentation/workplace/profile/profile-picture/`, `profile-picture-crop-dialog/` | `app/presentation/workplace/profile/profile-picture/` (plain upload, round 200 px picture) | new tile in the same frame; the sister tile only uploads, this one checks the file by its first bytes, size and pixel size, then opens a crop dialog (round mask, move, zoom, keys) and sends a 256x256 JPEG made in the browser (re-encoding drops metadata); the picture is shown from `/api/profile/picture`, nothing is stored in the browser |
| `app/infrastructure/i18n/distill-translate-loader.ts`, `src/build-info.ts` | `app/infrastructure/i18n/klacks-translate-loader.ts`, `build-info.ts` | 34% and 55%; no plugin texts, plain `BuildInfo` interface (no injection token) |
| `app/domain/constants/theme-options.constants.ts` | `AVAILABLE_THEMES` in `app/presentation/services/theme.service.ts` | order kept, labels as i18n keys instead of English text |
| `app/presentation/icons/icon-user`, `icon-address-book`, `icon-setting`, `icon-refresh`, `icon-sign-out` (`.component.ts`) | `app/presentation/icons/icon-user`, `address-book`, `icon-setting`, `icon-refresh-schedule`, `icon-sign-out` | the SVG shapes and their opacities unchanged; ids and invisible bounding boxes dropped; every shape painted in `currentColor`; a `selected` input instead of the imperative `ChangeColor()` (owner decision 2026-11-27: the route decides the selected icon, not the last click) |
| `app/presentation/icons/icon-notes.component.ts`, `icon-tray.component.ts` | none (the owner's drawing, given 2026-11-27) | painted like the nav icons |
| `app/presentation/icons/account-icon/` (the twelve account icons) | none | `mail-*` and `chat-*`: SVGs the owner gave 2026-11-27 (the same icon family as the sister product's icons); `network-*`: drawn for Distill in that style (generic symbols, no brand logos); every shape in `currentColor` at full or 30 % opacity |
| `assets/images/login-background.jpg` with `app/presentation/auth/_auth-card.scss` | `assets/png/login-background.png` and the background of `app/presentation/auth/_auth-card.scss` | the owner's darkened JPEG of the sister product's sign-in photo (a person at a laptop), chosen by the owner 2026-11-27; **source and licence of the photo not recorded: clarify (stock licence that allows redistribution, model release) before this repository goes public, otherwise replace it** |
| `app/presentation/icons/nav-icon-color.service.ts` | `app/presentation/services/nav-icon-color.service.ts` | one `colorFor(selected)` method that also reads the theme signal, so a colour follows a theme switch |
| `app/presentation/icons/icon-logo.component.ts` | `app/presentation/icons/icon-logo.component.ts` | only the colouring (ring in `--iconSelectedColor` at 0.6, mark in `--iconStandartColor` at 0.4); the drawing is the owner's Distill logo (draft of 2026-11-27) |

The nav icons are the owner's icons of the sister product (owner, 2026-11-27: bought long ago, his, mostly modified by him). Nothing else was copied: no images, photos, logos or flags (the remaining small icons in buttons come from `@fortawesome/free-solid-svg-icons`), no fonts of Klacks (the font is `@fontsource/roboto`), no Klacks text. `src/assets/` holds the SCSS files named above and the four language files in `assets/i18n/` (de, en, fr, it; fr and it machine-translated and checked, shared terms taken from the sister product's fr/it files). A new text needs all four files; the catalogue guard checks this.

### Packages that end up in the delivered files

Licences as declared in each package's own `package.json` (`license`) and checked against the `LICENSE` file shipped in the package. The page `/licence/third-party` "Lizenzen der verwendeten Bausteine" (linked from the footer and the licence page) is a document like the privacy page of Klacks: one numbered section with a table (component, version, licence) per part, then every distinct licence text once with the components it applies to. The parts are web interface (npm), server (the .NET runtime, MIT on Linux and macOS and the .NET Library License on Windows, and the NuGet runtime packages of a release publish) and helper programs (Go modules for Windows, Linux and macOS; for the Signal helper also its Rust crates, the Rust standard library and the statically linked Windows runtimes). The page reads `src/assets/licences/third-party-licences.json`; the same texts as plain files (`web.txt`, `server.txt`, `helpers.txt`) sit next to it in the repository, for the notices next to the helper programs; they are not part of the web build. Both are written by `node scripts/generate-third-party-licences.mjs` (repository root); run it by hand after every dependency change. The guard `ThirdPartyLicencesGuardTests` fails when a direct NuGet or npm dependency is missing from the catalogue. Build and test tools (`@angular/build`, `@angular/cli`, `vitest`, `jsdom`, `eslint` and others) are not part of the delivered files and are not listed.

| Package (installed version) | Licence | Licence file in the package |
|---|---|---|
| `@angular/common`, `compiler`, `core`, `forms`, `localize`, `platform-browser`, `router` (22.3.0) | MIT | yes |
| `@ng-bootstrap/ng-bootstrap` (21.0.0) | MIT | yes |
| `bootstrap` (5.3.9; only its SCSS is compiled into our stylesheet, no JavaScript) | MIT | yes |
| `@popperjs/core` (2.11.8) | MIT | yes (`LICENSE.md`) |
| `@ngx-translate/core` (15.0.0) | `package.json` says "SEE LICENSE IN LICENSE", but the installed package ships **no** licence file; the generator takes the upstream MIT text from `scripts/third-party-licences/upstream/`. The upstream repository https://github.com/ngx-translate/core has an MIT licence file (copyright 2018 Olivier Combe, 2024 Andreas Löw / CodeAndWeb GmbH), read on 2026-11-27. | no |
| `@fortawesome/angular-fontawesome` (5.1.0) | MIT | yes |
| `@fortawesome/fontawesome-svg-core` (7.3.1) | MIT | yes (`LICENSE.txt`) |
| `@fortawesome/free-solid-svg-icons` (6.7.2) | CC-BY-4.0 for the icons and MIT for the code. Attribution: "Font Awesome Free by Fonticons, Inc. - https://fontawesome.com" | yes (`LICENSE.txt`) |
| `@fontsource/roboto` (5.3.0) | SIL Open Font License 1.1 (the font files); the package declares only OFL-1.1 | yes |
| `rxjs` (7.8.2) | Apache-2.0 | yes (`LICENSE.txt`) |
| `zone.js` (0.15.1) | MIT | yes |
| `tslib` (2.9.1) | 0BSD | yes (`LICENSE.txt`) |

`package-lock.json` pins the versions; a later `npm ci` installs exactly these.
