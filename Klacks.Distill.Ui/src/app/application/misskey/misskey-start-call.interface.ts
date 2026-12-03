// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { Observable } from 'rxjs';
import { MisskeyAuthorisationStarted } from '../../domain/models/misskey/misskey-authorisation-started.interface';

/**
 * One way to start a Misskey authorisation: the request to send, the server its consent link must point to and the sentences for
 * the HTTP statuses it can be refused with.
 * @param send - Sends the start (a new server or the renewal of a stored account)
 * @param server - The server as typed or the host of the stored account; the consent link is checked against it
 * @param errorKeys - i18n key per HTTP status for a refused start
 */
export interface MisskeyStartCall {
  readonly send: () => Observable<MisskeyAuthorisationStarted>;
  readonly server: string;
  readonly errorKeys: Readonly<Partial<Record<number, string>>>;
}
