// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The banner at the top of every signed-in page while a session signed in with a recovery code announced a change of the way in (F47,
 * owner decision 2026-12-11). It lists each change with what it is, when it was announced and from when it may be done. A session that
 * is not restricted gets "That was not me, cancel all": the cancel of the API (fresh sign-in required, the step-up dialog asks for it),
 * which cancels every announcement, removes the passkeys still in their wait, signs out the restricted sessions and raises a security
 * alert. A restricted session sees the list and that only a sign-in with the owner's passkey or app cancels it. The list is read when the
 * banner starts and again whenever the bell reads its overview (once a minute while the page is visible), so a session that was open
 * before the announcement sees it too; the state is dropped when the frame ends (sign-out).
 * @param busy - The cancel is being sent
 * @param cancelFailed - True when the last cancel failed
 */
import { ChangeDetectionStrategy, Component, computed, DestroyRef, effect, inject, OnDestroy, signal, untracked } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { TranslateModule, TranslateService } from '@ngx-translate/core';
import { finalize } from 'rxjs';
import { OwnerNotificationOverviewService } from '../../../application/owner-notifications/owner-notification-overview.service';
import { LanguageService } from '../../../application/preferences/language.service';
import { PendingChangesStateService } from '../../../application/session/pending-changes-state.service';
import { RecoveryWayHandledError } from '../../../domain/errors/recovery-way-handled.error';
import { formatTimestamp } from '../../../domain/helpers/date-format.helper';
import { pendingChangeDetailKey, pendingChangeKindKey } from '../../../domain/helpers/pending-change-keys.helper';
import { PendingSecurityChange } from '../../../domain/models/session/pending-security-change.interface';
import { ExplainButtonComponent } from '../../shared/explain-button/explain-button.component';
import { ToastService } from '../../toast/toast.service';

const CANCELLED_KEY = 'profile.pending-changes.cancelled';

@Component({
  selector: 'app-announced-changes-banner',
  imports: [TranslateModule, ExplainButtonComponent],
  templateUrl: './announced-changes-banner.component.html',
  styleUrl: './security-banner.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class AnnouncedChangesBannerComponent implements OnDestroy {
  private readonly pending = inject(PendingChangesStateService);
  private readonly overview = inject(OwnerNotificationOverviewService).overview;
  private readonly toast = inject(ToastService);
  private readonly translate = inject(TranslateService);
  private readonly destroyRef = inject(DestroyRef);
  private readonly language = inject(LanguageService).language;

  protected readonly changes = this.pending.changes;
  protected readonly restricted = this.pending.restricted;
  protected readonly shown = computed(() => this.changes().length > 0);
  protected readonly busy = signal(false);
  protected readonly cancelFailed = signal(false);

  constructor() {
    effect(() => {
      this.overview();
      untracked(() => this.pending.reload());
    });
  }

  ngOnDestroy(): void {
    this.pending.clear();
  }

  protected kindKey(change: PendingSecurityChange): string {
    return pendingChangeKindKey(change);
  }

  protected detailKey(change: PendingSecurityChange): string {
    return pendingChangeDetailKey(change);
  }

  protected time(value: string): string {
    return formatTimestamp(value, this.language());
  }

  protected cancelAll(): void {
    if (this.busy()) return;
    this.busy.set(true);
    this.cancelFailed.set(false);
    this.pending
      .cancelAll()
      .pipe(
        finalize(() => this.busy.set(false)),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe({
        next: () => this.toast.showSuccess(this.translate.instant(CANCELLED_KEY)),
        error: (error: unknown) => {
          if (!(error instanceof RecoveryWayHandledError)) this.cancelFailed.set(true);
        },
      });
  }
}
