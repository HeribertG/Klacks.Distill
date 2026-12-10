// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * HTTP client of the general settings: language of the notes, daily token budget, and today's use, and the schedule of the automatic reading.
 * followUiLanguage reports the UI language, so that the server makes the note language follow it unless the owner chose a note
 * language himself.
 */
import { HttpClient } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { ApiRoutes } from '../../domain/constants/api-routes.constants';
import { DistillSettings } from '../../domain/models/settings/distill-settings.interface';
import { FollowUiLanguageRequest } from '../../domain/models/settings/follow-ui-language-request.interface';
import { PollingSettings } from '../../domain/models/settings/polling-settings.interface';
import { UpdateDistillSettingsRequest } from '../../domain/models/settings/update-distill-settings-request.interface';
import { UpdatePollingSettingsRequest } from '../../domain/models/settings/update-polling-settings-request.interface';

@Injectable({ providedIn: 'root' })
export class DataSettingsService {
  private readonly http = inject(HttpClient);

  get(): Observable<DistillSettings> {
    return this.http.get<DistillSettings>(ApiRoutes.SETTINGS);
  }

  update(body: UpdateDistillSettingsRequest): Observable<void> {
    return this.http.put<void>(ApiRoutes.SETTINGS, body);
  }

  polling(): Observable<PollingSettings> {
    return this.http.get<PollingSettings>(ApiRoutes.SETTINGS_POLLING);
  }

  updatePolling(body: UpdatePollingSettingsRequest): Observable<void> {
    return this.http.put<void>(ApiRoutes.SETTINGS_POLLING, body);
  }

  followUiLanguage(body: FollowUiLanguageRequest): Observable<void> {
    return this.http.put<void>(ApiRoutes.SETTINGS_NOTE_LANGUAGE_UI_LANGUAGE, body);
  }
}
