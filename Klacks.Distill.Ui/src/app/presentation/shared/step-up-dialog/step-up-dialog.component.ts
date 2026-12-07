// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Asks the owner to confirm the sign-in again before a protected change (the API answered 403 with the fresh sign-in mark): the
 * password and, when an authenticator is connected (asked from the API when the dialog opens; also shown when the API says a code
 * is missing), its current code. Success renews only the freshness of this session (same session, same cookie) and closes the
 * dialog with true, so the change is sent once more. The fields are emptied when the request is sent, on cancel and when the dialog
 * ends. A wrong entry is 422 (never 401, the session stays), a lock 429 with the wait. While the request runs the dialog cannot be
 * closed. A recovery code is not accepted here. When the owner has a passkey and the browser supports it, "Confirm with passkey" is
 * offered as well (it renews the freshness the same way and also counts as a passkey proof); with passkeyOnly (lifting the locks)
 * the passkey is the only way, and without a passkey the dialog says so. An owner of the internet mode without the authenticator app
 * (the setup chose a passkey) has no password way here (the internet mode never accepts the password alone), so the passkey is the
 * only way for him too.
 */
import { ChangeDetectionStrategy, Component, computed, DestroyRef, inject, OnInit, signal, viewChild } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { NgbActiveModal } from '@ng-bootstrap/ng-bootstrap';
import { TranslateModule } from '@ngx-translate/core';
import { finalize } from 'rxjs';
import { PasskeyService } from '../../../application/session/passkey.service';
import { passkeyErrorKey } from '../../../application/session/passkey-error.helper';
import { SecondFactorService } from '../../../application/session/second-factor.service';
import {
  CODE_MISSING_KEY,
  EMPTY_PASSWORD_KEY,
  LOCKED_WITH_WAIT_KEY,
  PASSKEY_STEP_UP_ERROR_KEYS,
  STEP_UP_ERROR_KEYS,
} from '../../../application/session/session-error-keys.constants';
import { SessionService } from '../../../application/session/session.service';
import { isPasskeyOnlyOwner } from '../../../domain/helpers/passkey-only-owner.helper';
import { lockedWaitMinutes } from '../../../application/shared/lock-wait.helper';
import { statusOf } from '../../../application/shared/http-status.helper';
import { HttpStatus } from '../../../domain/constants/http-status.constants';
import { errorKeyFor } from '../../../domain/helpers/error-key.helper';
import { CodeInputComponent } from '../code-input/code-input.component';
import { PasswordInputComponent } from '../password-input/password-input.component';
import { UsernameHintComponent } from '../username-hint/username-hint.component';

@Component({
  selector: 'app-step-up-dialog',
  imports: [TranslateModule, PasswordInputComponent, CodeInputComponent, UsernameHintComponent],
  templateUrl: './step-up-dialog.component.html',
  styleUrl: './step-up-dialog.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class StepUpDialogComponent implements OnInit {
  private readonly secondFactor = inject(SecondFactorService);
  private readonly destroyRef = inject(DestroyRef);
  private readonly passkeys = inject(PasskeyService);
  private readonly passwordField = viewChild(PasswordInputComponent);
  private readonly passkeysEnabled = inject(SessionService).passkeysEnabled;

  readonly activeModal = inject(NgbActiveModal);
  readonly maxLength = inject(SessionService).passwordMaxLength;
  readonly password = signal('');
  readonly code = signal('');
  readonly needsCode = signal(false);
  readonly busy = signal(false);
  readonly errorKey = signal<string | null>(null);
  readonly errorParams = signal<Record<string, number>>({});
  readonly passkeyOnly = signal(false);
  readonly passkeyCount = signal(0);
  readonly passkeyOffered = computed(() => this.passkeyCount() > 0 && this.passkeys.supported());
  readonly withoutApp = signal(false);
  readonly passwordWay = computed(() => !this.passkeyOnly() && !this.withoutApp());

  constructor() {
    this.destroyRef.onDestroy(() => this.clearFields());
  }

  ngOnInit(): void {
    this.secondFactor
      .status()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (status) => {
          this.needsCode.set(status.totpEnabled);
          this.passkeyCount.set(status.passkeyCount ?? 0);
          this.withoutApp.set(isPasskeyOnlyOwner(status, this.passkeysEnabled()));
        },
        error: () => this.needsCode.set(true),
      });
  }

  submit(event: Event): void {
    event.preventDefault();
    if (this.busy() || !this.passwordWay()) return;
    if (this.password().trim() === '') {
      this.showKey(EMPTY_PASSWORD_KEY);
      return;
    }
    if (this.needsCode() && this.code().trim() === '') {
      this.showKey(CODE_MISSING_KEY);
      return;
    }
    const request = this.needsCode() ? { password: this.password(), totpCode: this.code() } : { password: this.password() };
    this.clearFields();
    this.busy.set(true);
    this.errorKey.set(null);
    this.secondFactor
      .stepUp(request)
      .pipe(
        takeUntilDestroyed(this.destroyRef),
        finalize(() => this.busy.set(false)),
      )
      .subscribe({
        next: () => {
          this.busy.set(false);
          this.activeModal.close(true);
        },
        error: (error: unknown) => this.showFailure(error),
      });
  }

  confirmWithPasskey(): void {
    if (this.busy()) return;
    this.clearFields();
    this.busy.set(true);
    this.errorKey.set(null);
    this.passkeys
      .stepUp()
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
          const minutes = lockedWaitMinutes(error);
          if (minutes !== null) this.showKey(LOCKED_WITH_WAIT_KEY, { minutes });
          else this.showKey(passkeyErrorKey(error, PASSKEY_STEP_UP_ERROR_KEYS));
        },
      });
  }

  cancel(): void {
    this.clearFields();
    this.activeModal.dismiss();
  }

  private showFailure(error: unknown): void {
    const minutes = lockedWaitMinutes(error);
    if (minutes !== null) {
      this.showKey(LOCKED_WITH_WAIT_KEY, { minutes });
      return;
    }
    const status = statusOf(error);
    if (status === HttpStatus.BAD_REQUEST) this.needsCode.set(true);
    this.showKey(errorKeyFor(status, STEP_UP_ERROR_KEYS));
  }

  private clearFields(): void {
    this.password.set('');
    this.code.set('');
  }

  private showKey(key: string, params: Record<string, number> = {}): void {
    this.errorParams.set(params);
    this.errorKey.set(key);
    this.passwordField()?.focus();
  }
}