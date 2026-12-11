// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Page "Cancel announced changes" (/cancel-changes), open without a session. It is not offered on the sign-in page (owner decision
 * 2026-12-11: the owner cannot know when to press it there); the security alerts of an announced change and its reminders link to it.
 * It stays because it is the only way back for an owner with the authenticator app but without a passkey while a stranger keeps the
 * password way locked: a current code of the app cancels every change a session signed in with a recovery code announced, removes the
 * passkeys still in their wait and signs out those sessions. It opens no session. The field is emptied when the request is sent; every
 * answer is shown by its status code only (done, wrong or used code, no authenticator, locked with the wait time).
 * @param code - The code typed into the field
 * @param busy - The cancel is being sent
 * @param messageKey - i18n key of the last answer; null before the first one
 * @param done - True when the last answer was a success
 */
import { ChangeDetectionStrategy, Component, DestroyRef, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { RouterLink } from '@angular/router';
import { TranslateModule } from '@ngx-translate/core';
import { finalize } from 'rxjs';
import { PendingChangesService } from '../../../application/session/pending-changes.service';
import {
  CANCEL_WITH_CODE_ERROR_KEYS,
  CODE_MISSING_KEY,
  LOCKED_WITH_WAIT_KEY,
} from '../../../application/session/session-error-keys.constants';
import { statusOf } from '../../../application/shared/http-status.helper';
import { lockedWaitMinutes } from '../../../application/shared/lock-wait.helper';
import { LOGIN_URL } from '../../../domain/constants/app-paths.constants';
import { errorKeyFor } from '../../../domain/helpers/error-key.helper';
import { CodeInputComponent } from '../../shared/code-input/code-input.component';

const DONE_KEY = 'login.cancel-pending.done';

@Component({
  selector: 'app-cancel-changes',
  imports: [TranslateModule, RouterLink, CodeInputComponent],
  templateUrl: './cancel-changes.component.html',
  styleUrl: './cancel-changes.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class CancelChangesComponent {
  private readonly service = inject(PendingChangesService);
  private readonly destroyRef = inject(DestroyRef);

  protected readonly loginPath = LOGIN_URL;
  protected readonly code = signal('');
  protected readonly busy = signal(false);
  protected readonly messageKey = signal<string | null>(null);
  protected readonly messageParams = signal<Record<string, number>>({});
  protected readonly done = signal(false);

  protected submit(event: Event): void {
    event.preventDefault();
    if (this.busy()) return;
    const code = this.code().trim();
    this.code.set('');
    if (code === '') {
      this.show(CODE_MISSING_KEY, false);
      return;
    }
    this.busy.set(true);
    this.messageKey.set(null);
    this.service
      .cancelWithCode(code)
      .pipe(
        finalize(() => this.busy.set(false)),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe({
        next: () => this.show(DONE_KEY, true),
        error: (error: unknown) => {
          const minutes = lockedWaitMinutes(error);
          if (minutes !== null) {
            this.show(LOCKED_WITH_WAIT_KEY, false, { minutes });
            return;
          }
          this.show(errorKeyFor(statusOf(error), CANCEL_WITH_CODE_ERROR_KEYS), false);
        },
      });
  }

  private show(key: string, done: boolean, params: Record<string, number> = {}): void {
    this.done.set(done);
    this.messageParams.set(params);
    this.messageKey.set(key);
  }
}
