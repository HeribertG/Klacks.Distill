// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * HTTP client of the WhatsApp and Signal accounts (linked devices): the helper list (whether the helper program of each network is
 * installed and verified), starting a link of a new account, starting a re-link of a stored one, reading the state of a link,
 * cancelling it, the supervisor's session list, «Erneut versuchen» for a stopped helper and «Hilfsprogramm einspielen» for the Signal
 * helper (the request carries nothing; the server picks the release and checks it). The phone number of a pairing code is
 * only sent in a request body, never received and never part of an address; the QR string and the pairing code are only received
 * and handed on, never kept here. Nothing here retries a request. Provided in root, so a cancel that is subscribed without a
 * lifetime still reaches the API when the dialog that sent it is gone. Deleting, renaming, the preview switch and the connection
 * test use the source-account routes.
 */
import { HttpClient } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import {
  ApiRoutes,
  linkedDeviceLinkCancelUrl,
  linkedDeviceLinkUrl,
  linkedDeviceRelinkUrl,
  linkedDeviceRestartUrl,
} from '../../domain/constants/api-routes.constants';
import { LinkStatus } from '../../domain/models/linked-devices/link-status.interface';
import { LinkedDeviceHelperInfo } from '../../domain/models/linked-devices/linked-device-helper-info.interface';
import { LinkedDeviceSession } from '../../domain/models/linked-devices/linked-device-session.interface';
import { SignalHelperInstallAnswer } from '../../domain/models/linked-devices/signal-helper-install-answer.interface';
import { RelinkRequest } from '../../domain/models/linked-devices/relink-request.interface';
import { StartLinkRequest } from '../../domain/models/linked-devices/start-link-request.interface';
import { StartedLink } from '../../domain/models/linked-devices/started-link.interface';

@Injectable({ providedIn: 'root' })
export class DataLinkedDevicesService {
  private readonly http = inject(HttpClient);

  helpers(): Observable<readonly LinkedDeviceHelperInfo[]> {
    return this.http.get<readonly LinkedDeviceHelperInfo[]>(ApiRoutes.LINKED_DEVICE_HELPERS);
  }

  start(body: StartLinkRequest): Observable<StartedLink> {
    return this.http.post<StartedLink>(ApiRoutes.LINKED_DEVICE_LINKS, body);
  }

  relink(accountId: string, body: RelinkRequest): Observable<StartedLink> {
    return this.http.post<StartedLink>(linkedDeviceRelinkUrl(accountId), body);
  }

  status(linkId: string): Observable<LinkStatus> {
    return this.http.get<LinkStatus>(linkedDeviceLinkUrl(linkId));
  }

  cancel(linkId: string): Observable<void> {
    return this.http.post<void>(linkedDeviceLinkCancelUrl(linkId), null);
  }

  sessions(): Observable<readonly LinkedDeviceSession[]> {
    return this.http.get<readonly LinkedDeviceSession[]>(ApiRoutes.LINKED_DEVICE_SESSIONS);
  }

  restart(accountId: string): Observable<void> {
    return this.http.post<void>(linkedDeviceRestartUrl(accountId), null);
  }

  installSignalHelper(): Observable<SignalHelperInstallAnswer> {
    return this.http.post<SignalHelperInstallAnswer>(ApiRoutes.LINKED_DEVICE_SIGNAL_INSTALL, null);
  }
}
