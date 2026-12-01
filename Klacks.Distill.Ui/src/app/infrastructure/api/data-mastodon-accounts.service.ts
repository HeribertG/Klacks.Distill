// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * HTTP client of the Mastodon accounts: creating an account from the address of the instance and the access token, and
 * renewing the token of an account. The token is only sent in the request body, never received and never part of an address.
 */
import { HttpClient } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { ApiRoutes, mastodonAccountTokenUrl } from '../../domain/constants/api-routes.constants';
import { CreateMastodonAccountRequest } from '../../domain/models/mastodon/create-mastodon-account-request.interface';
import { MastodonAccountCreated } from '../../domain/models/mastodon/mastodon-account-created.interface';
import { RenewMastodonTokenRequest } from '../../domain/models/mastodon/renew-mastodon-token-request.interface';

@Injectable({ providedIn: 'root' })
export class DataMastodonAccountsService {
  private readonly http = inject(HttpClient);

  create(body: CreateMastodonAccountRequest): Observable<MastodonAccountCreated> {
    return this.http.post<MastodonAccountCreated>(ApiRoutes.MASTODON_ACCOUNTS, body);
  }

  renewToken(id: string, key: string): Observable<void> {
    const body: RenewMastodonTokenRequest = { accessToken: key };
    return this.http.put<void>(mastodonAccountTokenUrl(id), body);
  }
}
