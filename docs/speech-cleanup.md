# Local cleanup of German dictation: running the service

Distill can smooth German dictation in the assistant bar with a small local model (switch "Diktat glätten (lokal)", off by
default; behaviour and API in `docs/api.md`, section "Local cleanup of German dictation"). This page is only about running the
model service on the own computer. No binary and no model file belongs in this repository.

## What is needed

- llama.cpp `llama-server`, build **b13171 or newer** (OpenAI-compatible `/v1/chat/completions` and `/health`, the
  `chat_template_kwargs` field). On a Windows ARM64 PC the CPU build is enough.
- The model **OpenWhispr Text Edit 2B**, quantised **Q4_K_M** (`openwhispr-text-edit-2b-v1-Q4_K_M.gguf`).
- On the development PC both lie outside the repository, under `%USERPROFILE%\.klacks\llm-probe\bin` and
  `%USERPROFILE%\.klacks\llm-probe\models`.

## Start

```powershell
& "$env:USERPROFILE\.klacks\llm-probe\bin\cpu-arm64\llama-server.exe" `
  -m "$env:USERPROFILE\.klacks\llm-probe\models\openwhispr-text-edit-2b-v1-Q4_K_M.gguf" `
  --jinja -c 4096 -np 1 -t 6 --host 127.0.0.1 --port 8090
```

- `--jinja` is required (the chat template of the model, thinking switched off per request).
- `-t 6` (six threads, as in the measurement); one slot (`-np 1`) is enough for one owner.
- Do **not** use `--spec-type ngram-cache` (measured without it; owner decision 2026-12-12).
- Bind to `127.0.0.1` (or a private address). Distill only uses a local address; a public one counts as not configured.
- The port is free to choose; Distill learns it from the configuration only.

Check: `curl http://127.0.0.1:8090/health` answers `{"status":"ok"}` once the model is loaded (a few seconds).

## Tell Distill the address

In `Klacks.Distill.Api/appsettings.Development.json` (development) or the environment of the server:

```json
"Distill": { "Speech": { "CleanupUrl": "http://127.0.0.1:8090/" } }
```

Environment form: `Distill__Speech__CleanupUrl=http://127.0.0.1:8090/`. Optionally `Distill:Speech:CleanupModel` (default
`openwhispr-text-edit-2b`; llama-server serves whatever model it loaded). After a restart of Distill the card
"Spracherkennung" offers the switch; it shows when the service does not answer.

## Timing

A request has 3 seconds. Measured on the development PC (Surface ARM64, CPU): about 0.8 to 2 s per sentence through the whole
route, the first request after the start somewhat slower. When the service is too slow, the recognised text simply stays;
when that happens in at least half of the last 10 attempts, the card says so.

Not covered here: running the service as a system service or on a server.
