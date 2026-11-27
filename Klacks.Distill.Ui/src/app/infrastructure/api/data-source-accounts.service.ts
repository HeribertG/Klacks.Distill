// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * HTTP client of the source accounts (mailboxes and chat accounts): list, create a password mailbox, connection test,
 * delete, password change, the processing mode of a chat account, the name and the icon of any account and the server
 * proposal for a mail address. Secrets are
 * only sent, never received.
 */
import { HttpClient } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import {
  ApiRoutes,
  sourceAccountDisplayNameUrl,
  sourceAccountIconUrl,
  sourceAccountPasswordUrl,
  sourceAccountProcessingModeUrl,
  sourceAccountTestUrl,
  sourceAccountUrl,
} from '../../domain/constants/api-routes.constants';
import { ChangeMailboxPasswordRequest } from '../../domain/models/mailboxes/change-mailbox-password-request.interface';
import { ConnectionTestResult } from '../../domain/models/mailboxes/connection-test-result.interface';
import { CreateSourceAccountRequest } from '../../domain/models/mailboxes/create-source-account-request.interface';
import { MailboxProposalRequest } from '../../domain/models/mailboxes/mailbox-proposal-request.interface';
import { MailboxProposal } from '../../domain/models/mailboxes/mailbox-proposal.interface';
import { SourceAccountSummary } from '../../domain/models/mailboxes/source-account-summary.interface';
import { UpdateAccountIconRequest } from '../../domain/models/mailboxes/update-account-icon-request.interface';
import { UpdateDisplayNameRequest } from '../../domain/models/mailboxes/update-display-name-request.interface';
import { UpdateProcessingModeRequest } from '../../domain/models/mailboxes/update-processing-mode-request.interface';

@Injectable({ providedIn: 'root' })
export class DataSourceAccountsService {
  private readonly http = inject(HttpClient);

  list(): Observable<readonly SourceAccountSummary[]> {
    return this.http.get<readonly SourceAccountSummary[]>(ApiRoutes.SOURCE_ACCOUNTS);
  }

  create(body: CreateSourceAccountRequest): Observable<string> {
    return this.http.post<string>(ApiRoutes.SOURCE_ACCOUNTS, body);
  }

  propose(body: MailboxProposalRequest): Observable<MailboxProposal> {
    return this.http.post<MailboxProposal>(ApiRoutes.MAILBOX_PROPOSAL, body);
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

  setProcessingMode(id: string, body: UpdateProcessingModeRequest): Observable<void> {
    return this.http.put<void>(sourceAccountProcessingModeUrl(id), body);
  }

  rename(id: string, body: UpdateDisplayNameRequest): Observable<void> {
    return this.http.put<void>(sourceAccountDisplayNameUrl(id), body);
  }

  setIcon(id: string, body: UpdateAccountIconRequest): Observable<void> {
    return this.http.put<void>(sourceAccountIconUrl(id), body);
  }
}
