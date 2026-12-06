// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Dialog for new recovery codes: says that every earlier code stops working, makes the new ones after a click (a stale sign-in is
 * confirmed first by the step-up dialog) and shows them once; it closes with true after the owner confirmed keeping them. When the
 * opener says so (currentCodeNeeded, from replaceNeedsCurrentCode of the status) it asks for a current code of the authenticator app
 * and sends it along. The codes live only in this dialog. Open it with openGuardedDialog and canLeaveRecoveryCodes.
 */
import { ChangeDetectionStrategy, Component, DestroyRef, inject, signal, viewChild } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { NgbActiveModal } from '@ng-bootstrap/ng-bootstrap';
import { TranslateModule } from '@ngx-translate/core';
import { finalize } from 'rxjs';
import { SecondFactorService } from '../../../../application/session/second-factor.service';
import { CODE_MISSING_KEY } from '../../../../application/session/session-error-keys.constants';
import { CodeInputComponent } from '../../../shared/code-input/code-input.component';
import { RecoveryCodesListComponent } from '../../../shared/recovery-codes-list/recovery-codes-list.component';
import { totpCodeErrorKey } from '../../../shared/step-up-dialog/totp-code-error.helper';
import { RecoveryWayHandledError } from '../../../shared/recovery-way/recovery-way-handled.error';

@Component({
  selector: 'app-recovery-codes-dialog',
  imports: [TranslateModule, CodeInputComponent, RecoveryCodesListComponent],
  templateUrl: './recovery-codes-dialog.component.html',
  styleUrl: './recovery-codes-dialog.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class RecoveryCodesDialogComponent {
  private readonly secondFactor = inject(SecondFactorService);
  private readonly destroyRef = inject(DestroyRef);
  private readonly codeField = viewChild(CodeInputComponent);

  readonly activeModal = inject(NgbActiveModal);
  readonly currentCodeNeeded = signal(false);
  readonly code = signal('');
  readonly codes = signal<readonly string[]>([]);
  readonly codesSaved = signal(false);
  readonly busy = signal(false);
  readonly errorKey = signal<string | null>(null);
  readonly errorParams = signal<Readonly<Record<string, number>>>({});

  constructor() {
    this.destroyRef.onDestroy(() => {
      this.codes.set([]);
      this.code.set('');
    });
  }

  renew(event: Event): void {
    event.preventDefault();
    if (this.busy() || this.codes().length > 0) return;
    const code = this.code().trim();
    this.code.set('');
    if (this.currentCodeNeeded() && code === '') {
      this.showKey(CODE_MISSING_KEY);
      return;
    }
    this.busy.set(true);
    this.errorKey.set(null);
    this.secondFactor
      .renewRecoveryCodes(this.currentCodeNeeded() ? code : undefined)
      .pipe(
        takeUntilDestroyed(this.destroyRef),
        finalize(() => this.busy.set(false)),
      )
      .subscribe({
        next: (codes) => this.codes.set(codes),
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

  finish(): void {
    if (!this.codesSaved()) return;
    this.activeModal.close(true);
  }

  cancel(): void {
    this.activeModal.dismiss();
  }

  private showKey(key: string, params: Readonly<Record<string, number>> = {}): void {
    this.errorParams.set(params);
    this.errorKey.set(key);
    queueMicrotask(() => this.codeField()?.focus());
  }
}

/** The dialog may close unless its request runs, and once the codes are shown only after the owner confirmed keeping them. */
export const canLeaveRecoveryCodes = (dialog: RecoveryCodesDialogComponent): boolean =>
  !dialog.busy() && (dialog.codes().length === 0 || dialog.codesSaved());