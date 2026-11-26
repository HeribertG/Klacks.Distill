# Klacks.Distill local API

This file is the current contract of the API for the web UI and the scripts; the code wins when they differ.

## General rules

- JSON with camelCase names; enums are strings; times are UTC ISO 8601; dates `yyyy-MM-dd`.
- **Request guard:** every request that is not `GET`, `HEAD` or `OPTIONS` must carry `X-Distill-Request: 1`; any request marked `Sec-Fetch-Site: cross-site` is refused. Refusal: **403, empty body**. This runs before the session check.
- **Session:** every route except the four anonymous session routes (`GET /api/session`, `POST /api/session/setup`, `POST /api/session/login`, `POST /api/session/logout`) needs the cookie `distill_session` (sent by the browser automatically on the same origin). Without a valid session: **401, empty body, never a redirect.** The UI answers a 401 by showing the sign-in page (after asking `GET /api/session`). A guard test (`AnonymousEndpointGuardTests`) fails on any other anonymous endpoint.
- The session cookie `distill_session` is `HttpOnly`, `SameSite=Strict`, `Path=/`, `Secure` only when the request is https, persistent with 14 days sliding expiry. It is checked against the owner row on every request: a password change or a removed owner ends every session issued before.
- Validation failures: **400** with ASP.NET Core problem details (`errors` per field, never the submitted value).
- Other error bodies are either empty (request guard, cookie handler) or problem details with only `type`, `title`, `status`, `traceId` (controller results under `[ApiController]`). The UI decides by status code only; no error body carries a detail text.

## Page "Anmeldung / Ersteinrichtung"

| Method | Route | Request | Responses |
|---|---|---|---|
| GET | `/api/session` (anonymous) | – | 200 `{ "state": "SetupRequired" \| "SignedOut" \| "SignedIn", "passwordMinLength": 12, "passwordMaxLength": 128 }` |
| POST | `/api/session/setup` (anonymous) | `{ "password": string }` (12–128 chars) | 204 + session cookie (signed in); 400 rule violated; 409 an owner exists already |
| POST | `/api/session/login` (anonymous) | `{ "password": string }` (1–128 chars) | 204 + session cookie; 401 wrong password; 429 locked, header `Retry-After: <seconds>`; 409 no owner yet (show setup); 400 malformed |
| POST | `/api/session/logout` (anonymous) | – | 204, cookie deleted |
| POST | `/api/session/password` | `{ "currentPassword": string, "newPassword": string }` (new: 12–128) | 204 + renewed cookie (all other sessions end); 422 current password wrong; 429 locked + `Retry-After`; 400 rule violated; 401 session invalid |

Sign-in and password change share one brake: after 5 wrong passwords every attempt is refused with 429 for 5 minutes, also one with the right password.

## Page "Postfächer"

| Method | Route | Request | Responses |
|---|---|---|---|
| GET | `/api/source-accounts` | – | 200 `[{ id, displayName, host, userName, folder, isEnabled, lastSyncUtc, lastError, authKind ("Password"\|"MicrosoftOAuth"), needsSignIn }]` |
| POST | `/api/source-accounts` | `{ displayName (≤200), host (≤255), port (1–65535), useSsl, userName (≤200), password (≤800) }` | 200 the new account id (JSON string); 400 |
| POST | `/api/source-accounts/{id}/test` | – | 200 `{ ok, kind, messageCount }`, `kind` ∈ `Connected`, `AuthenticationFailed`, `ServerUnreachable`, `TlsFailed`, `FolderNotFound`, `Failed`, `SignInRequired`, `SignInNotConfigured`, `SignInServiceUnreachable`; 404. Can take up to about 20 s. |
| DELETE | `/api/source-accounts/{id}` | – | 204; 404. Removes account, references and notes in Distill only. |
| POST | `/api/microsoft-sign-ins` | `{ displayName, mailboxAddress }` | 200 `{ signInId, userCode, verificationUri, expiresUtc, intervalSeconds }`; 400; 409 not configured; 412 app rejected; 422 address exists; 429 three pending; 502 Microsoft unavailable |
| POST | `/api/microsoft-sign-ins/accounts/{accountId}` | – | renew: same as start; 400 not a Microsoft account; 404 |
| POST | `/api/microsoft-sign-ins/{signInId}/complete` | – | 200 renewed / 201 created `{ accountId, renewed, mailboxVerified }`; 202 still waiting (call again after `intervalSeconds`); 404; 409 declined; 410 expired; 412; 422; 424 mailbox refused the login; 502 |

## Page "KI-Einstellungen"

| Method | Route | Request | Responses |
|---|---|---|---|
| GET | `/api/llm/providers` | – | 200 `[{ providerId, providerName, baseUrl, requiresApiKey, hasApiKey, isEnabled }]` (keys never returned) |
| PUT | `/api/llm/providers/{providerId}` | `{ apiKey?, clearApiKey, baseUrl?, isEnabled }` | 204; 404; 400 (endpoint not allowed, key too long) |
| GET | `/api/llm/models` | – | 200 `[{ modelId, modelName, apiModelId, providerId, isEnabled, isDefault }]` |
| POST | `/api/llm/models` | `{ modelId, modelName, apiModelId, providerId }` | 204; 404 unknown provider; 409 exists; 400 |
| PUT | `/api/llm/models/{modelId}/default` | – | 204; 404; 409 not usable (provider off, no key, endpoint not allowed, model disabled) |

## Page "Abruf"

| Method | Route | Request | Responses |
|---|---|---|---|
| POST | `/api/pipeline/run` | – | scripts only: 200 counters after the pass; 409 a pass is running (empty body) |
| GET | `/api/source-accounts` | – | per account `lastSyncUtc`, `lastError` for the status view |

Every route in these three tables needs the session: without it the answer is 401 with an empty body, never a redirect.