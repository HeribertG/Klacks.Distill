// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Knows the session state of the owner as the API reports it (GET /api/session) and runs setup, sign-in, password change
 * and sign-out. Holds nothing secret: the session is the HttpOnly cookie, passwords pass straight through to the request
 * and are never kept. A sign-out marks the session signed out only after the API confirmed it (204); the API then ends
 * the session of this browser only (other devices stay signed in; the profile page signs them out).
 * @param state - Last state the API reported; null before the first answer
 * @param checkFailed - True when the last state request did not get an answer (API down or a server error)
 * @param passwordMinLength - Password rule of the API (characters)
 * @param passwordMaxLength - Password rule of the API (characters)
 * @param hasProfilePicture - True when the API holds a profile picture of the owner
 * @param profilePictureVersion - Time of the last picture change as the API reports it; the cache key of the picture URL
 * @param profilePictureInfoKnown - False from a sign-in until the next answer of GET /api/session, so the page asks for the picture
 * state once
 * @param setupCodeRequired - True when the API asks for the one-time setup code of the internet mode at the first setup
 * @param secondFactorRequired - True when the sign-in needs an authenticator code or a recovery code with the password
 * @param passkeysEnabled - True when the API offers passkeys (internet mode only)
 */
import { inject, Injectable, signal } from '@angular/core';
import { catchError, map, Observable, of, tap } from 'rxjs';
import { ChangePasswordRequest } from '../../domain/models/session/change-password-request.interface';
import { LoginRequest } from '../../domain/models/session/login-request.interface';
import { SecondFactorCode } from '../../domain/models/session/second-factor-code.type';
import { SessionInfo } from '../../domain/models/session/session-info.interface';
import { SetupRequest } from '../../domain/models/session/setup-request.interface';
import { TotpEnrolment } from '../../domain/models/session/totp-enrolment.interface';
import { SessionState } from '../../domain/models/session/session-state.type';
import { DataSessionService } from '../../infrastructure/api/data-session.service';

const DEFAULT_PASSWORD_MIN_LENGTH = 12;
const DEFAULT_PASSWORD_MAX_LENGTH = 128;

@Injectable({ providedIn: 'root' })
export class SessionService {
  private readonly api = inject(DataSessionService);

  readonly state = signal<SessionState | null>(null);
  readonly checkFailed = signal(false);
  readonly passwordMinLength = signal(DEFAULT_PASSWORD_MIN_LENGTH);
  readonly passwordMaxLength = signal(DEFAULT_PASSWORD_MAX_LENGTH);
  readonly hasProfilePicture = signal(false);
  readonly profilePictureVersion = signal(0);
  readonly profilePictureInfoKnown = signal(false);
  readonly setupCodeRequired = signal(false);
  readonly secondFactorRequired = signal(false);
  readonly passkeysEnabled = signal(false);

  refresh(): Observable<SessionState | null> {
    return this.api.getSession().pipe(
      tap((info) => this.accept(info)),
      map((info) => info.state),
      catchError(() => {
        this.checkFailed.set(true);
        return of(null);
      }),
    );
  }

  /**
   * Sets up the owner and signs in. Answers the first recovery codes (internet mode, where the setup also confirms the authenticator or
   * the first passkey) or null (local mode).
   */
  setup(
    password: string,
    setupCode?: string,
    secondFactor?: Pick<SetupRequest, 'enrolmentId' | 'totpCode' | 'passkeyLabel' | 'passkeyCredential'>,
  ): Observable<readonly string[] | null> {
    const body: SetupRequest = { password, ...(setupCode === undefined ? {} : { setupCode }), ...secondFactor };
    return this.api.setup(body).pipe(
      tap(() => this.markSignedIn()),
      map((answer) => answer?.recoveryCodes ?? null),
    );
  }

  /** Checks the one-time setup code of the internet mode on its own, before the password step (204 right, 403 wrong, 429 blocked). */
  checkSetupCode(setupCode: string): Observable<void> {
    return this.api.checkSetupCode(setupCode);
  }

  /** Starts the authenticator of the first setup in the internet mode; the answer carries its key once. */
  startSetupAuthenticator(setupCode: string): Observable<TotpEnrolment> {
    return this.api.startSetupAuthenticator(setupCode);
  }

  login(password: string, code?: SecondFactorCode): Observable<void> {
    const body: LoginRequest = code === undefined ? { password } : { password, ...code };
    return this.api.login(body).pipe(tap(() => this.markSignedIn()));
  }

  /** Marks the session signed in after the API accepted a passkey sign-in (its answer set the session cookie). */
  acceptPasskeySignIn(): void {
    this.markSignedIn();
  }

  changePassword(request: ChangePasswordRequest): Observable<void> {
    return this.api.changePassword(request);
  }

  logout(): Observable<void> {
    return this.api.logout().pipe(tap(() => this.markSignedOut()));
  }

  markSignedOut(): void {
    this.state.set('SignedOut');
    this.setProfilePicture(false, 0);
    this.profilePictureInfoKnown.set(false);
  }

  refreshProfilePicture(): Observable<boolean> {
    return this.api.getSession().pipe(
      tap((info) => this.acceptProfilePicture(info)),
      map(() => true),
      catchError(() => of(false)),
    );
  }

  setProfilePicture(has: boolean, version: number): void {
    this.hasProfilePicture.set(has);
    this.profilePictureVersion.set(version);
  }

  private markSignedIn(): void {
    this.state.set('SignedIn');
    this.profilePictureInfoKnown.set(false);
  }

  private acceptProfilePicture(info: SessionInfo): void {
    this.setProfilePicture(info.hasProfilePicture ?? false, info.profilePictureVersion ?? 0);
    this.profilePictureInfoKnown.set(true);
  }

  private accept(info: SessionInfo): void {
    this.checkFailed.set(false);
    this.state.set(info.state);
    this.passwordMinLength.set(info.passwordMinLength);
    this.passwordMaxLength.set(info.passwordMaxLength);
    this.setupCodeRequired.set(info.setupCodeRequired ?? false);
    this.secondFactorRequired.set(info.secondFactorRequired ?? false);
    this.passkeysEnabled.set(info.passkeysEnabled ?? false);
    this.acceptProfilePicture(info);
  }
}
