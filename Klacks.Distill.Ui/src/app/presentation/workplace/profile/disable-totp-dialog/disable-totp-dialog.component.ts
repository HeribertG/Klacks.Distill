// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Dialog to remove the authenticator app (local mode only): asks for one current code of the app; a stale sign-in is confirmed first by
 * the step-up dialog, which uses the code's time step, so the dialog then asks for the next code. On success the recovery codes are
 * deleted too, every other session ends, and the dialog closes with true. A wrong
 * code is 422, a lock 429 with the wait. Open it with openGuardedDialog.
 */
import { ChangeDetectionStrategy, Component, DestroyRef, inject, signal, viewChild } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { NgbActiveModal } from '@ng-bootstrap/ng-bootstrap';
import { TranslateModule } from '@ngx-translate/core';
import { finalize } from 'rxjs';
import { SecondFactorService } from '../../../../application/session/second-factor.service';
import { CODE_MISSING_KEY } from '../../../../application/session/session-error-keys.constants';
import { CodeInputComponent } from '../../../shared/code-input/code-input.component';
import { totpCodeErrorKey } from '../../../shared/step-up-dialog/totp-code-error.helper';
import { RecoveryWayHandledError } from '../../../shared/recovery-way/recovery-way-handled.error';

@Component({
  selector: 'app-disable-totp-dialog',
  imports: [TranslateModule, CodeInputComponent],
  templateUrl: './disable-totp-dialog.component.html',
  styleUrl: './disable-totp-dialog.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class DisableTotpDialogComponent {
  private readonly secondFactor = inject(SecondFactorService);
  private readonly destroyRef = inject(DestroyRef);
  private readonly codeField = viewChild.required(CodeInputComponent);

  readonly activeModal = inject(NgbActiveModal);
  readonly code = signal('');
  readonly busy = signal(false);
  readonly errorKey = signal<string | null>(null);
  readonly errorParams = signal<Readonly<Record<string, number>>>({});

  submit(event: Event): void {
    event.preventDefault();
    if (this.busy()) return;
    const code = this.code().trim();
    this.code.set('');
    if (code === '') {
      this.showKey(CODE_MISSING_KEY);
      return;
    }
    this.busy.set(true);
    this.errorKey.set(null);
    this.secondFactor
      .disable(code)
      .pipe(
        takeUntilDestroyed(this.destroyRef),
        finalize(() => this.busy.set(false)),
      )
      .subscribe({
        next: () => {
          this.busy.set(false);
          this.activeModal.close(true);
        },
        error: (error: unknown) => {
          if (error instanceof RecoveryWayHandledError) {
            this.busy.set(false);
            this.activeModal.dismiss();
            return;
          }
          const message = totpCodeErrorKey(error);
          this.showKey(message.key, message.params);
        },
      });
  }

  cancel(): void {
    this.code.set('');
    this.activeModal.dismiss();
  }

  private showKey(key: string, params: Readonly<Record<string, number>> = {}): void {
    this.errorParams.set(params);
    this.errorKey.set(key);
    this.codeField().focus();
  }
}
