// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The passkeys of the owner (internet mode only): sign-in without a user name, the step-up by passkey, adding one (fresh sign-in),
 * the list, renaming and removing, and lifting the locks of the sign-in brake (only after a passkey proved this session). Every
 * ceremony asks the API for options, lets the browser answer them and sends the answer back; a browser failure arrives as a
 * PasskeyCeremonyError, an API refusal as the HTTP error. Nothing secret is kept: the ceremony is an HttpOnly cookie of the API.
 * @param label - The name of a passkey, as the owner typed it (the API trims and checks it)
 */
import { inject, Injectable } from '@angular/core';
import { from, Observable, switchMap, tap } from 'rxjs';
import { Passkey } from '../../domain/models/session/passkey.interface';
import { DataPasskeysService } from '../../infrastructure/api/data-passkeys.service';
import { BrowserPasskeyService } from '../../infrastructure/webauthn/browser-passkey.service';
import { SessionService } from './session.service';

@Injectable({ providedIn: 'root' })
export class PasskeyService {
  private readonly api = inject(DataPasskeysService);
  private readonly browser = inject(BrowserPasskeyService);
  private readonly session = inject(SessionService);

  supported(): boolean {
    return this.browser.supported();
  }

  signIn(): Observable<void> {
    return this.api.signInOptions().pipe(
      switchMap((options) => from(this.browser.get(options))),
      switchMap((credential) => this.api.signIn(credential)),
      tap(() => this.session.acceptPasskeySignIn()),
    );
  }

  stepUp(): Observable<void> {
    return this.api.stepUpOptions().pipe(
      switchMap((options) => from(this.browser.get(options))),
      switchMap((credential) => this.api.stepUp(credential)),
    );
  }

  add(label: string): Observable<Passkey> {
    return this.api.registrationOptions().pipe(
      switchMap((options) => from(this.browser.create(options))),
      switchMap((credential) => this.api.register(label, credential)),
    );
  }

  list(): Observable<Passkey[]> {
    return this.api.list();
  }

  rename(id: string, label: string): Observable<void> {
    return this.api.rename(id, label);
  }

  remove(id: string): Observable<void> {
    return this.api.remove(id);
  }

  liftLocks(): Observable<void> {
    return this.api.liftLocks();
  }
}
