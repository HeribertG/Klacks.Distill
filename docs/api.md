# Klacks.Distill local API

This file is the current contract of the API for the web UI and the scripts; the code wins when they differ.

## General rules

- JSON with camelCase names; enums are strings; times are UTC ISO 8601; dates `yyyy-MM-dd`.
- **Request guard:** every request that is not `GET`, `HEAD` or `OPTIONS` must carry `X-Distill-Request: 1` (on every path, also outside `/api`), and a request marked `Sec-Fetch-Site: cross-site` is refused on **every path**, whatever its method, **except a `GET` or `HEAD` outside `/api`** (a UI page or file, so the UI loads from a link in a mail). Refusal: **403, empty body**. This runs before the session check. "Below `/api`" means that the first non-empty path segment is `api` in any letter case (`/api`, `/API/notes`, and also `//api/notes`, `///api/notes`), not `/apix` and not `/x/api`.
- **Paths with leading slashes before `api`** (`//api/notes`, `///api/x.js`) are API paths for the guard and the cache header, but not routes: they answer **404 with and without a session** (after the guard, so a cross-site read of one is 403), never the index page, never a file, never a controller. Dot segments (`/./api/notes`) and percent-encoded letters (`/%61pi/notes`) are resolved by the server before the application sees the path, so they reach the same route as `/api/notes`.
- **Session:** every route except the four anonymous session routes (`GET /api/session`, `POST /api/session/setup`, `POST /api/session/login`, `POST /api/session/logout`) needs the cookie `distill_session` (sent by the browser automatically on the same origin). Without a valid session: **401, empty body, never a redirect.** The UI answers a 401 by showing the sign-in page (after asking `GET /api/session`). A guard test (`AnonymousEndpointGuardTests`) fails on any other anonymous endpoint.
- **Host names:** only `localhost` and `127.0.0.1` (any port) are accepted as the `Host` of a request (`AllowedHosts`); any other name is refused with 400, so a web page on another name that resolves to 127.0.0.1 cannot talk to the API (DNS rebinding). **That 400 is written by the server before the application's pipeline runs**: its body is a small HTML page (`Content-Type: text/html`), and it carries none of the application's headers (no `Content-Security-Policy`, no `Cache-Control: no-store`). A browser never produces it for the UI's own origin; the UI treats it like a network error.
- The session cookie `distill_session` is `HttpOnly`, `SameSite=Strict`, `Path=/`, `Secure` only when the request is https, persistent with 14 days sliding expiry. It is checked against the owner row on every request: a password change, a sign-out or a removed owner ends every session issued before.
- Validation failures: **400** with ASP.NET Core problem details; `errors` maps a key to a list of texts. **The UI decides by status code only and never shows these texts.** Keys: the **PascalCase** name of the query parameter or body property that broke a rule or has the wrong type (`PageSize`, `MinImportance`, `NoteLanguage`, `Password`); for a body that is not valid JSON (or has a value of the wrong JSON type) the key `$.<json name>` (for example `$.password`) with the fixed text `The input was not valid.`, always together with the key `input` (`The input field is required.`; `input` is the name of the body parameter, and every body route of this API names it `input`); an empty body has the key `""` (`A non-empty request body is required.`) and the key `input`. Texts: **a query value that cannot be converted repeats the submitted value** (`The value 'x' is not valid for PageSize.`, a query value is never a secret); a rule text names the field and the rule only (`The field PageSize must be between 1 and 100.`). **A refused JSON body never repeats any of its content**: the framework's parse messages quote the offending character of the body, which would leak a character of a password or key, so they are switched off (`AllowInputFormatterExceptionMessages = false`; test `RefusedBodyEchoTests` for the owner password, the mailbox password and the API key bodies: unquoted, invalid escape, wrong type, nested, unterminated, too long).
- **415** (problem details, no detail) for a route that takes a body when the request has no JSON content type (`application/json` is the one to send); a route that needs the session answers 401 first when there is none.
- **413** for a session route body over 16 KB (problem details with `status` 413, security headers, `no-store`); the server refuses it before the body is read. It is a mistake of the client, so it is not logged as an error.
- **Wrong method on a known route** (for example `DELETE /api/notes`): **404 with an empty body when signed in, 401 when not; never 405**.
- **500 when the configured time zone is invalid** (`Distill:TimeZoneId` names no time zone of this machine). The application still starts, and everything that does not need the clock works (`GET /api/session`, sign-in, the lists, `GET /api/pipeline/status`, the LLM routes). These answer 500 (problem details, no detail; nothing is stored): `POST /api/session/setup`, `POST /api/session/password`, `POST /api/source-accounts`, `GET` and `PUT /api/settings`, `POST /api/pipeline/run`, and the three Microsoft sign-in routes (`POST /api/microsoft-sign-ins`, `POST /api/microsoft-sign-ins/accounts/{accountId}`, `POST /api/microsoft-sign-ins/{signInId}/complete`; test `InvalidTimeZoneApiTests`). The UI shows its generic error and, because the cause is configuration, may add the plain hint "Check `Distill:TimeZoneId` in the configuration; the log names the exception." The background start and the timer do not fail visibly in the request: they record a failed pass (see "Page Abruf").
- **Security headers:** every response, also refusals, 401, 404, 500 and UI files, carries `Content-Security-Policy` (below), `X-Content-Type-Options: nosniff`, `X-Frame-Options: DENY` and `Referrer-Policy: no-referrer`; every answer to an API path (also a 404 for `//api/...`) also carries `Cache-Control: no-store`.
- Unknown `/api` route: 404 when signed in, 401 otherwise; never the UI's `index.html`. (A path like `//api/x` is not an `/api` route at all: 404 always, see above.)
- Lists answer `PagedList`: `{ "items": [...], "totalCount": 0, "page": 1, "pageSize": 50 }`; query `page` >= 1 (<= 100000), `pageSize` 1-100 (default 50). `totalCount` counts every entry that matches the filter, not only the page.
- Other error bodies are either empty (request guard, cookie handler) or problem details with only `type`, `title`, `status`, `traceId` (controller results under `[ApiController]`). The UI decides by status code only; no error body carries a detail text.

## Page "Anmeldung / Ersteinrichtung"

| Method | Route | Request | Responses |
|---|---|---|---|
| GET | `/api/session` (anonymous) | – | 200 `{ "state": "SetupRequired" \| "SignedOut" \| "SignedIn", "passwordMinLength": 12, "passwordMaxLength": 128 }` |
| POST | `/api/session/setup` (anonymous) | `{ "password": string }` (12–128 chars) | 204 + session cookie (signed in); 400 rule violated; 409 an owner exists already |
| POST | `/api/session/login` (anonymous) | `{ "password": string }` (1–128 chars) | 204 + session cookie; 401 wrong password; 429 locked, header `Retry-After: <seconds>`; 409 no owner yet (show setup); 400 malformed |
| POST | `/api/session/logout` (anonymous) | – | 204, cookie deleted. With a valid session it also writes a new security stamp, which ends **every** session everywhere (single owner, intended); a copied cookie stops working. Without a valid session it is a no-op that only deletes the caller's cookie. |
| POST | `/api/session/password` | `{ "currentPassword": string, "newPassword": string }` (new: 12–128) | 204 + renewed cookie (all other sessions end); 422 current password wrong; 429 locked + `Retry-After`; 400 rule violated; 401 session invalid |

The session routes refuse a body over 16 KB (`SessionRequestLimits.MaxBodyBytes`) with 413 before it is read (proven on real Kestrel: `KestrelRequestTests`; the in-memory test server does not enforce body limits).

Sign-in and password change share one brake: after 5 wrong passwords every attempt is refused with 429 for 5 minutes, also one with the right password.

## Page "Notizen"

| Method | Route | Request | Responses |
|---|---|---|---|
| GET | `/api/notes` | query: `minImportance` (1-5), `kind` (`Request`\|`Reply`\|`Notification`), `accountId` (guid), `hasDeadline` (bool), `sort` (`Importance` default \| `Received`), `search` (text, see below), `page`, `pageSize` | 200 `PagedList<NoteListItem>`; 400 |
| GET | `/api/source-accounts` | – | 200 `SourceAccountSummary[]` (for the account filter) |

`sort=Importance` orders by importance (high first), then newest received, then message id; `sort=Received` orders newest received first, then by message id. Rows that tie on every sort key therefore keep one fixed order, and paging never repeats or skips a row (`MessageRepositoryTiePagingTests`; the bulk and failed lists end on the message id the same way). Filters combine with AND.

**Text search (`search`, notes, bulk and failed lists):** the text is trimmed; empty or only white space means no search. After trimming it may have at most 100 characters and at most 5 words (split on white space); otherwise **400** with the key `Search` and the fixed text `The field Search must have at most 100 characters and at most 5 words.` (the submitted text is never repeated). Every word must occur (AND), each in at least one searched field, as a substring, ignoring letter case (PostgreSQL `ILIKE`; `%`, `_` and `\` are literal characters, never wildcards). Umlauts are not transliterated: `müller` finds `Müller`, `mueller` does not. Searched fields: notes `topic`, `gist`, `expectedAction`, `senderName`, `senderAddress`, `subject`, `sourceAccountName`; bulk and failed lists `senderName`, `senderAddress`, `subject`, `sourceAccountName`. The search combines with every other filter, the sort order and paging; `totalCount` counts the matches. No index backs it (a sequential scan; the tables are small).

`NoteListItem`: `messageRefId` (guid), `sourceAccountId` (guid), `sourceAccountName`, `platform` (`Mail` \| `LinkedIn` \| `Reddit`), `senderName`, `senderAddress`, `subject`, `receivedUtc`, `topic`, `gist`, `expectedAction` (nullable), `deadline` (date, nullable), `importance` (1-5), `kind`, `reason`.

## Page "Postfächer"

| Method | Route | Request | Responses |
|---|---|---|---|
| GET | `/api/source-accounts` | – | 200 `[{ id, displayName, host, userName, folder, isEnabled, lastSyncUtc, lastError, authKind ("Password"\|"MicrosoftOAuth"), needsSignIn }]` |
| POST | `/api/mailbox-settings/proposal` | `{ "address": string }` (the address exactly as typed: no space, no control or invisible character, exactly one `@`, at most 200 characters; trim it before sending) | 200 `MailboxProposal` (below); 400 not a usable address. Sends nothing anywhere. |
| POST | `/api/source-accounts` | `{ displayName (≤200), host (≤255), port (1–65535), useSsl, userName (≤200), password (≤800) }` | 200 the new account id (JSON string); 400; **422** an account with the same host and the same user name exists already (both compared case-insensitively, surrounding spaces ignored; any kind of account counts, a Microsoft account on `outlook.office365.com` included). The 422 carries no detail beyond the status. |
| PUT | `/api/source-accounts/{id}/password` | `{ "password": string }` (1 to 800 characters; empty or white-space-only is 400; never trimmed, never logged, never returned) | 204 stored, encrypted like on create; 404 unknown account; 409 the account is a Microsoft account (its secret is a sign-in: use the renew route `POST /api/microsoft-sign-ins/accounts/{accountId}`); 400 malformed. The connection is **not** tested and `lastError` stays as it is: the UI calls the test route afterwards, and the next pass or test overwrites the error. |
| POST | `/api/source-accounts/{id}/test` | – | 200 `{ ok, kind, messageCount }`, `kind` ∈ `Connected`, `AuthenticationFailed`, `ServerUnreachable`, `TlsFailed`, `FolderNotFound`, `Failed`, `SignInRequired`, `SignInNotConfigured`, `SignInServiceUnreachable`; 404. Can take up to about 20 s. |
| DELETE | `/api/source-accounts/{id}` | – | 204; 404. Removes account, references and notes in Distill only. |
| POST | `/api/microsoft-sign-ins` | `{ displayName, mailboxAddress }` | 200 `{ signInId, userCode, verificationUri, expiresUtc, intervalSeconds }`; 400; 409 not configured; 412 app rejected; 422 address exists; 429 three pending; 502 Microsoft unavailable |
| POST | `/api/microsoft-sign-ins/accounts/{accountId}` | – | renew: same as start; 400 not a Microsoft account; 404 |
| POST | `/api/microsoft-sign-ins/{signInId}/complete` | – | 200 renewed / 201 created `{ accountId, renewed, mailboxVerified }`; 202 still waiting (call again after `intervalSeconds`); 404; 409 declined; 410 expired; 412; 422; 424 mailbox refused the login; 502 |

`MailboxProposal`: `address` (as sent), `domain` (lower-case ASCII, international domain names converted), `kind` (`Microsoft` | `Imap`), `source` (`KnownProvider` | `Derived`), `providerName` (nullable), `host`, `port`, `useSsl` (all three null for `Microsoft`), `userName` (the address), `appPasswordLikely` (the provider usually wants an app password), `microsoftSignInConfigured`.

- The proposal needs no network: it comes from the Microsoft consumer domain pattern of `scripts/smoke-setup.ps1`, then from the built-in provider table (`docs/mailbox-providers.md`, with source and date per entry), otherwise from the guess `imap.<domain>` on port 993 with TLS. `Derived` is a guess and must be shown as one; the user confirms or corrects it before any credential is sent to the host.
- A company mailbox on Microsoft 365 and a Microsoft domain outside the pattern (for example `windowslive.com`) cannot be recognised from the address: the UI keeps a manual "Microsoft" choice that leads to the Microsoft sign-in.
- The answer holds only a host name built from the validated domain. An address that is not a plain address (one `@`, a valid host name as domain, a top-level label with a letter, no white space, control or format character, at most 200 characters, a derived host of at most 253 characters) is answered with 400, and the address is never logged; only the outcome kind (`Microsoft`/`KnownProvider`, `Imap`/`Derived`, `Refused`) is.
- Unicode letters that the IDNA rules map to ASCII (for example a full-width `g`) are mapped; the domain of the proposal is then the real domain, and `userName` keeps the address as typed.

Notes on duplicates and password changes:

- The duplicate check and the write run under one application-wide async lock (`IMailboxCreationLock`), held by `POST /api/source-accounts` and by the create branch of `POST /api/microsoft-sign-ins/{signInId}/complete` alike (a password mailbox and a Microsoft mailbox count as the same mailbox for each other). Creates of the same mailbox that arrive at the same moment therefore store exactly one account: one answer is 200 (or 201 on the Microsoft route), every other answer is 422. Tests: `SourceAccountDuplicateApiTests` (eight parallel creates, four rounds), `MicrosoftSignInApiTests` (three parallel completions) and `MailboxCreationRaceTests`; before the lock, eight parallel creates stored 2 to 5 accounts. The lock lives inside one process and there is still no unique index on host and user name (planned for the deployment stage): a second Distill process on the same database, or two accounts that exist already, are not covered. A UI should still disable its "add" button while a request is running.
- Changing a password needs no cache to be cleared: a password is decrypted from the database each time a pass or a test needs it, and the in-memory access-token cache holds Microsoft accounts only. A pass that is already running keeps the account list it loaded at its start, so it may still use the old password for a mailbox it has not reached yet (and then record `AuthenticationException` as `lastError`); the next pass or test uses the new password.

## Page "Abgelegt und aufgegeben"

| Method | Route | Request | Responses |
|---|---|---|---|
| GET | `/api/messages/bulk` | query: `waitingOnly` (bool, default false), `search` (text search, see the notes section), `page`, `pageSize` | 200 `PagedList<BulkMessageItem>`, newest first; 400 |
| GET | `/api/messages/failed` | query: `search` (text search, see the notes section), `page`, `pageSize` | 200 `PagedList<FailedMessageItem>`, newest first; 400 |

`BulkMessageItem`: `messageRefId`, `sourceAccountId`, `sourceAccountName`, `platform`, `senderName`, `senderAddress`, `subject`, `receivedUtc`, `preChecked`, `promoted`. State for the UI: `promoted && !preChecked` = waiting (judged worth a look, not yet a note); `preChecked` = done; neither = still being re-checked. `waitingOnly=true` lists only the waiting ones. `FailedMessageItem`: the same header fields plus `attempts`.

## Page "KI-Einstellungen"

| Method | Route | Request | Responses |
|---|---|---|---|
| GET | `/api/llm/providers` | – | 200 `[{ providerId, providerName, baseUrl, requiresApiKey, hasApiKey, isEnabled }]` (keys never returned) |
| PUT | `/api/llm/providers/{providerId}` | `{ apiKey?, clearApiKey, baseUrl?, isEnabled }` | 204; 404; 400 (endpoint not allowed, key too long) |
| GET | `/api/llm/models` | – | 200 `[{ modelId, modelName, apiModelId, providerId, isEnabled, isDefault }]` |
| POST | `/api/llm/models` | `{ modelId, modelName, apiModelId, providerId }` | 204; 404 unknown provider; 409 exists; 400 (also when `modelId` contains a `/` or consists only of dots: it is a path segment of the routes below and such an id could never be addressed again; `apiModelId` may contain a `/`, for example `meta/llama-3`) |
| PUT | `/api/llm/models/{modelId}/default` | – | 204; 404; 409 not usable (provider off, no key, endpoint not allowed, model disabled) |
| DELETE | `/api/llm/models/{modelId}` | – | 204; 404; 409 it is the default model (choose another default first) |
| GET | `/api/settings` | – | 200 `{ noteLanguage, dailyTokenBudget, tokensUsedToday }` (effective values: the stored value, else the configuration `Distill:NoteLanguage` / `Distill:DailyTokenBudget`; `tokensUsedToday` = input + output tokens of today) |
| PUT | `/api/settings` | `{ noteLanguage, dailyTokenBudget }` (both required) | 204; 400 |

`noteLanguage` is a short BCP-47 style code (2-3 letters, up to two more subtags of 2-8 letters or digits, at most 10 characters in all, ASCII only, no spaces or line breaks, for example `de`, `en-GB`); anything else is refused with 400 and nothing is stored, because the value goes into the LLM prompt. `dailyTokenBudget` is 0 to 100000000. **A `dailyTokenBudget` of 0 means that no LLM call is made at all (nothing is distilled and no bulk mail is pre-checked; messages wait without using an attempt); there is no value for unlimited, use the maximum.** Both values are read once per pass: a change applies from the next pass on, and a stored value wins over the configuration.

## Page "Abruf"

| Method | Route | Request | Responses |
|---|---|---|---|
| POST | `/api/pipeline/start` | – | 202 a pass was started in the background (empty body); 409 (**problem details body**, `status` 409) a pass is running, started by the timer, by `run` or by an earlier `start` |
| GET | `/api/pipeline/status` | – | 200 `{ running, runningSinceUtc, lastPass, pollingEnabled, pollIntervalMinutes }` |
| POST | `/api/pipeline/run` | – | scripts only: 200 counters after the pass; 409 a pass is running (**empty body**, unlike `start`; scripts decide by the status); 500 the pass failed (also when the pipeline could not be created, see below) |
| GET | `/api/source-accounts` | – | per account `lastSyncUtc`, `lastError` for the status view |

Status shape: `lastPass` is null or `{ startedUtc, finishedUtc, outcome ("Completed" | "Failed" | "Cancelled"), counters }`; `counters` is null (failed or cancelled pass) or the 14 counters of a pass (`fetched`, `distilled`, `bulk`, `failed`, `deferred`, `skippedForBudget`, `skippedNoLlm`, `llmUnavailable`, `bulkPromoted`, `bulkUnchecked`, `bulkRechecked`, `bulkRecheckPromoted`, `bulkRecheckGivenUp`, `bulkRecheckGone`). A failed pass carries no counters and no error text. A pass that failed **before it began** (the pipeline could not be created, for example because `Distill:TimeZoneId` is wrong) is recorded the same way, with `startedUtc` equal to `finishedUtc`; the UI cannot and need not tell it from a pass that failed on the way.

- **`running` means exactly "a start would be refused now".** It comes from the run gate that the timer, `POST /api/pipeline/run` and the background start share, not from the recorded pass. `runningSinceUtc` can therefore be null for a moment while `running` is true (the gate is taken, the pass has not begun yet, or the pass has just been recorded and the gate is not yet released).
- **The status is kept in memory.** After a restart of the application `lastPass` is null until the next pass has ended (with the timer on, by default within 5 minutes).
- Every pass is recorded the same way, whether the timer, `POST /api/pipeline/run` or the background start began it.
- **Background start.** `POST /api/pipeline/start` answers at once and runs the pass in its own DI scope with the application's stopping token, not with the request's token, so leaving the page does not cancel it. At shutdown the stopping token cancels the pass, the host waits for it to end (bounded by the host shutdown timeout) and the pass is recorded as `Cancelled`. A failure never leaves the background task: the pass is recorded as `Failed` (**also when the pipeline cannot even be created**: `POST /api/pipeline/start` still answers 202, the status then shows `lastPass.outcome = "Failed"`, `counters = null`, `running = false`, with the times taken from the system clock because the application clock is what failed), the log line carries the exception type name only, and the run gate is released, so the next start is accepted. The timer records such a failure the same way. The synchronous `POST /api/pipeline/run` stays for the scripts and runs with the request's token; it creates the pipeline only after it took the run gate, answers a plain 500 when that fails, and records the same failed pass (never twice: a failure inside the pipeline is recorded by the pipeline itself).
- `pollingEnabled` and `pollIntervalMinutes` are the effective configuration (`Distill:PollingEnabled`, `Distill:PollIntervalMinutes`, at least 1).

Every route in these three tables needs the session: without it the answer is 401 with an empty body, never a redirect.

## Hosting contract for part 2

- The built UI goes into `Klacks.Distill.Api\wwwroot` (configurable as `Ui:RootPath`, absolute or relative to the API's content root) with `index.html` at its root. The folder is ignored by git; the built UI is never committed. Without an `index.html` in it, no UI route is mapped and `/` answers 401 like any unknown path. The UI is also not hosted (one warning line, no path) when the folder is the API's content root, contains it, or holds any `appsettings*.json` below it; behaviour is then as without a build.
- Files are served anonymously, never below `/api` (a file `wwwroot/api/x.js` is not served, not as `/api/x.js` and not as `//api/x.js` either). Every `GET`/`HEAD` path without a file extension outside `/api` returns `index.html` (client-side routing); a missing file with an extension is not answered with `index.html`.
- `index.html` is sent with `Cache-Control: no-cache` (the browser revalidates it, so an update is seen at once); the other files carry no cache rule of their own, so part 2 should build with hashed file names (`outputHashing: all`, the Angular default for production).
- Not served: dotfiles, hidden and system files (default exclusion of the file provider), paths that leave the folder (`..`, also encoded), Windows alternate data streams (`main.js::$DATA`), files with an extension the server does not know. Symbolic links inside the folder are followed; the folder belongs to the owner. Source maps (`.map`) would be served like any other file; the production build emits none by default.
- Same origin as the API: no CORS, the cookie flows automatically, every non-GET call sets `X-Distill-Request: 1`.
- CSP: `default-src 'self'; script-src 'self'; style-src 'self' 'unsafe-inline'; img-src 'self' data:; font-src 'self'; connect-src 'self'; object-src 'none'; base-uri 'self'; form-action 'self'; frame-ancestors 'none'`. Scripts and styles only from `'self'`, inline styles allowed, no inline scripts and no inline event handlers, no `eval`, no framing, fonts only from `'self'` (no font CDN).
- **Part 2 must turn off critical CSS inlining** (`"optimization": { "styles": { "inlineCritical": false } }` in `angular.json`): the inliner loads the stylesheet with `<link media="print" onload="this.media='all'">`, an inline event handler that `script-src 'self'` blocks, so the page would stay unstyled. Check the built `index.html` for any `onload=`/`<script>` without `src` before relying on it.
