# Passkeys

A passkey signs the owner in with the fingerprint, the face or the device PIN instead of a password. It is the main way in for Distill on a server (internet mode). The local mode has no passkeys: a passkey belongs to one host name, and the local address 127.0.0.1 cannot carry one.

What it is: when a passkey is added, the phone, the laptop or a security key makes a key pair. The private key never leaves the device (or the owner's synced password manager, for example the iCloud keychain or the Google Password Manager); Distill keeps only the public key. A passkey works only on the real Distill address, so a fake copy of the page cannot use it (phishing-resistant). No password or user name is typed: "Sign in with passkey" on the sign-in page, then confirm on the device.

Adding one: "My Profile", under "Sign-in and security", "Passkeys", "Add passkey", with a sign-in within the last 15 minutes; give it a name (for example "iPhone" or "Laptop"). Windows or the browser then opens a window; on a PC without a fingerprint reader the phone works too, by scanning a QR code. In the internet mode the setup asks after the password for one second way: a passkey (recommended) or the authenticator app; the other can be added later in "My profile". Without passkey support in the browser only the app is offered. Several passkeys are possible: one per device, and a security key as a spare is a good idea. A passkey is tied to the host name of the server: if the address ever changes, every passkey must be added again.

Confirming again: where Distill asks to confirm the sign-in (changes to the sign-in ways and other protected settings), a passkey works instead of the password and app code. Only a passkey can lift the locks of the sign-in brake ("Lift all locks"), and only within 15 minutes after the passkey confirmed it; the app code or a recovery code is not enough for that. A session opened with a recovery code cannot lift them, and neither can a passkey added in such a session during its first 48 hours: a sign-in with that passkey is restricted the same way, and it cannot confirm another session. A sign-in with a passkey the owner had before cancels every change such a session announced (recovery_way).

Locks: the passkey way has its own brake per address (5 refused answers, then 15 minutes). A lock of the password way never blocks a passkey, so somebody guessing passwords cannot lock the owner out.

Lost phone: sign in on another device, with another passkey, or with the password and a recovery code; then remove the lost phone's passkey under "Passkeys" and end its session under "Signed-in devices". Removing a passkey ends every other signed-in session. The last passkey can be removed only while the authenticator app is connected; without the app Distill refuses, so the owner keeps a way in. An owner without the app signs in with the passkey (the password alone is never enough in the internet mode), or with the password and a recovery code, and confirms with the passkey. With no way in at all, the reset on the server removes every way in, passkeys included.

The sign-in log lists passkeys added and removed, sign-ins and confirmations by passkey, and lifted locks.

Never ask the owner to send anything from a passkey, and never claim that Distill can see the fingerprint or the face: that check stays on the device.
