// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * HTTP client of the settings of the built-in Microsoft sign-in: read the state, enter an own application id, go back to the
 * standard. The request guard header comes from the interceptor. No retry: a write is sent once.
 */
import { HttpClient } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { ApiRoutes } from '../../domain/constants/api-routes.constants';
import { MicrosoftSignInSettings } from '../../domain/models/microsoft/microsoft-sign-in-settings.interface';

@Injectable({ providedIn: 'root' })
export class DataMicrosoftSignInSettingsService {
  private readonly http = inject(HttpClient);

  get(): Observable<MicrosoftSignInSettings> {
    return this.http.get<MicrosoftSignInSettings>(ApiRoutes.MICROSOFT_SIGN_IN_SETTINGS);
  }

  set(clientId: string): Observable<void> {
    return this.http.put<void>(ApiRoutes.MICROSOFT_SIGN_IN_SETTINGS, { clientId });
  }

  reset(): Observable<void> {
    return this.http.delete<void>(ApiRoutes.MICROSOFT_SIGN_IN_SETTINGS);
  }
}
