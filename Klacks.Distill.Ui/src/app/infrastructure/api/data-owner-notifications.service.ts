// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * HTTP client of the owner notification routes: the settings (read and save; the bot token goes out once in the body of the save),
 * the language of the messages alone (when the profile language changes), the pairing with the owner's own bot (start, look once, confirm, cancel, remove the recipient), the test message and the open
 * situations for the bell. Nothing is repeated: a refused write fails the same way again, and confirm sends no value (the server
 * stores the chat it found itself).
 * @param body - The new notification settings, or the new message language
 */
import { HttpClient } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { ApiRoutes } from '../../domain/constants/api-routes.constants';
import { BotPairingStart } from '../../domain/models/owner-notifications/bot-pairing-start.interface';
import { BotPairingStatus } from '../../domain/models/owner-notifications/bot-pairing-status.interface';
import { OwnerNotificationOverview } from '../../domain/models/owner-notifications/owner-notification-overview.interface';
import { OwnerNotificationSettings } from '../../domain/models/owner-notifications/owner-notification-settings.interface';
import { OwnerNotificationTestAnswer } from '../../domain/models/owner-notifications/owner-notification-test-answer.interface';
import { UpdateOwnerNotificationLanguageRequest } from '../../domain/models/owner-notifications/update-owner-notification-language-request.interface';
import { UpdateOwnerNotificationSettingsRequest } from '../../domain/models/owner-notifications/update-owner-notification-settings-request.interface';

@Injectable({ providedIn: 'root' })
export class DataOwnerNotificationsService {
  private readonly http = inject(HttpClient);

  settings(): Observable<OwnerNotificationSettings> {
    return this.http.get<OwnerNotificationSettings>(ApiRoutes.OWNER_NOTIFICATIONS_SETTINGS);
  }

  updateSettings(body: UpdateOwnerNotificationSettingsRequest): Observable<void> {
    return this.http.put<void>(ApiRoutes.OWNER_NOTIFICATIONS_SETTINGS, body);
  }

  updateLanguage(body: UpdateOwnerNotificationLanguageRequest): Observable<void> {
    return this.http.put<void>(ApiRoutes.OWNER_NOTIFICATIONS_LANGUAGE, body);
  }

  startPairing(): Observable<BotPairingStart> {
    return this.http.post<BotPairingStart>(ApiRoutes.OWNER_NOTIFICATIONS_PAIRING, null);
  }

  checkPairing(): Observable<BotPairingStatus> {
    return this.http.post<BotPairingStatus>(ApiRoutes.OWNER_NOTIFICATIONS_PAIRING_CHECK, null);
  }

  confirmPairing(): Observable<void> {
    return this.http.post<void>(ApiRoutes.OWNER_NOTIFICATIONS_PAIRING_CONFIRM, null);
  }

  cancelPairing(): Observable<void> {
    return this.http.delete<void>(ApiRoutes.OWNER_NOTIFICATIONS_PAIRING);
  }

  removeRecipient(): Observable<void> {
    return this.http.delete<void>(ApiRoutes.OWNER_NOTIFICATIONS_RECIPIENT);
  }

  sendTest(): Observable<OwnerNotificationTestAnswer> {
    return this.http.post<OwnerNotificationTestAnswer>(ApiRoutes.OWNER_NOTIFICATIONS_TEST, null);
  }

  open(): Observable<OwnerNotificationOverview> {
    return this.http.get<OwnerNotificationOverview>(ApiRoutes.OWNER_NOTIFICATIONS_OPEN);
  }
}
