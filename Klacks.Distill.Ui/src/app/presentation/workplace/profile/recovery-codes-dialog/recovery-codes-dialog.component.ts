// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Dialog for new recovery codes: says that every earlier code stops working, makes the new ones after a click (a stale sign-in is
 * confirmed first by the step-up dialog) and shows them once; it closes with true after the owner confirmed keeping them. The codes
 * live only in this dialog. Open it with openGuardedDialog and canLeaveRecoveryCodes.
 */
import { ChangeDetectionStrategy, Component, DestroyRef, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { NgbActiveModal } from '@ng-bootstrap/ng-bootstrap';
import { TranslateModule } from '@ngx-translate/core';
import { finalize } from 'rxjs';
import { SecondFactorService } from '../../../../application/session/second-factor.service';
import { SECOND_FACTOR_LOAD_ERROR_KEY } from '../../../../application/session/session-error-keys.constants';
import { RecoveryCodesListComponent } from '../../../shared/recovery-codes-list/recovery-codes-list.component';

@Component({
  selector: 'app-recovery-codes-dialog',
  imports: [TranslateModule, RecoveryCodesListComponent],
  templateUrl: './recovery-codes-dialog.component.html',
  styleUrl: './recovery-codes-dialog.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class RecoveryCodesDialogComponent {
  private readonly secondFactor = inject(SecondFactorService);
  private readonly destroyRef = inject(DestroyRef);

  readonly activeModal = inject(NgbActiveModal);
  readonly codes = signal<readonly string[]>([]);
  readonly codesSaved = signal(false);
  readonly busy = signal(false);
  readonly errorKey = signal<string | null>(null);

  constructor() {
    this.destroyRef.onDestroy(() => this.codes.set([]));
  }

  renew(): void {
    if (this.busy()) return;
    this.busy.set(true);
    this.errorKey.set(null);
    this.secondFactor
      .renewRecoveryCodes()
      .pipe(
        takeUntilDestroyed(this.destroyRef),
        finalize(() => this.busy.set(false)),
      )
      .subscribe({
        next: (codes) => this.codes.set(codes),
        error: () => this.errorKey.set(SECOND_FACTOR_LOAD_ERROR_KEY),
      });
  }

  finish(): void {
    if (!this.codesSaved()) return;
    this.activeModal.close(true);
  }

  cancel(): void {
    this.activeModal.dismiss();
  }
}

/** The dialog may close unless its request runs, and once the codes are shown only after the owner confirmed keeping them. */
export const canLeaveRecoveryCodes = (dialog: RecoveryCodesDialogComponent): boolean =>
  !dialog.busy() && (dialog.codes().length === 0 || dialog.codesSaved());