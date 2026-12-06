// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * "Cancel announced changes" on the sign-in page (security review 2026-12-06): the way back for an owner whose password way is locked or
 * who has no passkey at hand. A link opens one field for a current code of the authenticator app; the code cancels every change a
 * session signed in with a recovery code announced, removes the passkeys still in their wait and signs out those sessions. It opens no
 * session. The field is emptied when the request is sent; every answer is shown by its status code only (done, wrong or used code,
 * no authenticator, locked with the wait time).
 * @param open - The field is shown
 * @param code - The code typed into the field
 * @param busy - The cancel is being sent
 * @param messageKey - i18n key of the last answer; null before the first one
 * @param done - True when the last answer was a success
 */
import { ChangeDetectionStrategy, Component, DestroyRef, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { TranslateModule } from '@ngx-translate/core';
import { finalize } from 'rxjs';
import { PendingChangesService } from '../../../../application/session/pending-changes.service';
import {
  CANCEL_WITH_CODE_ERROR_KEYS,
  CODE_MISSING_KEY,
  LOCKED_WITH_WAIT_KEY,
} from '../../../../application/session/session-error-keys.constants';
import { statusOf } from '../../../../application/shared/http-status.helper';
import { lockedWaitMinutes } from '../../../../application/shared/lock-wait.helper';
import { errorKeyFor } from '../../../../domain/helpers/error-key.helper';
import { CodeInputComponent } from '../../../shared/code-input/code-input.component';

const DONE_KEY = 'login.cancel-pending.done';

@Component({
  selector: 'app-pending-changes-cancel',
  imports: [TranslateModule, CodeInputComponent],
  templateUrl: './pending-changes-cancel.component.html',
  styleUrl: './pending-changes-cancel.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class PendingChangesCancelComponent {
  private readonly service = inject(PendingChangesService);
  private readonly destroyRef = inject(DestroyRef);

  protected readonly open = signal(false);
  protected readonly code = signal('');
  protected readonly busy = signal(false);
  protected readonly messageKey = signal<string | null>(null);
  protected readonly messageParams = signal<Record<string, number>>({});
  protected readonly done = signal(false);

  protected toggle(): void {
    this.open.update((open) => !open);
    this.code.set('');
    this.messageKey.set(null);
  }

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
