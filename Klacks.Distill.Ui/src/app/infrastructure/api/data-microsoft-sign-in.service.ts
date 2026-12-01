// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * HTTP client of the Microsoft device-code sign-in: start for a new mailbox, start a renewal for an existing one, start the
 * open-link setup (the extra permission for "Open in Outlook") of an existing one, and
 * ask whether the user finished. complete() returns the whole response, because the status (200 renewed, 201 created,
 * 202 still waiting) is the answer.
 */
import { HttpClient, HttpResponse } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { ApiRoutes, microsoftCompleteUrl, microsoftOpenLinksUrl, microsoftRenewUrl } from '../../domain/constants/api-routes.constants';
import { MicrosoftSignInCompletion } from '../../domain/models/microsoft/microsoft-sign-in-completion.interface';
import { MicrosoftSignInStart } from '../../domain/models/microsoft/microsoft-sign-in-start.interface';
import { StartMicrosoftSignInRequest } from '../../domain/models/microsoft/start-microsoft-sign-in-request.interface';

@Injectable({ providedIn: 'root' })
export class DataMicrosoftSignInService {
  private readonly http = inject(HttpClient);

  start(body: StartMicrosoftSignInRequest): Observable<MicrosoftSignInStart> {
    return this.http.post<MicrosoftSignInStart>(ApiRoutes.MICROSOFT_SIGN_INS, body);
  }

  renew(accountId: string): Observable<MicrosoftSignInStart> {
    return this.http.post<MicrosoftSignInStart>(microsoftRenewUrl(accountId), null);
  }

  startOpenLinks(accountId: string): Observable<MicrosoftSignInStart> {
    return this.http.post<MicrosoftSignInStart>(microsoftOpenLinksUrl(accountId), null);
  }

  complete(signInId: string): Observable<HttpResponse<MicrosoftSignInCompletion | null>> {
    return this.http.post<MicrosoftSignInCompletion | null>(microsoftCompleteUrl(signInId), null, { observe: 'response' });
  }
}
