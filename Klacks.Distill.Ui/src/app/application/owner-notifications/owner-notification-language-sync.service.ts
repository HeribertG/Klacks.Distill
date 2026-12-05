// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Makes the language of the notification messages follow the UI language chosen in the profile: the server writes the Telegram
 * messages in the language it stores, so a change of the UI language is written there too. Best effort: a failure (no session, no
 * connection, a refusal) is swallowed and says nothing, because the settings card sends the profile language with every save anyway.
 * @param language - The UI language just chosen
 */
import { inject, Injectable } from '@angular/core';
import { catchError, EMPTY, Observable } from 'rxjs';
import { UiLanguage } from '../../domain/models/preferences/ui-language.type';
import { DataOwnerNotificationsService } from '../../infrastructure/api/data-owner-notifications.service';

@Injectable({ providedIn: 'root' })
export class OwnerNotificationLanguageSyncService {
  private readonly api = inject(DataOwnerNotificationsService);

  follow(language: UiLanguage): Observable<void> {
    return this.api.updateLanguage({ language }).pipe(catchError(() => EMPTY));
  }
}
