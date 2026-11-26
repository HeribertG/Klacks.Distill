// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * HTTP client of the mailboxes (source accounts): list; later tasks add create, test, delete, password change and the
 * server proposal. Secrets are only sent, never received.
 */
import { HttpClient } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { ApiRoutes } from '../../domain/constants/api-routes.constants';
import { SourceAccountSummary } from '../../domain/models/mailboxes/source-account-summary.interface';

@Injectable({ providedIn: 'root' })
export class DataSourceAccountsService {
  private readonly http = inject(HttpClient);

  list(): Observable<readonly SourceAccountSummary[]> {
    return this.http.get<readonly SourceAccountSummary[]>(ApiRoutes.SOURCE_ACCOUNTS);
  }
}
