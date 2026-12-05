// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Dialog to connect an authenticator app (or replace the connected one): asks the API for a new key when it opens (a stale sign-in
 * is confirmed first by the step-up dialog). To replace a connected app the API first wants a current code of it (400; not after a
 * sign-in with a recovery code), which the dialog asks for. It shows the key as a QR code and as text to type by hand, and connects it
 * only with one current code of the new app. Then it shows the new recovery codes once; the dialog closes with true after the owner
 * confirmed keeping them. The API ends every other signed-in session at that moment. A waiting key that expired (10 minutes, or 5 wrong codes) can be renewed
 * with "Start again". The key and the codes live only in this dialog. Open it with openGuardedDialog and canLeaveTotpEnrolment.
 */
import { ChangeDetectionStrategy, Component, computed, DestroyRef, inject, OnInit, signal, viewChild } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { NgbActiveModal } from '@ng-bootstrap/ng-bootstrap';
import { TranslateModule } from '@ngx-translate/core';
import { finalize } from 'rxjs';
import { SecondFactorService } from '../../../../application/session/second-factor.service';
import {
  CODE_MISSING_KEY,
  LOCKED_WITH_WAIT_KEY,
  NEXT_CODE_AFTER_STEP_UP_KEY,
  SECOND_FACTOR_LOAD_ERROR_KEY,
  TOTP_CONFIRM_ERROR_KEYS,
  TOTP_DISABLE_ERROR_KEYS,
} from '../../../../application/session/session-error-keys.constants';
import { statusOf } from '../../../../application/shared/http-status.helper';
import { lockedWaitMinutes } from '../../../../application/shared/lock-wait.helper';
import { HttpStatus } from '../../../../domain/constants/http-status.constants';
import { errorKeyFor } from '../../../../domain/helpers/error-key.helper';
import { groupTotpKey } from '../../../../domain/helpers/totp-key.helper';
import { TotpEnrolment } from '../../../../domain/models/session/totp-enrolment.interface';
import { CodeInputComponent } from '../../../shared/code-input/code-input.component';
import { QrCodeComponent } from '../../../shared/qr-code/qr-code.component';
import { RecoveryCodesListComponent } from '../../../shared/recovery-codes-list/recovery-codes-list.component';
import { StepUpConfirmedError } from '../../../shared/step-up-dialog/step-up-confirmed.error';
import { TotpEnrolmentPhase } from './totp-enrolment-phase.type';

@Component({
  selector: 'app-totp-enrolment-dialog',
  imports: [TranslateModule, CodeInputComponent, QrCodeComponent, RecoveryCodesListComponent],
  templateUrl: './totp-enrolment-dialog.component.html',
  styleUrl: './totp-enrolment-dialog.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class TotpEnrolmentDialogComponent implements OnInit {
  private readonly secondFactor = inject(SecondFactorService);
  private readonly destroyRef = inject(DestroyRef);
  private readonly codeField = viewChild(CodeInputComponent);

  readonly activeModal = inject(NgbActiveModal);
  readonly phase = signal<TotpEnrolmentPhase>('loading');
  readonly enrolment = signal<TotpEnrolment | null>(null);
  readonly code = signal('');
  readonly recoveryCodes = signal<readonly string[]>([]);
  readonly codesSaved = signal(false);
  readonly busy = signal(false);
  readonly errorKey = signal<string | null>(null);
  readonly errorParams = signal<Record<string, number>>({});
  readonly groupedKey = computed(() => groupTotpKey(this.enrolment()?.secret ?? ''));

  constructor() {
    this.destroyRef.onDestroy(() => this.forget());
  }

  ngOnInit(): void {
    this.start();
  }

  start(): void {
    this.phase.set('loading');
    this.errorKey.set(null);
    this.secondFactor
      .startEnrolment()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (enrolment) => this.showEnrolment(enrolment),
        error: (error: unknown) => {
          if (statusOf(error) === HttpStatus.BAD_REQUEST) {
            this.phase.set('current');
            return;
          }
          this.phase.set('failed');
          this.errorKey.set(SECOND_FACTOR_LOAD_ERROR_KEY);
        },
      });
  }

  submit(event: Event): void {
    event.preventDefault();
    if (this.busy()) return;
    const code = this.code().trim();
    this.code.set('');
    if (code === '') {
      this.showKey(CODE_MISSING_KEY);
      return;
    }
    if (this.phase() === 'current') this.startWithCurrentCode(code);
    else if (this.phase() === 'scan') this.confirm(code);
  }

  private startWithCurrentCode(code: string): void {
    this.busy.set(true);
    this.errorKey.set(null);
    this.secondFactor
      .startEnrolment(code)
      .pipe(
        takeUntilDestroyed(this.destroyRef),
        finalize(() => this.busy.set(false)),
      )
      .subscribe({
        next: (enrolment) => this.showEnrolment(enrolment),
        error: (error: unknown) => {
          const minutes = lockedWaitMinutes(error);
          if (error instanceof StepUpConfirmedError) this.showKey(NEXT_CODE_AFTER_STEP_UP_KEY);
          else if (minutes !== null) this.showKey(LOCKED_WITH_WAIT_KEY, { minutes });
          else this.showKey(errorKeyFor(statusOf(error), TOTP_DISABLE_ERROR_KEYS));
        },
      });
  }

  private confirm(code: string): void {
    this.busy.set(true);
    this.errorKey.set(null);
    this.secondFactor
      .confirmEnrolment(code)
      .pipe(
        takeUntilDestroyed(this.destroyRef),
        finalize(() => this.busy.set(false)),
      )
      .subscribe({
        next: (codes) => {
          this.enrolment.set(null);
          this.recoveryCodes.set(codes);
          this.phase.set('codes');
        },
        error: (error: unknown) => {
          const status = statusOf(error);
          if (status === HttpStatus.NOT_FOUND) {
            this.enrolment.set(null);
            this.phase.set('failed');
          }
          this.showKey(errorKeyFor(status, TOTP_CONFIRM_ERROR_KEYS));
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

  private forget(): void {
    this.enrolment.set(null);
    this.code.set('');
    this.recoveryCodes.set([]);
  }

  private showEnrolment(enrolment: TotpEnrolment): void {
    this.errorKey.set(null);
    this.enrolment.set(enrolment);
    this.phase.set('scan');
  }

  private showKey(key: string, params: Record<string, number> = {}): void {
    this.errorParams.set(params);
    this.errorKey.set(key);
    queueMicrotask(() => this.codeField()?.focus());
  }
}

/** The dialog may close unless its request runs, and once the codes are shown only after the owner confirmed keeping them. */
export const canLeaveTotpEnrolment = (dialog: TotpEnrolmentDialogComponent): boolean =>
  !dialog.busy() && (dialog.phase() !== 'codes' || dialog.codesSaved());
