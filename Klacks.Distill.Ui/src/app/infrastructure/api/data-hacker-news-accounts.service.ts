// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * HTTP client of the Hacker News accounts: creating an account from the public user name. Hacker News has no key or token, so
 * nothing secret is sent; deleting, listing, renaming, the mode, the icon and the connection test use the source-account routes.
 */
import { HttpClient } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { ApiRoutes } from '../../domain/constants/api-routes.constants';
import { CreateHackerNewsAccountRequest } from '../../domain/models/hacker-news/create-hacker-news-account-request.interface';
import { HackerNewsAccountCreated } from '../../domain/models/hacker-news/hacker-news-account-created.interface';

@Injectable({ providedIn: 'root' })
export class DataHackerNewsAccountsService {
  private readonly http = inject(HttpClient);

  create(body: CreateHackerNewsAccountRequest): Observable<HackerNewsAccountCreated> {
    return this.http.post<HackerNewsAccountCreated>(ApiRoutes.HACKER_NEWS_ACCOUNTS, body);
  }
}
