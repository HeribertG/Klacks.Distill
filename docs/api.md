# Klacks.Distill local API

This file is the current contract of the API for the web UI and the scripts; the code wins when they differ.

## General rules

- JSON with camelCase names; enums are strings; times are UTC ISO 8601; dates `yyyy-MM-dd`.
- **Request guard:** every request that is not `GET`, `HEAD` or `OPTIONS` must carry `X-Distill-Request: 1`; any request marked `Sec-Fetch-Site: cross-site` is refused. Refusal: **403, empty body**. This runs before the session check.
- **Session:** the session routes below exist; other routes do not require the session yet (until the next change). A route that needs the session answers **401, empty body, never a redirect** when the request has no valid session cookie `distill_session`. The UI answers a 401 by showing the sign-in page (after asking `GET /api/session`).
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
