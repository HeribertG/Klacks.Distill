// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * HTTP client of the briefing ("Seit deinem letzten Besuch"): the new notes since the owner's last look, the "seen" that moves that
 * mark forward on the server, and the briefing settings (switch of the briefing sentence and the pause).
 */
import { HttpClient } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { ApiRoutes } from '../../domain/constants/api-routes.constants';
import { BriefingAnswer } from '../../domain/models/briefing/briefing-answer.interface';
import { BriefingSeenRequest } from '../../domain/models/briefing/briefing-seen-request.interface';
import { BriefingSettings } from '../../domain/models/settings/briefing-settings.interface';

@Injectable({ providedIn: 'root' })
export class DataBriefingService {
  private readonly http = inject(HttpClient);

  get(): Observable<BriefingAnswer> {
    return this.http.get<BriefingAnswer>(ApiRoutes.BRIEFING);
  }

  seen(body: BriefingSeenRequest): Observable<void> {
    return this.http.post<void>(ApiRoutes.BRIEFING_SEEN, body);
  }

  settings(): Observable<BriefingSettings> {
    return this.http.get<BriefingSettings>(ApiRoutes.SETTINGS_BRIEFING);
  }

  updateSettings(body: BriefingSettings): Observable<void> {
    return this.http.put<void>(ApiRoutes.SETTINGS_BRIEFING, body);
  }
}
