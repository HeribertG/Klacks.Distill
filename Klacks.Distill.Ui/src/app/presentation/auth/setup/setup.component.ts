// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * First-start page: the owner chooses the password of the only account (length rule from the API) and types it twice.
 * A password of only spaces is refused with its own message, as the API refuses it too.
 * In the local mode the API signs in at once and the dashboard opens. Both fields are emptied when the request is sent, whatever
 * the answer. When someone else set the password meanwhile (409, or 404 in the internet mode), the page says so and offers the
 * sign-in instead. In the internet mode (the API reports setupCodeRequired) the setup needs the one-time setup code. The setup link
 * of the installation carries it in the fragment (/setup#code=…); SetupLinkCodeService took it out of the address before the router
 * started, and the page takes it from there once and checks it silently with the API (POST setup/code) before anything is shown: a
 * right code goes straight on to the password with a line that the code came from the link, so the code window never shows. A wrong
 * or outdated code (403) brings the code window with an empty field and a plain hint to open the setup link of the installation again;
 * a block (429) says how long to wait; an owner that exists meanwhile (404) offers the sign-in; any other failure keeps the code in the
 * window so that "Next" tries again. Without a valid code in the link the first step asks the owner to confirm the server with the
 * code, checked the same way before the password. After
 * the password the owner chooses the second way in (owner decision 2026-12-07): a passkey (recommended; offered only when the browser
 * can do passkeys, otherwise a line says why only the app is left) or the authenticator app; the other can be added later in the
 * profile. The password and the setup code wait in memory only until the setup is sent. The passkey step explains in plain words what
 * a passkey is and what the browser shows next, then asks for a name and lets the browser create it; the setup sends it with the
 * password. The authenticator step shows the QR code and the key to type by hand, confirmed by one current code. The code is checked
 * when the chosen step starts: a wrong code (403) or a block after too many wrong codes (429, the wait in minutes) brings back the code
 * step with the field. A passkey ceremony that expired (409) or was not accepted (422) is simply tried again from the same step; a
 * waiting authenticator that expired (409) sends the owner back to the password. Both steps can go back to the choice. Then come the
 * recovery codes, shown once, which the owner confirms having kept before the dashboard opens.
 */
import { ChangeDetectionStrategy, Component, computed, ElementRef, inject, OnDestroy, signal, viewChild } from '@angular/core';
import { Router } from '@angular/router';
import { TranslateModule } from '@ngx-translate/core';
import { finalize } from 'rxjs';
import {
  CODE_MISSING_KEY,
  PASSWORD_BLANK_KEY,
  PASSWORD_MISMATCH_KEY,
  PASSWORD_RULES_KEY,
  SETUP_AUTHENTICATOR_ERROR_KEYS,
  SETUP_CODE_BLOCKED_KEY,
  SETUP_CODE_MISSING_KEY,
  SETUP_ERROR_KEYS,
  SETUP_EXISTS_KEY,
  SETUP_PASSKEY_ERROR_KEYS,
} from '../../../application/session/session-error-keys.constants';
import { PasskeyService } from '../../../application/session/passkey.service';
import { passkeyErrorKey } from '../../../application/session/passkey-error.helper';
import { PASSKEY_LABEL_MAX_LENGTH } from '../../../domain/constants/passkey.constants';
import { passkeyLabelOf } from '../../../domain/helpers/passkey-label.helper';
import { SessionService } from '../../../application/session/session.service';
import { SetupLinkCodeService } from '../../../application/session/setup-link-code.service';
import { lockedWaitMinutes } from '../../../application/shared/lock-wait.helper';
import { statusOf } from '../../../application/shared/http-status.helper';
import { DEFAULT_SIGNED_IN_URL, LOGIN_URL } from '../../../domain/constants/app-paths.constants';
import { SETUP_CODE_MAX_LENGTH } from '../../../domain/constants/setup-code.constants';
import { HttpStatus } from '../../../domain/constants/http-status.constants';
import { errorKeyFor } from '../../../domain/helpers/error-key.helper';
import { groupTotpKey } from '../../../domain/helpers/totp-key.helper';
import { TotpEnrolment } from '../../../domain/models/session/totp-enrolment.interface';
import { CodeInputComponent } from '../../shared/code-input/code-input.component';
import { PasswordInputComponent } from '../../shared/password-input/password-input.component';
import { QrCodeComponent } from '../../shared/qr-code/qr-code.component';
import { RecoveryCodesListComponent } from '../../shared/recovery-codes-list/recovery-codes-list.component';
import { UsernameHintComponent } from '../../shared/username-hint/username-hint.component';
import { SetupPhase } from './setup-phase.type';

const BACK_TO_CODE_STATUSES: readonly number[] = [HttpStatus.FORBIDDEN, HttpStatus.TOO_MANY_REQUESTS];

@Component({
  selector: 'app-setup',
  imports: [TranslateModule, PasswordInputComponent, UsernameHintComponent, CodeInputComponent, QrCodeComponent, RecoveryCodesListComponent],
  templateUrl: './setup.component.html',
  styleUrl: './setup.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class SetupComponent implements OnDestroy {
  private readonly session = inject(SessionService);
  private readonly router = inject(Router);
  private readonly passkeys = inject(PasskeyService);
  private readonly firstField = viewChild<PasswordInputComponent>('firstField');
  private readonly codeField = viewChild(CodeInputComponent);
  private readonly setupCodeField = viewChild<ElementRef<HTMLInputElement>>('setupCodeField');
  private readonly linkCode = inject(SetupLinkCodeService).take();
  private heldPassword = '';
  private heldSetupCode = '';

  readonly minLength = this.session.passwordMinLength;
  readonly maxLength = this.session.passwordMaxLength;
  readonly codeRequired = this.session.setupCodeRequired;
  readonly codeMaxLength = SETUP_CODE_MAX_LENGTH;
  readonly codeFromLink = signal(this.linkCode !== null);
  readonly phase = signal<SetupPhase>(this.initialPhase());
  readonly setupCode = signal(this.linkCode ?? '');
  readonly password = signal('');
  readonly repeat = signal('');
  readonly totpCode = signal('');
  readonly enrolment = signal<TotpEnrolment | null>(null);
  readonly recoveryCodes = signal<readonly string[]>([]);
  readonly codesSaved = signal(false);
  readonly busy = signal(false);
  readonly errorKey = signal<string | null>(null);
  readonly ownerExists = signal(false);
  readonly errorParams = signal<Record<string, number>>({});

  readonly lengthOk = computed(() => {
    const length = this.password().length;
    return length >= this.minLength() && length <= this.maxLength();
  });
  readonly repeatOk = computed(() => this.password().length > 0 && this.password() === this.repeat());
  readonly passkeyLabel = signal('');
  readonly passkeyLabelMaxLength = PASSKEY_LABEL_MAX_LENGTH;
  readonly ruleParams = computed(() => ({ min: this.minLength(), max: this.maxLength() }));
  readonly groupedKey = computed(() => groupTotpKey(this.enrolment()?.secret ?? ''));
  readonly passkeyPossible = computed(() => this.session.passkeysEnabled() && this.passkeys.supported());

  constructor() {
    if (this.phase() === 'checking') this.checkCode(this.setupCode());
  }

  submit(event: Event): void {
    event.preventDefault();
    if (this.busy() || this.ownerExists()) return;
    if (this.phase() === 'authenticator') {
      this.confirmAuthenticator();
      return;
    }
    if (this.phase() === 'passkey') {
      this.setUpWithPasskey();
      return;
    }
    if (this.phase() === 'choice' || this.phase() === 'checking') return;
    if (this.phase() === 'server') {
      this.confirmServer();
      return;
    }
    const clientKey = this.clientCheck();
    if (clientKey !== null) {
      this.showKey(clientKey);
      return;
    }
    const password = this.password();
    this.password.set('');
    this.repeat.set('');
    if (this.codeRequired()) {
      this.heldPassword = password;
      this.heldSetupCode = this.setupCode();
      this.errorKey.set(null);
      this.phase.set('choice');
      return;
    }
    this.busy.set(true);
    this.errorKey.set(null);
    this.session
      .setup(password)
      .pipe(finalize(() => this.busy.set(false)))
      .subscribe({
        next: () => void this.router.navigateByUrl(DEFAULT_SIGNED_IN_URL),
        error: (error: unknown) => this.showFailure(error),
      });
  }

  finish(): void {
    if (!this.codesSaved()) return;
    this.recoveryCodes.set([]);
    void this.router.navigateByUrl(DEFAULT_SIGNED_IN_URL);
  }

  choosePasskey(): void {
    if (this.busy() || !this.passkeyPossible()) return;
    this.errorKey.set(null);
    this.phase.set('passkey');
  }

  chooseAuthenticator(): void {
    if (this.busy()) return;
    this.startAuthenticator(this.heldPassword, this.heldSetupCode);
  }

  backToChoice(): void {
    if (this.busy()) return;
    this.enrolment.set(null);
    this.totpCode.set('');
    this.errorKey.set(null);
    this.phase.set('choice');
  }

  private setUpWithPasskey(): void {
    const label = passkeyLabelOf(this.passkeyLabel());
    if (label === null) {
      this.errorKey.set(SETUP_PASSKEY_ERROR_KEYS[HttpStatus.BAD_REQUEST] ?? null);
      return;
    }
    this.busy.set(true);
    this.errorKey.set(null);
    this.passkeys
      .setUpOwner(this.heldPassword, this.heldSetupCode, label)
      .pipe(finalize(() => this.busy.set(false)))
      .subscribe({
        next: (codes) => this.showRecoveryCodes(codes),
        error: (error: unknown) => this.showPasskeyFailure(error),
      });
  }

  private showPasskeyFailure(error: unknown): void {
    const status = statusOf(error);
    if (status === HttpStatus.NOT_FOUND) {
      this.forgetSecrets();
      this.ownerExists.set(true);
    } else if (BACK_TO_CODE_STATUSES.includes(status)) {
      this.forgetSecrets();
      this.backToCode(status);
    }
    this.errorParams.set({});
    this.errorKey.set(passkeyErrorKey(error, SETUP_PASSKEY_ERROR_KEYS));
  }

  private showRecoveryCodes(codes: readonly string[] | null): void {
    this.forgetSecrets();
    this.recoveryCodes.set(codes ?? []);
    this.phase.set('codes');
  }

  private initialPhase(): SetupPhase {
    if (!this.codeRequired()) return 'password';
    return this.linkCode === null ? 'server' : 'checking';
  }

  private confirmServer(): void {
    if (this.setupCode().trim() === '') {
      this.showKey(SETUP_CODE_MISSING_KEY);
      return;
    }
    if (this.setupCode() !== this.linkCode) this.codeFromLink.set(false);
    this.checkCode(this.setupCode());
  }

  private checkCode(code: string): void {
    this.busy.set(true);
    this.errorKey.set(null);
    this.session
      .checkSetupCode(code)
      .pipe(finalize(() => this.busy.set(false)))
      .subscribe({
        next: () => {
          this.errorKey.set(null);
          this.phase.set('password');
        },
        error: (error: unknown) => this.showCodeFailure(error),
      });
  }

  private showCodeFailure(error: unknown): void {
    const status = statusOf(error);
    if (status === HttpStatus.NOT_FOUND) {
      this.forgetSecrets();
      this.ownerExists.set(true);
      this.phase.set('server');
      this.showKey(SETUP_EXISTS_KEY);
      return;
    }
    if (BACK_TO_CODE_STATUSES.includes(status)) {
      this.backToCode(status);
      const minutes = lockedWaitMinutes(error);
      if (minutes !== null) this.showKey(SETUP_CODE_BLOCKED_KEY, { minutes });
      else this.showKey(errorKeyFor(status, SETUP_ERROR_KEYS));
      return;
    }
    this.phase.set('server');
    this.showKey(errorKeyFor(status, SETUP_ERROR_KEYS));
  }

  private backToCode(status: number): void {
    if (status === HttpStatus.FORBIDDEN) {
      if (this.codeFromLink()) this.setupCode.set('');
      this.codeFromLink.set(false);
    }
    this.phase.set('server');
  }

  goToLogin(): void {
    void this.router.navigateByUrl(LOGIN_URL);
  }

  private clientCheck(): string | null {
    if (this.password().length > 0 && this.password().trim() === '') return PASSWORD_BLANK_KEY;
    if (!this.lengthOk()) return PASSWORD_RULES_KEY;
    if (!this.repeatOk()) return PASSWORD_MISMATCH_KEY;
    return null;
  }

  private startAuthenticator(password: string, setupCode: string): void {
    this.busy.set(true);
    this.errorKey.set(null);
    this.session
      .startSetupAuthenticator(setupCode)
      .pipe(finalize(() => this.busy.set(false)))
      .subscribe({
        next: (enrolment) => {
          this.heldPassword = password;
          this.heldSetupCode = setupCode;
          this.errorKey.set(null);
          this.enrolment.set(enrolment);
          this.phase.set('authenticator');
        },
        error: (error: unknown) => this.showFailure(error),
      });
  }

  private confirmAuthenticator(): void {
    const totpCode = this.totpCode().trim();
    const enrolment = this.enrolment();
    if (totpCode === '' || enrolment === null) {
      this.showKey(CODE_MISSING_KEY);
      return;
    }
    this.totpCode.set('');
    this.busy.set(true);
    this.errorKey.set(null);
    this.session
      .setup(this.heldPassword, this.heldSetupCode, { enrolmentId: enrolment.enrolmentId ?? '', totpCode })
      .pipe(finalize(() => this.busy.set(false)))
      .subscribe({
        next: (codes) => this.showRecoveryCodes(codes),
        error: (error: unknown) => this.showAuthenticatorFailure(error),
      });
  }

  private showAuthenticatorFailure(error: unknown): void {
    const status = statusOf(error);
    if (status === HttpStatus.NOT_FOUND) {
      this.forgetSecrets();
      this.ownerExists.set(true);
    } else if (this.codeRequired() && BACK_TO_CODE_STATUSES.includes(status)) {
      this.forgetSecrets();
      this.backToCode(status);
    } else if (status === HttpStatus.CONFLICT) {
      this.forgetSecrets();
      this.phase.set('password');
    }
    this.showKey(errorKeyFor(status, SETUP_AUTHENTICATOR_ERROR_KEYS));
  }

  private showFailure(error: unknown): void {
    const status = statusOf(error);
    this.ownerExists.set(status === HttpStatus.CONFLICT || (this.codeRequired() && status === HttpStatus.NOT_FOUND));
    if (this.ownerExists()) this.forgetSecrets();
    if (this.codeRequired() && BACK_TO_CODE_STATUSES.includes(status)) {
      this.forgetSecrets();
      this.backToCode(status);
    }
    const minutes = lockedWaitMinutes(error);
    if (minutes !== null) {
      this.showKey(SETUP_CODE_BLOCKED_KEY, { minutes });
      return;
    }
    this.showKey(this.ownerExists() ? SETUP_EXISTS_KEY : errorKeyFor(status, SETUP_ERROR_KEYS));
  }

  ngOnDestroy(): void {
    this.forgetSecrets();
  }

  private forgetSecrets(): void {
    this.heldPassword = '';
    this.heldSetupCode = '';
    this.enrolment.set(null);
  }

  private showKey(key: string, params: Record<string, number> = {}): void {
    this.errorParams.set(params);
    this.errorKey.set(key);
    queueMicrotask(() => {
      if (this.phase() === 'authenticator') this.codeField()?.focus();
      else if (this.phase() === 'server') this.setupCodeField()?.nativeElement.focus();
      else this.firstField()?.focus();
    });
  }
}