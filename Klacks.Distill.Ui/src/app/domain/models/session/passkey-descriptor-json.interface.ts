// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/** A credential named in passkey options, in the JSON form of WebAuthn (the id base64url). */
export interface PasskeyDescriptorJson {
  readonly type: string;
  readonly id: string;
  readonly transports?: readonly string[];
}
