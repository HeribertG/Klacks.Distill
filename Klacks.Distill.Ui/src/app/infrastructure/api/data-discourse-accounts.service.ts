// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * HTTP client of the Discourse authorisation: start it for a new forum, start it for the renewal of a stored key, ask whether the
 * owner confirmed it in the forum, and cancel it. Nothing secret passes through it: the key is collected by the API itself.
 * Deleting, listing, renaming, the mode, the icon and the connection test use the source-account routes. Provided in root, so a
 * cancel that is subscribed without a lifetime still reaches the API when the dialog that sent it is gone.
 */
import { HttpClient } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { ApiRoutes, discourseAuthorisationUrl, discoursePollUrl, discourseRenewUrl } from '../../domain/constants/api-routes.constants';
import { DiscourseAuthorisationStarted } from '../../domain/models/discourse/discourse-authorisation-started.interface';
import { DiscourseAuthorisationStatus } from '../../domain/models/discourse/discourse-authorisation-status.interface';
import { StartDiscourseAuthorisationRequest } from '../../domain/models/discourse/start-discourse-authorisation-request.interface';

@Injectable({ providedIn: 'root' })
export class DataDiscourseAccountsService {
  private readonly http = inject(HttpClient);

  start(body: StartDiscourseAuthorisationRequest): Observable<DiscourseAuthorisationStarted> {
    return this.http.post<DiscourseAuthorisationStarted>(ApiRoutes.DISCOURSE_AUTHORISATIONS, body);
  }

  renew(accountId: string): Observable<DiscourseAuthorisationStarted> {
    return this.http.post<DiscourseAuthorisationStarted>(discourseRenewUrl(accountId), null);
  }

  poll(attemptId: string): Observable<DiscourseAuthorisationStatus> {
    return this.http.post<DiscourseAuthorisationStatus>(discoursePollUrl(attemptId), null);
  }

  cancel(attemptId: string): Observable<void> {
    return this.http.delete<void>(discourseAuthorisationUrl(attemptId));
  }
}
