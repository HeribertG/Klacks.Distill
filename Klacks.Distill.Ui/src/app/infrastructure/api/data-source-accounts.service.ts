// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * HTTP client of the source accounts (mailboxes and chat accounts): list, create a password mailbox, connection test, the release
 * of one more try after the sign-in halt,
 * delete, password change, the change of the connection settings of a password mailbox (tested before they are stored), the processing mode of a chat account, the name, the icon and the two step-back switches (read, answered) of any account, the "do not ask again" for the open links of a Microsoft mailbox and the server
 * proposal for a mail address. Secrets are
 * only sent, never received. remove reads the header X-Distill-Remote-Logout of a removed Telegram account (none, done or failed).
 */
import { HttpClient } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { map, Observable } from 'rxjs';
import {
  ApiRoutes,
  sourceAccountConnectionUrl,
  sourceAccountDisplayNameUrl,
  sourceAccountHaltReleaseUrl,
  sourceAccountIconUrl,
  sourceAccountPasswordUrl,
  sourceAccountProcessingModeUrl,
  sourceAccountStepBackAnsweredUrl,
  sourceAccountStepBackUrl,
  sourceAccountOpenLinksDeclinedUrl,
  sourceAccountTestUrl,
  sourceAccountUrl,
} from '../../domain/constants/api-routes.constants';
import { REMOTE_LOGOUT_HEADER_NAME } from '../../domain/constants/request-header.constants';
import { remoteLogoutOf } from '../../domain/helpers/remote-logout.helper';
import { ChangeMailboxConnectionRequest } from '../../domain/models/mailboxes/change-mailbox-connection-request.interface';
import { ChangeMailboxPasswordRequest } from '../../domain/models/mailboxes/change-mailbox-password-request.interface';
import { ConnectionTestResult } from '../../domain/models/mailboxes/connection-test-result.interface';
import { CreateSourceAccountRequest } from '../../domain/models/mailboxes/create-source-account-request.interface';
import { MailboxConnectionChange } from '../../domain/models/mailboxes/mailbox-connection-change.interface';
import { MailboxProposalRequest } from '../../domain/models/mailboxes/mailbox-proposal-request.interface';
import { MailboxProposal } from '../../domain/models/mailboxes/mailbox-proposal.interface';
import { SourceAccountSummary } from '../../domain/models/mailboxes/source-account-summary.interface';
import { UpdateAccountIconRequest } from '../../domain/models/mailboxes/update-account-icon-request.interface';
import { UpdateDisplayNameRequest } from '../../domain/models/mailboxes/update-display-name-request.interface';
import { UpdateProcessingModeRequest } from '../../domain/models/mailboxes/update-processing-mode-request.interface';
import { UpdateStepBackRequest } from '../../domain/models/mailboxes/update-step-back-request.interface';
import { UpdateOpenLinksDeclinedRequest } from '../../domain/models/mailboxes/update-open-links-declined-request.interface';
import { RemoteLogout } from '../../domain/models/telegram/remote-logout.type';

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

  releaseSignInHalt(id: string): Observable<void> {
    return this.http.post<void>(sourceAccountHaltReleaseUrl(id), null);
  }

  remove(id: string): Observable<RemoteLogout> {
    return this.http
      .delete<void>(sourceAccountUrl(id), { observe: 'response' })
      .pipe(map((response) => remoteLogoutOf(response.headers.get(REMOTE_LOGOUT_HEADER_NAME))));
  }

  changePassword(id: string, body: ChangeMailboxPasswordRequest): Observable<void> {
    return this.http.put<void>(sourceAccountPasswordUrl(id), body);
  }

  changeConnection(id: string, body: ChangeMailboxConnectionRequest): Observable<MailboxConnectionChange> {
    return this.http.put<MailboxConnectionChange>(sourceAccountConnectionUrl(id), body);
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

  setStepBackWhenRead(id: string, body: UpdateStepBackRequest): Observable<void> {
    return this.http.put<void>(sourceAccountStepBackUrl(id), body);
  }

  setStepBackWhenAnswered(id: string, body: UpdateStepBackRequest): Observable<void> {
    return this.http.put<void>(sourceAccountStepBackAnsweredUrl(id), body);
  }

  setOpenLinksDeclined(id: string, body: UpdateOpenLinksDeclinedRequest): Observable<void> {
    return this.http.put<void>(sourceAccountOpenLinksDeclinedUrl(id), body);
  }
}
