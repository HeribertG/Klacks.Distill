// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { Observable } from 'rxjs';
import { DiscourseAuthorisationStarted } from '../../domain/models/discourse/discourse-authorisation-started.interface';

/**
 * One way to start an authorisation: the request to send and the sentences for the HTTP statuses it can be refused with.
 * @param send - Sends the start (a new forum or the renewal of a stored account)
 * @param errorKeys - i18n key per HTTP status for a refused start
 */
export interface DiscourseStartCall {
  readonly send: () => Observable<DiscourseAuthorisationStarted>;
  readonly errorKeys: Readonly<Partial<Record<number, string>>>;
}
