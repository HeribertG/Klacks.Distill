# The address of Distill on this computer

In the local mode (Distill on the owner's own computer) Distill always uses one address: http://127.0.0.1:5080, the address it listens on. Opening http://localhost:5080 works too, but localhost is forwarded there at once, so the browser always shows 127.0.0.1 in the address bar.

Why it matters: the browser keeps some things per address, not in Distill. These are the colour theme, the language, where the assistant bar sits and whether it is folded in, the chosen microphone, and the sign-in itself. Under two addresses the browser would keep two separate sets, so a theme chosen under one address would be missing under the other and a second sign-in would be needed. Because localhost is forwarded, these settings stay, whichever of the two addresses the owner types. A bookmark should still carry http://127.0.0.1:5080.

The browser extension of the channel vault is paired with one exact address. Pair it with http://127.0.0.1:5080. An extension that was paired with http://localhost before stops reaching Distill (the extension never follows a forwarding): disconnect it in the extension, create a new pairing code in Distill and pair the browser extension again with http://127.0.0.1:5080; the old entry in the list of paired browsers can be revoked. The same holds for an external AI tool (MCP): its address must be http://127.0.0.1:5080/mcp, as Distill shows it; with localhost the tool loses its key on the forwarding and is refused.

If the installation is configured to listen on another address of this computer, that address takes the place of 127.0.0.1:5080; when it listens under the name localhost itself, nothing is forwarded. On a server (internet mode) none of this applies: Distill answers only under its public address.
