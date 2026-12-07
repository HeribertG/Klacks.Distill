// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Sign-in page: one password field (the installation has one owner account). When the sign-in needs a second factor (the API
 * reports secondFactorRequired, or answers 400 to the password alone), a second step asks for the authenticator code or, after a
 * switch, one recovery code; the password waits in memory only until that one request is sent, and "Back" forgets it. Password
 * and code always go to the API together, so the API never tells whether the password alone was right. On success it opens the
 * requested page; every refusal is shown by its status code only (wrong password or code, locked with the wait time, no owner yet),
 * and a refusal of the second step goes back to the password. The fields are emptied when the request is sent, whatever the answer.
 * When the API did not answer the state request, the page says so and offers to ask again. In the internet mode, when the browser
 * supports it, "Sign in with passkey" signs in without the password (the browser asks for the passkey); a cancelled prompt or a
 * refusal is shown on the same page; it is offered in the code step too, with a line for an owner without the authenticator app (the
 * setup chose a passkey), whose password is then forgotten. With an authenticator, "Cancel announced changes" cancels the recovery way
 * with an app code; without one it tells to sign in with a passkey instead.
 * @param returnUrl - Query parameter: the page to open after sign-in (accepted only inside the app)
 */
import { ChangeDetectionStrategy, Component, computed, inject, OnDestroy, input, signal, viewChild } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { TranslateModule } from '@ngx-translate/core';
import { finalize } from 'rxjs';
import {
  CODE_MISSING_KEY,
  EMPTY_PASSWORD_KEY,
  LOCKED_WITH_WAIT_KEY,
  LOGIN_ERROR_KEYS,
  LOGIN_WITH_CODE_WRONG_KEY,
  PASSKEY_SIGN_IN_ERROR_KEYS,
} from '../../../application/session/session-error-keys.constants';
import { PasskeyService } from '../../../application/session/passkey.service';
import { passkeyErrorKey } from '../../../application/session/passkey-error.helper';
import { SessionService } from '../../../application/session/session.service';
import { AppPaths, SETUP_URL } from '../../../domain/constants/app-paths.constants';
import { LICENCE_NAME } from '../../../domain/constants/source-code.constants';
import { HttpStatus } from '../../../domain/constants/http-status.constants';
import { errorKeyFor } from '../../../domain/helpers/error-key.helper';
import { SecondFactorCode } from '../../../domain/models/session/second-factor-code.type';
import { statusOf } from '../../../application/shared/http-status.helper';
import { lockedWaitMinutes } from '../../../application/shared/lock-wait.helper';
import { safeReturnUrl } from '../../../domain/helpers/return-url.helper';
import { CodeInputComponent } from '../../shared/code-input/code-input.component';
import { CodeInputKind } from '../../shared/code-input/code-input-kind.type';
import { PasswordInputComponent } from '../../shared/password-input/password-input.component';
import { UsernameHintComponent } from '../../shared/username-hint/username-hint.component';
import { LoginPhase } from './login-phase.type';
import { PendingChangesCancelComponent } from './pending-changes-cancel/pending-changes-cancel.component';

const TOTP: CodeInputKind = 'totp';
const RECOVERY: CodeInputKind = 'recovery';

@Component({
  selector: 'app-login',
  imports: [TranslateModule, RouterLink, PasswordInputComponent, CodeInputComponent, UsernameHintComponent, PendingChangesCancelComponent],
  templateUrl: './login.component.html',
  styleUrl: './login.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class LoginComponent implements OnDestroy {
  private readonly session = inject(SessionService);
  private readonly router = inject(Router);
  private readonly passkeys = inject(PasskeyService);
  private readonly passwordField = viewChild(PasswordInputComponent);
  private readonly codeField = viewChild(CodeInputComponent);
  private heldPassword = '';

  readonly licence = LICENCE_NAME;
  readonly licencePath = `/${AppPaths.LICENCE}`;
  readonly imprintPath = `/${AppPaths.IMPRINT}`;
  readonly privacyPath = `/${AppPaths.PRIVACY}`;
  readonly returnUrl = input<string | undefined>(undefined);
  readonly phase = signal<LoginPhase>('password');
  readonly codeKind = signal<CodeInputKind>(TOTP);
  readonly password = signal('');
  readonly code = signal('');
  readonly busy = signal(false);
  readonly errorKey = signal<string | null>(null);
  readonly errorParams = signal<Record<string, number>>({});
  readonly unreachable = this.session.checkFailed;
  readonly maxLength = this.session.passwordMaxLength;
  readonly secondFactorRequired = this.session.secondFactorRequired;
  readonly passkeyOffered = computed(() => this.session.passkeysEnabled() && this.passkeys.supported());

  submit(event: Event): void {
    event.preventDefault();
    if (this.busy()) return;
    if (this.phase() === 'code') {
      this.submitCode();
      return;
    }
    const password = this.password();
    this.password.set('');
    if (password.length === 0) {
      this.showKey(EMPTY_PASSWORD_KEY);
      return;
    }
    if (this.session.secondFactorRequired()) {
      this.askForCode(password);
      return;
    }
    this.send(password);
  }

  signInWithPasskey(): void {
    if (this.busy()) return;
    this.forgetSecrets();
    this.password.set('');
    this.phase.set('password');
    this.busy.set(true);
    this.errorKey.set(null);
    this.passkeys
      .signIn()
      .pipe(finalize(() => this.busy.set(false)))
      .subscribe({
        next: () => void this.router.navigateByUrl(safeReturnUrl(this.returnUrl())),
        error: (error: unknown) => this.showPasskeyFailure(error),
      });
  }

  switchCodeKind(): void {
    this.codeKind.update((kind) => (kind === TOTP ? RECOVERY : TOTP));
    this.code.set('');
    this.errorKey.set(null);
    queueMicrotask(() => this.codeField()?.focus());
  }

  back(): void {
    this.forgetSecrets();
    this.phase.set('password');
    this.errorKey.set(null);
    queueMicrotask(() => this.passwordField()?.focus());
  }

  retryConnection(): void {
    this.session.refresh().subscribe((state) => {
      if (state === 'SetupRequired') void this.router.navigateByUrl(SETUP_URL);
      if (state === 'SignedIn') void this.router.navigateByUrl(safeReturnUrl(this.returnUrl()));
    });
  }

  private submitCode(): void {
    const code = this.code().trim();
    if (code === '') {
      this.showKey(CODE_MISSING_KEY);
      return;
    }
    const password = this.heldPassword;
    const secondFactor: SecondFactorCode = this.codeKind() === TOTP ? { totpCode: code } : { recoveryCode: code };
    this.forgetSecrets();
    this.send(password, secondFactor);
  }

  private send(password: string, code?: SecondFactorCode): void {
    this.busy.set(true);
    this.errorKey.set(null);
    this.session
      .login(password, code)
      .pipe(finalize(() => this.busy.set(false)))
      .subscribe({
        next: () => void this.router.navigateByUrl(safeReturnUrl(this.returnUrl())),
        error: (error: unknown) => this.showFailure(error, password, code !== undefined),
      });
  }

  private askForCode(password: string): void {
    this.heldPassword = password;
    this.codeKind.set(TOTP);
    this.phase.set('code');
    this.errorKey.set(null);
    queueMicrotask(() => this.codeField()?.focus());
  }

  private showFailure(error: unknown, password: string, withCode: boolean): void {
    const status = statusOf(error);
    if (status === HttpStatus.CONFLICT) {
      void this.router.navigateByUrl(SETUP_URL);
      return;
    }
    if (status === HttpStatus.BAD_REQUEST && !withCode) {
      this.askForCode(password);
      return;
    }
    this.phase.set('password');
    const minutes = lockedWaitMinutes(error);
    if (minutes !== null) {
      this.showKey(LOCKED_WITH_WAIT_KEY, { minutes });
      return;
    }
    this.showKey(withCode && status === HttpStatus.UNAUTHORIZED ? LOGIN_WITH_CODE_WRONG_KEY : errorKeyFor(status, LOGIN_ERROR_KEYS));
  }

  private showPasskeyFailure(error: unknown): void {
    if (statusOf(error) === HttpStatus.CONFLICT) {
      void this.router.navigateByUrl(SETUP_URL);
      return;
    }
    const minutes = lockedWaitMinutes(error);
    if (minutes !== null) {
      this.showKey(LOCKED_WITH_WAIT_KEY, { minutes });
      return;
    }
    this.showKey(passkeyErrorKey(error, PASSKEY_SIGN_IN_ERROR_KEYS));
  }

  ngOnDestroy(): void {
    this.forgetSecrets();
  }

  private forgetSecrets(): void {
    this.heldPassword = '';
    this.code.set('');
  }

  private showKey(key: string, params: Record<string, number> = {}): void {
    this.errorParams.set(params);
    this.errorKey.set(key);
    queueMicrotask(() => (this.phase() === 'code' ? this.codeField()?.focus() : this.passwordField()?.focus()));
  }
}