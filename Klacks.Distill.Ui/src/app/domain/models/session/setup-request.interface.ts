// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { PasskeyCredentialJson } from './passkey-credential-json.interface';

/**
 * The body of POST /api/session/setup. In the internet mode the setup also names exactly one second way in: the waiting authenticator
 * (enrolmentId from POST /api/session/setup/authenticator) with a current code of it, or the first passkey (its label and the browser's
 * answer to the options of POST /api/session/setup/passkey/options; the ceremony itself travels in an HttpOnly cookie).
 */
export interface SetupRequest {
  readonly password: string;
  readonly setupCode?: string;
  readonly enrolmentId?: string;
  readonly totpCode?: string;
  readonly passkeyLabel?: string;
  readonly passkeyCredential?: PasskeyCredentialJson;
}
