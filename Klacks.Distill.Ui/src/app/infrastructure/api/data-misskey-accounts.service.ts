// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * HTTP client of the Misskey authorisation (MiAuth): start it for a new server, start it for the renewal of a stored token, ask
 * whether the owner confirmed it on his server, and cancel it. Nothing secret passes through it: there is no token field, the API
 * collects the token itself. Deleting, listing, renaming, the mode, the icon and the connection test use the source-account routes.
 * Provided in root, so a cancel that is subscribed without a lifetime still reaches the API when the dialog that sent it is gone.
 */
import { HttpClient } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { ApiRoutes, misskeyAuthorisationUrl, misskeyPollUrl, misskeyRenewUrl } from '../../domain/constants/api-routes.constants';
import { MisskeyAuthorisationStarted } from '../../domain/models/misskey/misskey-authorisation-started.interface';
import { MisskeyAuthorisationStatus } from '../../domain/models/misskey/misskey-authorisation-status.interface';
import { StartMisskeyAuthorisationRequest } from '../../domain/models/misskey/start-misskey-authorisation-request.interface';

@Injectable({ providedIn: 'root' })
export class DataMisskeyAccountsService {
  private readonly http = inject(HttpClient);

  start(body: StartMisskeyAuthorisationRequest): Observable<MisskeyAuthorisationStarted> {
    return this.http.post<MisskeyAuthorisationStarted>(ApiRoutes.MISSKEY_AUTHORISATIONS, body);
  }

  renew(accountId: string): Observable<MisskeyAuthorisationStarted> {
    return this.http.post<MisskeyAuthorisationStarted>(misskeyRenewUrl(accountId), null);
  }

  poll(attemptId: string): Observable<MisskeyAuthorisationStatus> {
    return this.http.post<MisskeyAuthorisationStatus>(misskeyPollUrl(attemptId), null);
  }

  cancel(attemptId: string): Observable<void> {
    return this.http.delete<void>(misskeyAuthorisationUrl(attemptId));
  }
}
