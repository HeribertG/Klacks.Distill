// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { PasskeyDescriptorJson } from './passkey-descriptor-json.interface';

/** The registration options of the API in the JSON form of WebAuthn (challenge and user id base64url). */
export interface PasskeyCreationOptionsJson {
  readonly rp: { readonly id?: string; readonly name: string };
  readonly user: { readonly id: string; readonly name: string; readonly displayName: string };
  readonly challenge: string;
  readonly pubKeyCredParams: readonly { readonly type: string; readonly alg: number }[];
  readonly timeout?: number;
  readonly attestation?: string;
  readonly authenticatorSelection?: {
    readonly residentKey?: string;
    readonly requireResidentKey?: boolean;
    readonly userVerification?: string;
    readonly authenticatorAttachment?: string;
  };
  readonly excludeCredentials?: readonly PasskeyDescriptorJson[];
}
