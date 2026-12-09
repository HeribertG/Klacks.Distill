// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * HTTP client of the channel setup guide: the overview, the claim of the one self-opening (atStart: the page has just started, the
 * only moment its one comeback may be claimed), and the writes of the guide's own state
 * (choose, skip one kind, postpone, finish). The request guard header comes from the interceptor. No retry: a write is sent once.
 */
import { HttpClient } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { ApiRoutes, channelSetupSkipUrl } from '../../domain/constants/api-routes.constants';
import { ChannelSetupAutoOpenAnswer } from '../../domain/models/channel-setup/channel-setup-auto-open-answer.interface';
import { ChannelSetupOverview } from '../../domain/models/channel-setup/channel-setup-overview.interface';
import { SourceKind } from '../../domain/models/mailboxes/source-kind.type';

@Injectable({ providedIn: 'root' })
export class DataChannelSetupService {
  private readonly http = inject(HttpClient);

  overview(): Observable<ChannelSetupOverview> {
    return this.http.get<ChannelSetupOverview>(ApiRoutes.CHANNEL_SETUP);
  }

  claimAutoOpen(atStart: boolean): Observable<ChannelSetupAutoOpenAnswer> {
    return this.http.post<ChannelSetupAutoOpenAnswer>(ApiRoutes.CHANNEL_SETUP_AUTO_OPEN, null, { params: { atStart } });
  }

  choose(kinds: readonly SourceKind[]): Observable<void> {
    return this.http.post<void>(ApiRoutes.CHANNEL_SETUP_CHOOSE, { kinds });
  }

  skip(kind: SourceKind): Observable<void> {
    return this.http.post<void>(channelSetupSkipUrl(kind), null);
  }

  postpone(): Observable<void> {
    return this.http.post<void>(ApiRoutes.CHANNEL_SETUP_POSTPONE, null);
  }

  finish(): Observable<void> {
    return this.http.post<void>(ApiRoutes.CHANNEL_SETUP_FINISH, null);
  }
}
