// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { DiscourseAuthorisationState } from './discourse-authorisation-state.type';

/**
 * One answer of the poll of a Discourse authorisation.
 * @param state - Where the attempt stands
 * @param accountId - Id of the created or renewed account; only with the state created or renewed
 * @param forum - Host of the forum of the created account; only with the state created
 * @param userName - User name on the forum of the created account; only with the state created
 * @param retryAfterSeconds - How long to wait before the next poll; only with the state rateLimited
 */
export interface DiscourseAuthorisationStatus {
  readonly state: DiscourseAuthorisationState;
  readonly accountId?: string;
  readonly forum?: string;
  readonly userName?: string;
  readonly retryAfterSeconds?: number;
}
