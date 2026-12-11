// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * HTTP client of the session routes: state, first-start setup (with its authenticator or first passkey in the internet mode), sign-in, sign-out of this
 * device, password change, the list of signed-in devices, signing out one of them, signing out everywhere, one page of the sign-in log,
 * and the second factor: its state, the step-up, the set-up, confirmation and removal of the authenticator and new recovery codes, and
 * the announced changes of the recovery way (list, cancel, cancel without a session with an app code). The session itself is
 * the HttpOnly cookie the API sets; nothing here reads or stores it.
 */
import { HttpClient, HttpParams } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { ApiRoutes } from '../../domain/constants/api-routes.constants';
import { PasskeyCreationOptionsJson } from '../../domain/models/session/passkey-creation-options-json.interface';
import { OwnerDevice } from '../../domain/models/session/owner-device.interface';
import { PendingSecurityChanges } from '../../domain/models/session/pending-security-changes.interface';
import { SignInEvent } from '../../domain/models/session/sign-in-event.interface';
import { PagedList } from '../../domain/models/shared/paged-list.interface';
import { ChangePasswordRequest } from '../../domain/models/session/change-password-request.interface';
import { LoginRequest } from '../../domain/models/session/login-request.interface';
import { RecoveryCodesAnswer } from '../../domain/models/session/recovery-codes-answer.interface';
import { SecondFactorStatus } from '../../domain/models/session/second-factor-status.interface';
import { StepUpRequest } from '../../domain/models/session/step-up-request.interface';
import { TotpCodeRequest } from '../../domain/models/session/totp-code-request.interface';
import { TotpEnrolment } from '../../domain/models/session/totp-enrolment.interface';
import { SetupRequest } from '../../domain/models/session/setup-request.interface';
import { SessionInfo } from '../../domain/models/session/session-info.interface';

@Injectable({ providedIn: 'root' })
export class DataSessionService {
  private readonly http = inject(HttpClient);

  getSession(): Observable<SessionInfo> {
    return this.http.get<SessionInfo>(ApiRoutes.SESSION);
  }

  setup(body: SetupRequest): Observable<RecoveryCodesAnswer | null> {
    return this.http.post<RecoveryCodesAnswer | null>(ApiRoutes.SESSION_SETUP, body);
  }

  checkSetupCode(setupCode: string): Observable<void> {
    return this.http.post<void>(ApiRoutes.SESSION_SETUP_CODE, { setupCode });
  }

  startSetupAuthenticator(setupCode: string): Observable<TotpEnrolment> {
    return this.http.post<TotpEnrolment>(ApiRoutes.SESSION_SETUP_AUTHENTICATOR, { setupCode });
  }

  startSetupPasskey(setupCode: string): Observable<PasskeyCreationOptionsJson> {
    return this.http.post<PasskeyCreationOptionsJson>(ApiRoutes.SESSION_SETUP_PASSKEY_OPTIONS, { setupCode });
  }

  login(body: LoginRequest): Observable<void> {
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

  pendingChanges(): Observable<PendingSecurityChanges> {
    return this.http.get<PendingSecurityChanges>(ApiRoutes.SESSION_PENDING_CHANGES);
  }

  cancelPendingChanges(): Observable<void> {
    return this.http.delete<void>(ApiRoutes.SESSION_PENDING_CHANGES);
  }

  acknowledgeSignInCancelNotice(): Observable<void> {
    return this.http.delete<void>(ApiRoutes.SESSION_PENDING_CHANGES_NOTICE);
  }

  cancelPendingChangesWithCode(body: TotpCodeRequest): Observable<void> {
    return this.http.post<void>(ApiRoutes.SESSION_PENDING_CHANGES_CANCEL, body);
  }

  signInEvents(page: number, pageSize: number): Observable<PagedList<SignInEvent>> {
    const params = new HttpParams().set('page', page).set('pageSize', pageSize);
    return this.http.get<PagedList<SignInEvent>>(ApiRoutes.SESSION_EVENTS, { params });
  }

  stepUp(body: StepUpRequest): Observable<void> {
    return this.http.post<void>(ApiRoutes.SESSION_STEP_UP, body);
  }

  secondFactor(): Observable<SecondFactorStatus> {
    return this.http.get<SecondFactorStatus>(ApiRoutes.SESSION_SECOND_FACTOR);
  }

  startTotpEnrolment(currentCode?: string): Observable<TotpEnrolment> {
    return this.http.post<TotpEnrolment>(ApiRoutes.SESSION_TOTP_ENROLMENT, currentCode === undefined ? null : { currentCode });
  }

  confirmTotp(body: TotpCodeRequest): Observable<RecoveryCodesAnswer> {
    return this.http.post<RecoveryCodesAnswer>(ApiRoutes.SESSION_TOTP, body);
  }

  disableTotp(body: TotpCodeRequest): Observable<void> {
    return this.http.post<void>(ApiRoutes.SESSION_TOTP_DISABLE, body);
  }

  renewRecoveryCodes(currentCode?: string): Observable<RecoveryCodesAnswer> {
    return this.http.post<RecoveryCodesAnswer>(ApiRoutes.SESSION_RECOVERY_CODES, currentCode === undefined ? null : { currentCode });
  }
}
