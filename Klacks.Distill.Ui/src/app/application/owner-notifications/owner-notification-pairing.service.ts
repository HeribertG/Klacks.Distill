// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The pairing of the owner's chat with the owner's own bot, step by step: start asks the API for the one-time link and the time it
 * stops working; while the pairing waits, the page asks the API every three seconds whether the owner's message has arrived (one
 * look at a time; the answer "busy" is no failure). The polling stops at "received" and "expired", after three failed looks in a
 * row, when the time ran out here, on cancel and with the page. A received message shows only its time and the last digits of the
 * chat; confirm sends no value, the server stores the chat it found itself. The link holds the one-time code: it is kept only while
 * the pairing waits, checked before it is offered, and never put into a text, title or toast. Provided by the card.
 * @param phase - idle (no pairing), waiting (for the owner's message), received (a message arrived) or expired
 * @param deepLink - The checked link that opens the bot; null unless the pairing waits
 * @param minutesLeft - Whole minutes the code still works, at least one while waiting
 * @param received - Time and last chat digits of the message that arrived; null before
 * @param errorKey - i18n key of the last refusal; null when there is none
 * @param busy - True while a start, a confirm or a cancel is open
 */
import { HttpErrorResponse } from '@angular/common/http';
import { computed, DestroyRef, inject, Injectable, signal } from '@angular/core';
import { catchError, finalize, map, Observable, of, Subscription, tap } from 'rxjs';
import { HttpStatus } from '../../domain/constants/http-status.constants';
import { OwnerNotificationErrorKeys } from '../../domain/constants/owner-notification-error-keys.constants';
import {
  BotPairingState,
  OWNER_NOTIFICATION_PAIRING_MAX_CONSECUTIVE_FAILURES,
  OWNER_NOTIFICATION_PAIRING_POLL_MS,
  OwnerNotificationErrorCode,
} from '../../domain/constants/owner-notifications.constants';
import { MILLISECONDS_PER_MINUTE } from '../../domain/constants/time.constants';
import { errorKeyFor } from '../../domain/helpers/error-key.helper';
import { ownerNotificationErrorCodeOf } from '../../domain/helpers/owner-notification-error-code.helper';
import { safeBotDeepLink } from '../../domain/helpers/safe-bot-deep-link.helper';
import { BotPairingStatus } from '../../domain/models/owner-notifications/bot-pairing-status.interface';
import { ReceivedPairingMessage } from '../../domain/models/owner-notifications/received-pairing-message.interface';
import { DataOwnerNotificationsService } from '../../infrastructure/api/data-owner-notifications.service';
import { CLOCK } from '../polling/clock.token';
import { WAIT } from '../polling/wait.token';
import { statusOf } from '../shared/http-status.helper';
import { WriteResult } from '../shared/write-result.interface';
import { OwnerNotificationSettingsPageService } from './owner-notification-settings-page.service';
import { PairingPhase } from './pairing-phase.type';

@Injectable()
export class OwnerNotificationPairingService {
  private readonly api = inject(DataOwnerNotificationsService);
  private readonly settings = inject(OwnerNotificationSettingsPageService);
  private readonly wait = inject(WAIT);
  private readonly clock = inject(CLOCK);
  private readonly destroyRef = inject(DestroyRef);

  private pendingWait: Subscription = Subscription.EMPTY;
  private pendingCheck: Subscription = Subscription.EMPTY;
  private expiresMs = 0;
  private failures = 0;

  private readonly phaseState = signal<PairingPhase>('idle');
  private readonly linkState = signal<string | null>(null);
  private readonly minutesState = signal(0);
  private readonly receivedState = signal<ReceivedPairingMessage | null>(null);
  private readonly errorState = signal<string | null>(null);
  private readonly busyState = signal(false);

  readonly phase = this.phaseState.asReadonly();
  readonly deepLink = computed(() => (this.phaseState() === 'waiting' ? this.linkState() : null));
  readonly minutesLeft = this.minutesState.asReadonly();
  readonly received = this.receivedState.asReadonly();
  readonly errorKey = this.errorState.asReadonly();
  readonly busy = this.busyState.asReadonly();

  constructor() {
    this.destroyRef.onDestroy(() => this.stopPolling());
  }

  start(): void {
    if (this.busyState()) return;
    this.stopPolling();
    this.reset();
    this.busyState.set(true);
    this.api
      .startPairing()
      .pipe(finalize(() => this.busyState.set(false)))
      .subscribe({
        next: (start) => this.onStarted(safeBotDeepLink(start.deepLink), Date.parse(start.expiresUtc)),
        error: (error: unknown) => this.onStartFailed(error),
      });
  }

  cancel(): void {
    if (this.busyState()) return;
    this.stopPolling();
    this.reset();
    this.busyState.set(true);
    this.api
      .cancelPairing()
      .pipe(finalize(() => this.busyState.set(false)))
      .subscribe({ error: (error: unknown) => this.onFailed(statusOf(error)) });
  }

  confirm(): Observable<WriteResult> {
    this.busyState.set(true);
    return this.api.confirmPairing().pipe(
      tap(() => {
        this.stopPolling();
        this.reset();
        this.settings.refresh();
      }),
      map((): WriteResult => ({ errorKey: null, sessionEnded: false })),
      catchError((error: unknown) => {
        const status = statusOf(error);
        const code = ownerNotificationErrorCodeOf(error instanceof HttpErrorResponse ? error.error : null);
        if (status === HttpStatus.CONFLICT && code === OwnerNotificationErrorCode.NOTHING_RECEIVED) {
          this.stopPolling();
          this.reset();
        }
        return of<WriteResult>({
          errorKey: status === HttpStatus.CONFLICT ? OwnerNotificationErrorKeys.NOTHING_RECEIVED : errorKeyFor(status, {}),
          sessionEnded: status === HttpStatus.UNAUTHORIZED,
        });
      }),
      finalize(() => this.busyState.set(false)),
    );
  }

  private onStarted(link: string | null, expiresMs: number): void {
    if (link === null || Number.isNaN(expiresMs)) {
      this.errorState.set(OwnerNotificationErrorKeys.PAIRING_FAILED);
      this.api.cancelPairing().subscribe({ error: () => undefined });
      return;
    }
    this.linkState.set(link);
    this.expiresMs = expiresMs;
    this.phaseState.set('waiting');
    this.updateMinutes();
    this.scheduleCheck();
  }

  private onStartFailed(error: unknown): void {
    const status = statusOf(error);
    const code = ownerNotificationErrorCodeOf(error instanceof HttpErrorResponse ? error.error : null);
    if (status === HttpStatus.CONFLICT && code === OwnerNotificationErrorCode.NO_BOT) {
      this.errorState.set(OwnerNotificationErrorKeys.NO_BOT);
      return;
    }
    this.onFailed(status);
  }

  private onFailed(status: number): void {
    if (status !== HttpStatus.UNAUTHORIZED) this.errorState.set(errorKeyFor(status, {}));
  }

  private scheduleCheck(): void {
    this.pendingWait.unsubscribe();
    this.pendingWait = this.wait(OWNER_NOTIFICATION_PAIRING_POLL_MS).subscribe(() => this.check());
  }

  private check(): void {
    if (this.clock() >= this.expiresMs) {
      this.expire();
      return;
    }
    this.pendingCheck.unsubscribe();
    this.pendingCheck = this.api.checkPairing().subscribe({
      next: (status) => this.onChecked(status),
      error: (error: unknown) => this.onCheckFailed(error),
    });
  }

  private onChecked(status: BotPairingStatus): void {
    this.failures = 0;
    if (status.state === BotPairingState.RECEIVED) {
      this.stopPolling();
      this.receivedState.set({ receivedUtc: status.receivedUtc, chatIdEnding: status.chatIdEnding });
      this.phaseState.set('received');
      return;
    }
    if (status.state === BotPairingState.WAITING) {
      this.updateMinutes();
      this.scheduleCheck();
      return;
    }
    this.expire();
  }

  private onCheckFailed(error: unknown): void {
    const status = statusOf(error);
    if (status === HttpStatus.UNAUTHORIZED) {
      this.stopPolling();
      return;
    }
    const code = ownerNotificationErrorCodeOf(error instanceof HttpErrorResponse ? error.error : null);
    if (status === HttpStatus.CONFLICT && code === OwnerNotificationErrorCode.PAIRING_BUSY) {
      this.scheduleCheck();
      return;
    }
    this.failures += 1;
    if (this.failures >= OWNER_NOTIFICATION_PAIRING_MAX_CONSECUTIVE_FAILURES) {
      this.stopPolling();
      this.reset();
      this.errorState.set(OwnerNotificationErrorKeys.PAIRING_FAILED);
      return;
    }
    this.scheduleCheck();
  }

  private expire(): void {
    this.stopPolling();
    this.linkState.set(null);
    this.phaseState.set('expired');
  }

  private updateMinutes(): void {
    this.minutesState.set(Math.max(1, Math.ceil((this.expiresMs - this.clock()) / MILLISECONDS_PER_MINUTE)));
  }

  private stopPolling(): void {
    this.pendingWait.unsubscribe();
    this.pendingCheck.unsubscribe();
  }

  private reset(): void {
    this.failures = 0;
    this.linkState.set(null);
    this.receivedState.set(null);
    this.errorState.set(null);
    this.minutesState.set(0);
    this.phaseState.set('idle');
  }
}
