// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { SessionState } from './session-state.type';

/**
 * The answer of GET /api/session. hasProfilePicture and profilePictureVersion (the time of the last change as a number; it
 * is the cache key of the picture URL) are missing in the answer of an older API and then count as no picture and 0.
 * setupCodeRequired is true in the internet mode while no owner exists: the first setup then needs the one-time setup code.
 * secondFactorRequired is true while not signed in when the sign-in needs an authenticator code or a recovery code (the owner has an
 * authenticator, or the internet mode); missing in the answer of an older API. passkeysEnabled is true in the internet mode, the
 * only mode with passkeys; missing in the answer of an older API.
 */
export interface SessionInfo {
  readonly state: SessionState;
  readonly passwordMinLength: number;
  readonly passwordMaxLength: number;
  readonly hasProfilePicture?: boolean;
  readonly profilePictureVersion?: number | null;
  readonly setupCodeRequired?: boolean;
  readonly secondFactorRequired?: boolean;
  readonly passkeysEnabled?: boolean;
}
