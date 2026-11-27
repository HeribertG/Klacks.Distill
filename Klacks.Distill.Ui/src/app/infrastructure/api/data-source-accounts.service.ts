// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * HTTP client of the mailboxes (source accounts): list, connection test, delete and password change; a later task adds
 * create and the server proposal. Secrets are only sent, never received.
 */
import { HttpClient } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { ApiRoutes, sourceAccountPasswordUrl, sourceAccountTestUrl, sourceAccountUrl } from '../../domain/constants/api-routes.constants';
import { ChangeMailboxPasswordRequest } from '../../domain/models/mailboxes/change-mailbox-password-request.interface';
import { ConnectionTestResult } from '../../domain/models/mailboxes/connection-test-result.interface';
import { SourceAccountSummary } from '../../domain/models/mailboxes/source-account-summary.interface';

@Injectable({ providedIn: 'root' })
export class DataSourceAccountsService {
  private readonly http = inject(HttpClient);

  list(): Observable<readonly SourceAccountSummary[]> {
    return this.http.get<readonly SourceAccountSummary[]>(ApiRoutes.SOURCE_ACCOUNTS);
  }

  test(id: string): Observable<ConnectionTestResult> {
    return this.http.post<ConnectionTestResult>(sourceAccountTestUrl(id), null);
  }

  remove(id: string): Observable<void> {
    return this.http.delete<void>(sourceAccountUrl(id));
  }

  changePassword(id: string, body: ChangeMailboxPasswordRequest): Observable<void> {
    return this.http.put<void>(sourceAccountPasswordUrl(id), body);
  }
}
