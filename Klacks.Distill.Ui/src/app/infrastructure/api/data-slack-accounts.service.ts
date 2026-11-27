// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * HTTP client of the Slack accounts: the app manifest the user pastes into Slack (plain text, read as text and not as JSON),
 * creating an account from a user token, and renewing the token of an account. The token is only sent in the request
 * body, never received and never part of an address.
 */
import { HttpClient } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { ApiRoutes, slackAccountTokenUrl } from '../../domain/constants/api-routes.constants';
import { CreateSlackAccountRequest } from '../../domain/models/slack/create-slack-account-request.interface';
import { RenewSlackTokenRequest } from '../../domain/models/slack/renew-slack-token-request.interface';
import { SlackAccountCreated } from '../../domain/models/slack/slack-account-created.interface';

@Injectable({ providedIn: 'root' })
export class DataSlackAccountsService {
  private readonly http = inject(HttpClient);

  appManifest(): Observable<string> {
    return this.http.get(ApiRoutes.SLACK_APP_MANIFEST, { responseType: 'text' });
  }

  create(body: CreateSlackAccountRequest): Observable<SlackAccountCreated> {
    return this.http.post<SlackAccountCreated>(ApiRoutes.SLACK_ACCOUNTS, body);
  }

  renewToken(id: string, body: RenewSlackTokenRequest): Observable<void> {
    return this.http.put<void>(slackAccountTokenUrl(id), body);
  }
}
