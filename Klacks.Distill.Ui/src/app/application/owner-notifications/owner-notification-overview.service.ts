// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The open situations for the bell in the header. start (called once by the shell) reads them at once and then every minute while the
 * page is visible: when the page is hidden at the time of a read, the read waits and happens as soon as the page shows again
 * (the browser event visibilitychange), so a hidden tab never polls. reload reads at once (after a save of the notification settings
 * or a pairing); a newer read replaces an older one. A failed read keeps the last good overview and the polling goes on; a 401 ends it
 * (the sign-in page takes over; the next start, after a new sign-in, begins again). stop (the shell calls it when it ends, for
 * example at the sign-out) ends the polling, drops the overview and ignores an answer still on its way, so the next start begins
 * clean. Read-only signals only.
 * @param overview - The overview of the last good read; null before the first answer
 */
import { DestroyRef, DOCUMENT, inject, Injectable, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { Subject, Subscription, switchMap } from 'rxjs';
import { DOCUMENT_VISIBLE, VISIBILITY_CHANGE_EVENT } from '../../domain/constants/document-visibility.constants';
import { HttpStatus } from '../../domain/constants/http-status.constants';
import { OWNER_NOTIFICATIONS_POLL_INTERVAL_MS } from '../../domain/constants/owner-notifications.constants';
import { OwnerNotificationOverview } from '../../domain/models/owner-notifications/owner-notification-overview.interface';
import { DataOwnerNotificationsService } from '../../infrastructure/api/data-owner-notifications.service';
import { WAIT } from '../polling/wait.token';
import { LoadAnswer } from '../shared/load-answer.type';
import { toLoadAnswer } from '../shared/load-answer.helper';

@Injectable({ providedIn: 'root' })
export class OwnerNotificationOverviewService {
  private readonly api = inject(DataOwnerNotificationsService);
  private readonly wait = inject(WAIT);
  private readonly document = inject(DOCUMENT);
  private readonly destroyRef = inject(DestroyRef);

  private readonly reads = new Subject<void>();
  private pendingWait: Subscription = Subscription.EMPTY;
  private started = false;
  private sessionEnded = false;
  private paused = false;
  private readonly overviewState = signal<OwnerNotificationOverview | null>(null);

  readonly overview = this.overviewState.asReadonly();

  constructor() {
    this.reads
      .pipe(
        switchMap(() => toLoadAnswer(this.api.open())),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe((answer) => this.accept(answer));
    const onVisibility = (): void => {
      if (this.paused && this.isVisible()) this.reload();
    };
    this.document.addEventListener(VISIBILITY_CHANGE_EVENT, onVisibility);
    this.destroyRef.onDestroy(() => {
      this.document.removeEventListener(VISIBILITY_CHANGE_EVENT, onVisibility);
      this.pendingWait.unsubscribe();
    });
  }

  start(): void {
    if (this.started && !this.sessionEnded) return;
    this.started = true;
    this.sessionEnded = false;
    this.reload();
  }

  stop(): void {
    this.started = false;
    this.sessionEnded = false;
    this.paused = false;
    this.pendingWait.unsubscribe();
    this.overviewState.set(null);
  }

  reload(): void {
    if (!this.started || this.sessionEnded) return;
    this.paused = false;
    this.pendingWait.unsubscribe();
    this.reads.next();
  }

  private accept(answer: LoadAnswer<OwnerNotificationOverview>): void {
    if (!this.started) return;
    if (answer.ok) {
      this.overviewState.set(answer.value);
    } else if (answer.status === HttpStatus.UNAUTHORIZED) {
      this.sessionEnded = true;
      return;
    }
    this.pendingWait = this.wait(OWNER_NOTIFICATIONS_POLL_INTERVAL_MS).subscribe(() => this.tick());
  }

  private tick(): void {
    if (this.isVisible()) {
      this.reload();
    } else {
      this.paused = true;
    }
  }

  private isVisible(): boolean {
    return this.document.visibilityState === DOCUMENT_VISIBLE;
  }
}
