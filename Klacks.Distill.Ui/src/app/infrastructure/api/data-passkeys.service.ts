// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * HTTP client of the passkey routes (internet mode only; the API answers 404 in the local mode): the options and the answer of a
 * sign-in, of a step-up and of a registration, the list, renaming and removal of the owner's passkeys and lifting the locks of the
 * sign-in brake. The ceremony is bound to an HttpOnly cookie the API sets with the options; nothing here reads or stores it.
 * @param credential - The answer of the browser in the JSON form of WebAuthn
 * @param label - The name the owner gave a passkey
 */
import { HttpClient } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { ApiRoutes, passkeyUrl } from '../../domain/constants/api-routes.constants';
import { Passkey } from '../../domain/models/session/passkey.interface';
import { PasskeyCreationOptionsJson } from '../../domain/models/session/passkey-creation-options-json.interface';
import { PasskeyCredentialJson } from '../../domain/models/session/passkey-credential-json.interface';
import { PasskeyRequestOptionsJson } from '../../domain/models/session/passkey-request-options-json.interface';

@Injectable({ providedIn: 'root' })
export class DataPasskeysService {
  private readonly http = inject(HttpClient);

  signInOptions(): Observable<PasskeyRequestOptionsJson> {
    return this.http.post<PasskeyRequestOptionsJson>(ApiRoutes.SESSION_PASSKEY_OPTIONS, null);
  }

  signIn(credential: PasskeyCredentialJson): Observable<void> {
    return this.http.post<void>(ApiRoutes.SESSION_PASSKEY, { credential });
  }

  stepUpOptions(): Observable<PasskeyRequestOptionsJson> {
    return this.http.post<PasskeyRequestOptionsJson>(ApiRoutes.SESSION_STEP_UP_PASSKEY_OPTIONS, null);
  }

  stepUp(credential: PasskeyCredentialJson): Observable<void> {
    return this.http.post<void>(ApiRoutes.SESSION_STEP_UP_PASSKEY, { credential });
  }

  list(): Observable<Passkey[]> {
    return this.http.get<Passkey[]>(ApiRoutes.SESSION_PASSKEYS);
  }

  registrationOptions(): Observable<PasskeyCreationOptionsJson> {
    return this.http.post<PasskeyCreationOptionsJson>(ApiRoutes.SESSION_PASSKEYS_OPTIONS, null);
  }

  register(label: string, credential: PasskeyCredentialJson): Observable<Passkey> {
    return this.http.post<Passkey>(ApiRoutes.SESSION_PASSKEYS, { label, credential });
  }

  rename(id: string, label: string): Observable<void> {
    return this.http.put<void>(passkeyUrl(id), { label });
  }

  remove(id: string): Observable<void> {
    return this.http.delete<void>(passkeyUrl(id));
  }

  liftLocks(): Observable<void> {
    return this.http.delete<void>(ApiRoutes.SESSION_LOCKS);
  }
}
