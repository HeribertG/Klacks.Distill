// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The answer of the browser in the JSON form of WebAuthn, as the API reads it: every binary field base64url; the response holds
 * attestationObject, clientDataJSON and transports (registration) or authenticatorData, clientDataJSON, signature and userHandle
 * (assertion).
 */
export interface PasskeyCredentialJson {
  readonly id: string;
  readonly rawId: string;
  readonly type: string;
  readonly response: Readonly<Record<string, string | readonly string[] | null>>;
  readonly clientExtensionResults: Readonly<Record<string, never>>;
}
