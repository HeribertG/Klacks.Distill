// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Dialog to change the owner password: the current password once, the new one twice (length rule from the API; a password
 * of only spaces is refused with its own message, a current one of only spaces counts as empty, as for the API). The
 * entries are checked first; then all three fields are emptied and the change is sent. On success a short toast says
 * so and the dialog closes (the API renews this browser's session and ends every other one). The fields are also
 * emptied on cancel and when the dialog is destroyed, which is what Esc and a click on the backdrop do. While the change
 * runs, the dialog cannot be closed or sent again (cancel is off and the opener refuses a dismiss). A 401 is handled by
 * the session interceptor, which closes the dialog and opens the sign-in page. Open it with openGuardedDialog.
 */
import { ChangeDetectionStrategy, Component, computed, DestroyRef, inject, signal, viewChild } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { NgbActiveModal } from '@ng-bootstrap/ng-bootstrap';
import { TranslateModule, TranslateService } from '@ngx-translate/core';
import { finalize } from 'rxjs';
import {
  CHANGE_PASSWORD_ERROR_KEYS,
  EMPTY_PASSWORD_KEY,
  LOCKED_WITH_WAIT_KEY,
  PASSWORD_BLANK_KEY,
  PASSWORD_MISMATCH_KEY,
  PASSWORD_RULES_KEY,
} from '../../../../application/session/session-error-keys.constants';
import { SessionService } from '../../../../application/session/session.service';
import { HttpStatus } from '../../../../domain/constants/http-status.constants';
import { SECONDS_PER_MINUTE } from '../../../../domain/constants/time.constants';
import { errorKeyFor } from '../../../../domain/helpers/error-key.helper';
import { statusOf } from '../../../../application/shared/http-status.helper';
import { retryAfterSeconds } from '../../../../application/shared/retry-after.helper';
import { PasswordInputComponent } from '../../../shared/password-input/password-input.component';
import { UsernameHintComponent } from '../../../shared/username-hint/username-hint.component';
import { ToastService } from '../../../toast/toast.service';
import { RecoveryWayHandledError } from '../../../shared/recovery-way/recovery-way-handled.error';

const SAVED_KEY = 'change-password.saved';
const MIN_WAIT_MINUTES = 1;

@Component({
  selector: 'app-change-password-dialog',
  imports: [TranslateModule, PasswordInputComponent, UsernameHintComponent],
  templateUrl: './change-password-dialog.component.html',
  styleUrl: './change-password-dialog.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ChangePasswordDialogComponent {
  private readonly session = inject(SessionService);
  private readonly toast = inject(ToastService);
  private readonly translate = inject(TranslateService);
  private readonly firstField = viewChild.required<PasswordInputComponent>('firstField');

  readonly activeModal = inject(NgbActiveModal);
  readonly minLength = this.session.passwordMinLength;
  readonly maxLength = this.session.passwordMaxLength;
  readonly current = signal('');
  readonly next = signal('');
  readonly repeat = signal('');
  readonly busy = signal(false);
  readonly errorKey = signal<string | null>(null);
  readonly errorParams = signal<Record<string, number>>({});
  readonly ruleParams = computed(() => ({ min: this.minLength(), max: this.maxLength() }));
  private readonly destroyRef = inject(DestroyRef);

  constructor() {
    this.destroyRef.onDestroy(() => this.clearFields());
  }

  submit(event: Event): void {
    event.preventDefault();
    if (this.busy()) return;
    const clientKey = this.clientCheck();
    if (clientKey !== null) {
      this.showKey(clientKey, this.ruleParams());
      return;
    }
    const request = { currentPassword: this.current(), newPassword: this.next() };
    this.clearFields();
    this.busy.set(true);
    this.errorKey.set(null);
    this.session
      .changePassword(request)
      .pipe(
        takeUntilDestroyed(this.destroyRef),
        finalize(() => this.busy.set(false)),
      )
      .subscribe({
        next: () => {
          this.busy.set(false);
          this.finish();
        },
        error: (error: unknown) => this.showFailure(error),
      });
  }

  cancel(): void {
    this.clearFields();
    this.activeModal.dismiss();
  }

  /** Runs after busy is false again, because closing the dialog asks the opener, which refuses while busy() is true. */
  private finish(): void {
    this.toast.showSuccess(this.translate.instant(SAVED_KEY));
    this.activeModal.close(true);
  }

  private clearFields(): void {
    this.current.set('');
    this.next.set('');
    this.repeat.set('');
  }

  private clientCheck(): string | null {
    if (this.current().trim() === '') return EMPTY_PASSWORD_KEY;
    if (this.next().length > 0 && this.next().trim() === '') return PASSWORD_BLANK_KEY;
    const length = this.next().length;
    if (length < this.minLength() || length > this.maxLength()) return PASSWORD_RULES_KEY;
    if (this.next() !== this.repeat()) return PASSWORD_MISMATCH_KEY;
    return null;
  }

  private showFailure(error: unknown): void {
    if (error instanceof RecoveryWayHandledError) {
      this.busy.set(false);
      this.activeModal.dismiss();
      return;
    }
    const status = statusOf(error);
    const seconds = status === HttpStatus.TOO_MANY_REQUESTS ? retryAfterSeconds(error) : null;
    if (seconds !== null) {
      this.showKey(LOCKED_WITH_WAIT_KEY, { minutes: Math.max(MIN_WAIT_MINUTES, Math.ceil(seconds / SECONDS_PER_MINUTE)) });
      return;
    }
    this.showKey(errorKeyFor(status, CHANGE_PASSWORD_ERROR_KEYS), this.ruleParams());
  }

  private showKey(key: string, params: Record<string, number>): void {
    this.errorParams.set(params);
    this.errorKey.set(key);
    this.firstField().focus();
  }
}
