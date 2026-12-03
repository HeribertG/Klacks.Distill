// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Data flow of the card "Benachrichtigungen" of the settings page: the stored notification settings (never the bot token, only
 * whether one is stored) and the actions on them. A failed load becomes an i18n key, a 401 gives none (the sign-in page takes over).
 * save, removeRecipient and sendTest return the i18n key of the refusal or the outcome (sendTest also the seconds of a cooldown), or
 * that the session ended; whatever worked or was tried reloads the settings and the overview of the bell (refresh), because the
 * state of the channel may have changed. The bot token is only a field of the request of one save: it is never kept here. Provided
 * by the card, so the data ends with it.
 * @param settings - The stored settings; null before the first answer
 * @param settingsLoading - True while the settings load
 * @param settingsErrorKey - i18n key of the error text of the last load; null when it worked
 * @param request - The body of a save
 */
import { HttpErrorResponse } from '@angular/common/http';
import { DestroyRef, inject, Injectable } from '@angular/core';
import { catchError, map, Observable, of, tap } from 'rxjs';
import { HttpStatus } from '../../domain/constants/http-status.constants';
import { RETRY_AFTER_HEADER_NAME } from '../../domain/constants/request-header.constants';
import { ownerNotificationOutcomeKey, ownerNotificationTestErrorKey } from '../../domain/helpers/owner-notification-test-key.helper';
import { ownerNotificationSaveErrorKey } from '../../domain/helpers/owner-notification-save-error-key.helper';
import { retryAfterSecondsOf } from '../../domain/helpers/retry-after.helper';
import { OwnerNotificationSettings } from '../../domain/models/owner-notifications/owner-notification-settings.interface';
import { OwnerNotificationTestResult } from '../../domain/models/owner-notifications/owner-notification-test-result.interface';
import { UpdateOwnerNotificationSettingsRequest } from '../../domain/models/owner-notifications/update-owner-notification-settings-request.interface';
import { OwnerNotificationOutcome } from '../../domain/constants/owner-notifications.constants';
import { DataOwnerNotificationsService } from '../../infrastructure/api/data-owner-notifications.service';
import { statusOf } from '../shared/http-status.helper';
import { LoadedResource } from '../shared/loaded-resource';
import { WriteResult } from '../shared/write-result.interface';
import { OwnerNotificationOverviewService } from './owner-notification-overview.service';

@Injectable()
export class OwnerNotificationSettingsPageService {
  private readonly api = inject(DataOwnerNotificationsService);
  private readonly overview = inject(OwnerNotificationOverviewService);
  private readonly destroyRef = inject(DestroyRef);

  private readonly settingsResource = new LoadedResource<OwnerNotificationSettings | null>(() => this.api.settings(), null, this.destroyRef);

  readonly settings = this.settingsResource.value;
  readonly settingsLoading = this.settingsResource.loading;
  readonly settingsErrorKey = this.settingsResource.errorKey;

  load(): void {
    this.settingsResource.load();
  }

  refresh(): void {
    this.settingsResource.load();
    this.overview.reload();
  }

  save(request: UpdateOwnerNotificationSettingsRequest): Observable<WriteResult> {
    return this.api.updateSettings(request).pipe(
      tap(() => this.refresh()),
      map((): WriteResult => ({ errorKey: null, sessionEnded: false })),
      catchError((error: unknown) => of(this.refused(error))),
    );
  }

  removeRecipient(): Observable<WriteResult> {
    return this.api.removeRecipient().pipe(
      tap(() => this.refresh()),
      map((): WriteResult => ({ errorKey: null, sessionEnded: false })),
      catchError((error: unknown) => of(this.refused(error))),
    );
  }

  sendTest(): Observable<OwnerNotificationTestResult> {
    return this.api.sendTest().pipe(
      tap(() => this.refresh()),
      map(
        (answer): OwnerNotificationTestResult => ({
          textKey: ownerNotificationOutcomeKey(answer.outcome),
          seconds: null,
          delivered: answer.outcome === OwnerNotificationOutcome.DELIVERED,
          sessionEnded: false,
        }),
      ),
      catchError((error: unknown) => {
        const status = statusOf(error);
        const seconds = error instanceof HttpErrorResponse ? retryAfterSecondsOf(error.headers.get(RETRY_AFTER_HEADER_NAME)) : null;
        return of<OwnerNotificationTestResult>({
          textKey: ownerNotificationTestErrorKey(status, seconds),
          seconds,
          delivered: false,
          sessionEnded: status === HttpStatus.UNAUTHORIZED,
        });
      }),
    );
  }

  private refused(error: unknown): WriteResult {
    const status = statusOf(error);
    return {
      errorKey: ownerNotificationSaveErrorKey(status, error instanceof HttpErrorResponse ? error.error : null),
      sessionEnded: status === HttpStatus.UNAUTHORIZED,
    };
  }
}
