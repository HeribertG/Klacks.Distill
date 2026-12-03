// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { MisskeyAuthorisationState } from './misskey-authorisation-state.type';

/**
 * One answer of the poll of a Misskey authorisation.
 * @param state - Where the attempt stands
 * @param accountId - Id of the created or renewed account; only with the state created or renewed
 * @param server - Host of the server of the created account; only with the state created
 * @param userName - User name on the server of the created account; only with the state created
 * @param retryAfterSeconds - How long to wait before the next poll; only with the state rateLimited
 */
export interface MisskeyAuthorisationStatus {
  readonly state: MisskeyAuthorisationState;
  readonly accountId?: string;
  readonly server?: string;
  readonly userName?: string;
  readonly retryAfterSeconds?: number;
}
