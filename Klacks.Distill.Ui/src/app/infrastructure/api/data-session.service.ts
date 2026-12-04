// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * HTTP client of the session routes: state, first-start setup, sign-in, sign-out of this device, password change, the list of
 * signed-in devices, signing out one of them and signing out everywhere. The session itself is
 * the HttpOnly cookie the API sets; nothing here reads or stores it.
 */
import { HttpClient } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { ApiRoutes } from '../../domain/constants/api-routes.constants';
import { OwnerDevice } from '../../domain/models/session/owner-device.interface';
import { ChangePasswordRequest } from '../../domain/models/session/change-password-request.interface';
import { PasswordRequest } from '../../domain/models/session/password-request.interface';
import { SetupRequest } from '../../domain/models/session/setup-request.interface';
import { SessionInfo } from '../../domain/models/session/session-info.interface';

@Injectable({ providedIn: 'root' })
export class DataSessionService {
  private readonly http = inject(HttpClient);

  getSession(): Observable<SessionInfo> {
    return this.http.get<SessionInfo>(ApiRoutes.SESSION);
  }

  setup(body: SetupRequest): Observable<void> {
    return this.http.post<void>(ApiRoutes.SESSION_SETUP, body);
  }

  login(body: PasswordRequest): Observable<void> {
    return this.http.post<void>(ApiRoutes.SESSION_LOGIN, body);
  }

  logout(): Observable<void> {
    return this.http.post<void>(ApiRoutes.SESSION_LOGOUT, null);
  }

  changePassword(body: ChangePasswordRequest): Observable<void> {
    return this.http.post<void>(ApiRoutes.SESSION_PASSWORD, body);
  }

  devices(): Observable<OwnerDevice[]> {
    return this.http.get<OwnerDevice[]>(ApiRoutes.SESSION_DEVICES);
  }

  signOutDevice(id: string): Observable<void> {
    return this.http.delete<void>(`${ApiRoutes.SESSION_DEVICES}/${encodeURIComponent(id)}`);
  }

  signOutEverywhere(): Observable<void> {
    return this.http.delete<void>(ApiRoutes.SESSION_DEVICES);
  }
}
