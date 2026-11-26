# Klacks.Distill.Ui

Angular web UI of Klacks Distill, served by the API on its own origin (`http://127.0.0.1:5080`). Licence: AGPL-3.0-only.

- Install: `npm ci`
- Development: start the API, then `npm start` and open `http://localhost:4200` (the dev server forwards `/api` to the API, so the session cookie stays on one origin).
- Production build: `npm run build` writes into `../Klacks.Distill.Api/wwwroot` (git-ignored) and checks the index file against the API's Content-Security-Policy.
- Checks: `npx ngc -p tsconfig.app.json --noEmit`, `npx tsc --noEmit -p tsconfig.spec.json`, `npm test`, `npm run lint`.
