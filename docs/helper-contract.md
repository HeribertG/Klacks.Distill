# Klacks Distill helper contract

Contract version: **1.0**

This is the only thing the Distill core knows about a helper. A helper is a separate program, part of Distill and built from
the folder `Klacks.Distill.Helpers/` of this repository; it stays inert until the user links an account, and then links to one
account of a messaging network as an extra device, listens, and delivers the messages that are addressed to the owner. It never
sends anything on its own initiative except what its network library needs to receive at all. The only two writes to the network
that Distill ever asks for are `link` (registering this device) and `unlink` (logging it out again).
The schemas `helper-contract/distill-to-helper.schema.json` and `helper-contract/helper-to-distill.schema.json` (JSON Schema
draft-07) are the source of truth for the shapes; the fixtures in `helper-contract/fixtures` are recorded conversations that both
sides validate in their tests; `helper-contract/invalid` holds messages both sides must refuse; `helper-contract/id-key-vectors.json`
pins the id hashing.

The schemas pin the discriminator `t` of each message with a one-value `enum` (`{ "enum": ["ack"] }`), never with the JSON Schema
keyword `const`. The two are equivalent in JSON Schema, but NJsonSchema 11.6.2, the validator of Distill's contract tests, ignores
`const`: with it every `oneOf` branch matches and a wrong message is accepted. A guard test refuses the key `const` in both schemas.
A helper built on another JSON Schema validator may rely on either form.

## 1. Process and transport

- Distill starts one helper process per linked account, with **no command-line arguments** and an allow-listed environment
  (Windows: `SystemRoot`, `windir`; elsewhere none; `HTTPS_PROXY` only when the owner configured one). The working directory is
  the account's store folder.
- stdin and stdout carry UTF-8 JSON, one object per line, terminated by `\n` (LF). Maximum line length **65,536 bytes** in both
  directions including the LF; a longer line is a protocol fault. stdout carries protocol lines only.
- stderr carries log lines only, one JSON object per line: `{"level":"info|warning|error","code":"<code>","n":<integer, optional>}`.
  `code` is one of: `started`, `storeOpened`, `storeError`, `connected`, `disconnected`, `drainCompleted`, `drainTimeout`,
  `linkStarted`, `linkFailed`, `unlinked`, `outdated`, `loggedOut`, `tempBanned`, `keysInUse`, `primaryIdle`, `ackTimeout`,
  `nackReceived`, `protocolError`, `libraryWarning`, `libraryError`. Nothing else, never free text: no message text, preview,
  name, chat title, phone number, network id, QR or link string, pairing code, key or library error text. Distill drops any other
  line and counts it.
- **Lifetime.** The helper exits when stdin reaches end of file, and on `shutdown` after a clean disconnect (answer `bye`, exit 0).
  On Linux the helper calls `setpgid(0, 0)` as its first action, and it checks `getppid()` at least every 5 seconds: when the parent
  is no longer the process that started it, Distill is gone and the helper exits. The helper must **not** use
  `prctl(PR_SET_PDEATHSIG, …)`: that signal fires when the *thread* that forked the helper ends, and .NET starts processes from pool
  threads that may end at any time, so the helper would be killed while Distill runs. Distill's own mechanisms are: on Windows a Job
  Object with kill-on-close, so the helper dies with Distill; on every platform its end of stdin, which the operating system closes
  when Distill's process ends for any reason. **The helper starts no child processes.**
- Distill stops a helper with `shutdown`, waits 10 seconds, then (Linux) `SIGTERM` to its process group, 5 seconds, then kills it.
  When `shutdown` cannot be written (a broken pipe, or a write that did not finish within 10 seconds) it skips the 10 seconds.
  Every line Distill writes is bounded by 10 seconds; a helper that does not read its stdin for that long is ended.
- Unknown fields are ignored by both sides (additive changes). An unknown `t` from the helper is a protocol fault: Distill ends
  the helper. An unknown `t` from Distill is answered with `{"t":"error","code":"unknownCommand"}`.

## 2. Versioning

`contract` is `major.minor`. Distill 1.x supports major **1**. A minor adds optional fields or optional message types the other
side may ignore; a major changes meaning or removes something. A `hello` with another major is refused: Distill sends `shutdown`
and shows "helper rejected".

## 3. Distill → helper

| `t` | Fields | Meaning |
|---|---|---|
| `start` | `contract`, `storePath`, `storeKey` (base64, 32 bytes), `idKey` (base64, 32 bytes), `deviceName`, `previewEnabled`, `logLevel` | First line, exactly once, after `hello`. The helper opens or creates its encrypted store with `storeKey`, keeps both keys in memory only, and answers `state`. Before `start` every other command is answered `error notStarted`, except `shutdown`: a `shutdown` before `start` is answered `bye` and the helper exits 0 (Distill's helper probe sends exactly that: it reads `hello`, sends `shutdown`, never `start`). |
| `link` | `method` (`qr` \| `code`), `phone` (E.164, `+` and 8–15 digits, only for `code`) | Starts linking on an empty store; answers `linkStep` (one or more), then `linked` or `linkFailed`. After `linkFailed` with reason `businessAccount` the helper ends by itself, see section 4. |
| `cancelLink` | – | Ends a pending link; answers `linkFailed cancelled`. |
| `connect` | `mode` (`drain` \| `stay`), `maxSeconds` (drain only) | `drain`: connect, deliver what the network queued, disconnect when the queue is complete plus 5 seconds of quiet or after `maxSeconds`, answer `drained {count, completed}`. `stay`: stay connected until `disconnect`. |
| `disconnect` | – | Clean disconnect. |
| `ack` | `seq` | The message `seq` is stored by Distill; only now may the helper let its library acknowledge the network. |
| `nack` | `seq`, `reason` (`invalid` \| `storage` \| `accountGone`) | Do not acknowledge to the network (the message stays queued there). |
| `configure` | `previewEnabled` | Change at runtime; with `false` no `previewSource` crosses the pipe any more. |
| `status` | – | Answer `state` (used by the connection test). |
| `unlink` | – | Log this device out at the network (the library's logout, bounded by 10 seconds), answer `unlinked {confirmed}`, then exit. **With `link` (registering this device) the only write to the network that Distill ever asks for.** |
| `shutdown` | – | Disconnect, answer `bye`, exit 0. |

There is no command that sends, marks as read, reacts, shows presence or typing, or changes a group, a profile or the device name.
`unlink` and `shutdown` are honoured while a message waits for its `ack`; that message is then not acknowledged. `unlink` is also
honoured while a `connect drain` or a `status` is running: Distill then sends it without waiting for `drained` or `state`, and
ignores a `drained` that still follows.

## 4. Helper → Distill

| `t` | Fields |
|---|---|
| `hello` | `contract`, `network` (`whatsapp` \| `signal`), `helperVersion`, `libraryVersion` (module and commit), `builtUtc` |
| `state` | `state` (`notLinked`, `linking`, `idle`, `connecting`, `connected`, `outdated`, `loggedOut`, `tempBanned`, `keysInUse`, `primaryIdle`, `unreachable`), `until` (expiry of a temporary ban), `self` (`key`, `name`, `phoneLast2`) once linked |
| `linkStep` | `display` (`qr` \| `code`), `data` (the QR string or the pairing code; a secret while valid), `expiresUtc` |
| `linked` | `self` |
| `linkFailed` | `reason` (`expired`, `cancelled`, `businessAccount`, `alreadyLinked`, `networkRefused`, `outdated`) |
| `message` | section 5 |
| `revoked` | `externalId` (the sender deleted a message for everyone; no `seq`, no answer; Distill removes the preview of that note if it has one) |
| `drained` | `count`, `completed` |
| `heartbeat` | `connected`, `lastServerTrafficUtc` (the last frame or event received from the network that the helper can observe); every 60 seconds |
| `unlinked` | `confirmed` |
| `error` | `code` (`unknownCommand`, `badCommand`, `notStarted`, `storeLocked`, `storeUnreadable`, `storeModeTooWide`, `internal`) |
| `bye` | – |

After `linkFailed` with reason `businessAccount` the helper has deleted the business device from its store; it writes `bye` and exits 0
without waiting for a command. Distill needs no `shutdown` then and counts that exit as no crash.

Terminal states: after `outdated`, `loggedOut`, `keysInUse` and `tempBanned` (until `until`) Distill does not restart the helper.
After `loggedOut` the helper exits. Whether its library has already deleted the device keys in the store depends on the network
(the `whatsapp` library does, the `signal` library does not), so Distill deletes the store folder of the link the helper was started
with once the helper process has ended, also when it can no longer read the account secret.

## 5. The `message` line

| Field | Rule |
|---|---|
| `seq` | per helper process, strictly increasing from 1 |
| `externalId` | WhatsApp `{chatKey}:{messageId}` (message id `[0-9A-Za-z]`, at most 64); Signal `{senderKey}:{sentTimestampMs}`; at most 100 characters |
| `chat` | `{key, kind: direct \| group, label?}`; `label` at most 200 characters (the partner's name for a direct chat, the group name for a group) |
| `sender` | `{key, name?, nameSource: contact \| push \| profile \| business \| none, isBot}`; **never a phone number, also not as a name** |
| `context` | `directMessage` (only with `chat.kind = direct`), `mention` or `reply` (only with `chat.kind = group`); a group-wide mention ("everyone") is **not** a mention |
| `sentUtc`, `serverUtc` | UTC; Distill stores `sentUtc` as the received time and uses `serverUtc` when `sentUtc` lies more than one day in the future |
| `flags` | `{disappearing, viewOnce, restricted, fromMe}`; a line with `fromMe = true` is refused |
| `contentKind` | `text`, `photo`, `video`, `voice`, `file`, `sticker`, `poll`, `location`, `other` |
| `previewSource` | the first 600 Unicode code points of the text or caption, cut on a code-point boundary; **absent** when the preview switch is off and for disappearing, view-once or restricted messages (Distill drops it there anyway and counts a protocol fault) |

Only lines addressed to the owner cross the pipe: a direct message, a mention of him, a reply to his message in a group. Never on
the pipe: text beyond 600 code points, quoted text of a reply, media or thumbnails, phone numbers, raw network ids, keys, the QR or
link string outside `linkStep`, raw protocol data, contact lists.

**Back-pressure:** at most one unacknowledged `message` at a time. A second one before the `ack`/`nack` of the first is a protocol
fault and Distill ends the helper. Distill answers within 20 seconds; the helper fails its handler (and the network keeps the
message) when no answer came within **30 seconds**, and ignores an answer that comes later. The other lines have no window but a
cap: more than **600** lines other than `message` and `heartbeat` within a minute are a protocol fault (`lineFlood`) and Distill
ends the helper. A `revoked` is handled within 20 seconds as well; when it is not, Distill ends the helper as its own fault.

## 6. Ids

All ids on the pipe are opaque keyed hashes: `key = base32(HMAC-SHA256(idKey, network + ":" + canonicalId))`, RFC 4648 alphabet,
upper case, no padding, first **26** characters. `network` is the wire name (`whatsapp`, `signal`). canonicalId: WhatsApp the LID
user when known, else the phone-number user, a group the group id user; Signal the ACI (UUID text) of a person, the group identifier
of a group. `id-key-vectors.json` holds test vectors.

## 7. Exactly once

Distill stores the reference and the note of a message in one transaction and answers `ack` only after that commit (or after it
found the note already stored). A redelivered message is recognised by its `externalId` and acknowledged again without a second
note. A message can still be lost when a process ends between decryption and the commit and the network's retry does not bring it
back; nothing is noted twice.

**90 days.** Distill keeps nothing of a message longer than 90 days. A message whose received time (`sentUtc`, or `serverUtc` as in
section 5) is 90 days ago or earlier is answered with `ack` and stored nowhere, so the network does not offer it again; a helper need
not filter by age itself. After 90 days Distill deletes the note and the reference of a message; a later redelivery of it is older
than 90 days and is therefore acknowledged without a note.

## 8. Known limits

- **A lost `revoked` is not delivered again.** `revoked` has no `seq` and no answer. When Distill cannot store a deletion (its
  database fails, or the deletion is not handled within 20 seconds, or the helper is ended in a `lineFlood`), the helper is ended
  and restarted, but the network does not send the deletion again: the note keeps its preview until it expires, at most 90 days.
- **Shutdown can outlast the host.** Per helper the stop takes at most 20 seconds (the message in flight) + 10 (writing
  `shutdown`) + 10 (waiting for the exit) + 5 (after `SIGTERM`) = **45 seconds**; the helpers stop in parallel. Distill's host waits
  30 seconds by default (.NET), `docker stop` 10 seconds before it kills Distill. When Distill's process ends first, a helper on
  Linux is not killed by Distill: it sees the end of stdin (and its parent change) and must exit by itself. On Windows the Job
  Object kills it. A message in flight is then not acknowledged, and the network offers it again.
- **The store key also lives in immutable strings.** Distill zeroes the key bytes it passes and the buffer of the `start` line,
  but the decrypted stored secret holds the store key as base64 text in .NET strings, which cannot be zeroed and stay in memory
  until the garbage collector reuses it.
- **Messages from before the link** (a network may deliver some with a `serverUtc` before the time the device was linked) are
  noted like any other message within 90 days. Acknowledging them without a note was considered and not built.
