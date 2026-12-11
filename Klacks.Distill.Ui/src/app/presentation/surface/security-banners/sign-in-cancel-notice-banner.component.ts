// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The notice at the top of every page after a sign-in that cancelled changes on the recovery way (F47, owner decision 2026-12-11): a
 * sign-in with a passkey out of its wait or with the password and an app code cancels every announcement, removes the waiting passkeys and
 * signs out the sessions signed in with a recovery code; this banner names each of them with the time it was announced (or signed in),
 * says that someone knows the password if it was not the owner, and links to the profile page (change the password, check the sign-ins).
 * It stays on every page until the owner confirms it with its button; the confirmation is kept on the server for this session only, so it
 * neither comes back on the next page nor shows in another session. It reads the shared state of the announced changes (the banner of the
 * announced changes reads it).
 * @param busy - The confirmation is being sent
 * @param failed - True when the last confirmation failed
 */
import { ChangeDetectionStrategy, Component, computed, DestroyRef, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { RouterLink } from '@angular/router';
import { TranslateModule } from '@ngx-translate/core';
import { finalize } from 'rxjs';
import { LanguageService } from '../../../application/preferences/language.service';
import { PendingChangesStateService } from '../../../application/session/pending-changes-state.service';
import { AppPaths } from '../../../domain/constants/app-paths.constants';
import { formatTimestamp } from '../../../domain/helpers/date-format.helper';
import { cancelNoticeKindKey, cancelNoticeTimeKey } from '../../../domain/helpers/pending-change-keys.helper';
import { SignInCancelNotice } from '../../../domain/models/session/sign-in-cancel-notice.interface';

@Component({
  selector: 'app-sign-in-cancel-notice-banner',
  imports: [TranslateModule, RouterLink],
  templateUrl: './sign-in-cancel-notice-banner.component.html',
  styleUrl: './security-banner.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class SignInCancelNoticeBannerComponent {
  private readonly pending = inject(PendingChangesStateService);
  private readonly destroyRef = inject(DestroyRef);
  private readonly language = inject(LanguageService).language;

  protected readonly notices = this.pending.cancelledAtSignIn;
  protected readonly shown = computed(() => this.notices().length > 0);
  protected readonly profilePath = `/${AppPaths.PROFILE}`;
  protected readonly busy = signal(false);
  protected readonly failed = signal(false);

  protected kindKey(notice: SignInCancelNotice): string {
    return cancelNoticeKindKey(notice);
  }

  protected timeKey(notice: SignInCancelNotice): string {
    return cancelNoticeTimeKey(notice);
  }

  protected time(value: string): string {
    return formatTimestamp(value, this.language());
  }

  protected acknowledge(): void {
    if (this.busy()) return;
    this.busy.set(true);
    this.failed.set(false);
    this.pending
      .acknowledgeNotice()
      .pipe(
        finalize(() => this.busy.set(false)),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe({ error: () => this.failed.set(true) });
  }
}
