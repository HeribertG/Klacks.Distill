# Distill Kanal-Tresor (browser extension)

A Manifest V3 extension for Chrome and Edge (version 120 or newer) that keeps the web logins of the services whose messages Distill
shows (17 service keys, see `src/shared/vault-service-keys.ts`) in a vault that Distill stores but cannot read. It fills a login form
once, on the owner's click, and never submits it. The owner guide (German) is `docs/channel-vault.md` in the repository root; the
routes it talks to are in `docs/api.md` ("Browser extension (channel vault)").

The extension has no runtime dependencies: no bundler output, no npm package at run time. TypeScript is compiled with `tsc` alone.
Dev dependencies are pinned to exact versions with a lockfile. Licence: AGPL-3.0-only.

## Build and load

```
cd Klacks.Distill.Extension
npm ci
npm run typecheck
npm test
npm run build
```

`npm run build` writes `dist/` (compiled modules plus `static/`: manifest, translations, pages and the icons in `static/icons`, drawn
from the Distill logo). In Chrome open `chrome://extensions` (Edge: `edge://extensions`), switch on the developer mode, choose "Load
unpacked" ("Entpackte Erweiterung laden") and pick the folder `dist`. There is no store listing; owners get the built folder as a zip
from Distill (Settings, "Kanal-Tresor", download icon), which `deploy/build-release.sh` packs into every release. Node.js
`^22.22.3 || ^24.15.0`.

The manage page (options page) shows a state card with the one next step (not connected, no vault password yet, locked, unlocked),
a collapsed help per section, the password change under its own disclosure, the list of logins with an add form that opens on demand,
and in-page questions before disconnecting or deleting. "Fill this tab" answers which case stopped it (`no-entry`, `wrong-address`,
`no-form`, `refused` for a form that sends elsewhere, `not-allowed` for an injection the browser refused) and writes the reason to the
service worker console (`src/background/fill-log.ts`): outcome, page origin, the browser's error text and, when no login matched, the
number of entries and their login origins; never a user name, password or key.
CI (`.github/workflows/extension-ci.yml`) runs `npm ci`, `typecheck`, `test`, `build` and the guard specs over the built folder.

## Architecture in ten lines

1. **Crypto format v1 (WebCrypto only).** The vault password derives a key-encryption key with PBKDF2-SHA256 (default 1,000,000
   iterations, allowed range 600,000 to 10,000,000, salt 16 bytes, checked by `assertKdfAllowed` before every derivation). That key
   wraps a random 256-bit vault key with AES-256-GCM (12-byte nonce, 48-byte wrapped key). Each entry is AES-256-GCM under the vault key
   with a fresh nonce; its plaintext is UTF-8 JSON with exactly `v`, `loginUrl`, `username`, `password`, `siteOrigins`. No fallback, no
   other format.
2. **Both AAD strings (`src/crypto/aad.ts`).** Wrap: `distill-vault/v1|wrap|<vaultId>|<algorithm>|<iterations>|<salt in Base64>`.
   Entry: `distill-vault/v1|entry|<vaultId>|<entryId>|<version>|<serviceKey>`. A server that swaps, relabels or downgrades breaks the
   decryption.
3. **Storage.** `chrome.storage.local` holds the pairing (`pairing`: Distill origin, device id, device token, a refused flag) and the
   unlock back-off (`unlockBackoff`); it is closed to content scripts at every service worker start (`TRUSTED_CONTEXTS`).
   `chrome.storage.session` (memory only, never given to content scripts) holds the unlocked key (`unlocked`), its end of validity
   (`unlockedUntil`) and a pending fill (`pendingFill`, never a secret).
4. **Lock.** `LockController`: auto-lock after 15 minutes without use (one alarm plus a stored end of validity checked on every read),
   on computer lock or idle, and by hand. Locking clears the session storage.
5. **Pairing.** The owner creates a one-time code in Distill; the options page sends it with a device name to
   `POST /api/vault/device/pair` and keeps the returned device token. Every later request carries `Authorization: Bearer
   distill_vault_...` and `X-Distill-Request: 1`, no cookies, no redirects, and ends after 15 seconds. A local Distill forwards
   `http://localhost` to its own address (308, by default `http://127.0.0.1:5080`), so pair with that address: a pairing with
   `http://localhost` fails as a network error and must be made again.
6. **Message routing (`sender-classifier.ts`, `router.ts`).** The sender decides, never a field of the message: the extension's own
   pages may send page commands; the paired Distill page (top frame, exact origin with port) may propose exactly one thing,
   `open-entry` with a service key and a link; every other sender is ignored. Only the extension's own pages can read the password
   of one login (`entry-password`, by entry id): the edit form shows it masked, an eye icon reveals it, and changing the login address
   or the sites takes it out of the field again.
7. **Trigger 1: "Fill this tab".** The toolbar popup or Alt+Shift+L injects once into the top frame of the active tab, only when an
   entry has exactly that tab's origin.
8. **Trigger 2: the Open link in Distill.** `src/content/distill-page.ts` runs only in the paired Distill page, on a trusted primary
   click on a link with `data-distill-vault-service`; it holds the click back and asks the service worker. The worker opens the link
   itself only when the vault is unlocked, an entry for that service decrypts, the link's exact origin is one of the entry's
   `siteOrigins`, and the host permission exists, within 1.5 seconds; otherwise the page replays the click and the link opens as usual.
9. **Fill state machine (`pending-fill.ts`, `fill-coordinator.ts`).** A pending fill belongs to the opened tab and lasts 60 seconds.
   Navigations of other tabs and subframes are ignored; a top-frame navigation outside the entry's site origins drops it. On a ready
   top document on the exact login origin (first fill: exact path of the stored login address) a dry run without a secret looks for a
   login form; only then is the entry decrypted and injected, pinned to that `documentId`, after lock and deadline were checked again.
   The pending fill is removed before the injection and returns only for the password step of a two-step login.
10. **In the page (`fill-in-page.ts`).** Self-contained function: re-checks top frame and origin, refuses a form whose `action` or
    `formaction` leaves the origin, sets the values with the native setter, fires `input` and `change`, never submits or clicks.

## Security rules the guard specs enforce (`test/guards/`)

- Every `.ts` file under `src` and the scripts start with the copyright header; one type per file.
- Forbidden in the sources: dynamic code evaluation, `allFrames`, form submission (`.submit()`, `.requestSubmit()`), `.click()` (except
  the one replayed click of the Distill page script), HTML string insertion (`innerHTML`, `outerHTML`, `insertAdjacentHTML`) and the
  document-level stream write, `localStorage`, `sessionStorage`, the page's main world for injected code, the external-message
  listeners, `console.log`, widening the storage access level to untrusted contexts, and any `setAccessLevel` call other than the one
  that closes local storage.
- The manifest: Manifest V3, Chrome 120 or newer, exactly the planned permissions, no host permission up front (only optional hosts,
  requested per exact host after a click), the CSP `script-src 'self'; object-src 'none'; base-uri 'none'`.
- Every translation key the manifest, the code and the pages name exists in all four languages; every service key has a label; login
  suggestions exist only for known services and are HTTPS addresses.

Other rules kept by design and tested in `test/`: never fill on page load, in a subframe or after a redirect to another origin; never
send a password to a page; the server only ever receives ciphertext, nonces, key-derivation parameters and service keys.
