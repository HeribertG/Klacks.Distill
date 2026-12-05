// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { PasskeyDescriptorJson } from './passkey-descriptor-json.interface';

/** The assertion options of the API in the JSON form of WebAuthn (challenge base64url). */
export interface PasskeyRequestOptionsJson {
  readonly challenge: string;
  readonly timeout?: number;
  readonly rpId?: string;
  readonly allowCredentials?: readonly PasskeyDescriptorJson[];
  readonly userVerification?: string;
}
