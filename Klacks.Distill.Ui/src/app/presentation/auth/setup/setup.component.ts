// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * First-start page: the owner chooses the password of the only account (length rule from the API) and types it twice.
 * A password of only spaces is refused with its own message, as the API refuses it too.
 * On success the API signs in at once and the dashboard opens. Both fields are emptied when the request is sent, whatever the
 * answer. When someone else set the password meanwhile (409), the page says so and offers the sign-in instead.
 * In the internet mode (the API reports setupCodeRequired) the page also asks for the one-time setup code from the server log or
 * code file; a wrong code is 403, and after too many wrong codes the API blocks the setup for a while (429, the wait in minutes).
 */
import { ChangeDetectionStrategy, Component, computed, inject, signal, viewChild } from '@angular/core';
import { Router } from '@angular/router';
import { TranslateModule } from '@ngx-translate/core';
import { finalize } from 'rxjs';
import {
  PASSWORD_BLANK_KEY,
  PASSWORD_MISMATCH_KEY,
  PASSWORD_RULES_KEY,
  SETUP_CODE_BLOCKED_KEY,
  SETUP_CODE_MAX_LENGTH,
  SETUP_CODE_MISSING_KEY,
  SETUP_ERROR_KEYS,
} from '../../../application/session/session-error-keys.constants';
import { SessionService } from '../../../application/session/session.service';
import { DEFAULT_SIGNED_IN_URL, LOGIN_URL } from '../../../domain/constants/app-paths.constants';
import { HttpStatus } from '../../../domain/constants/http-status.constants';
import { SECONDS_PER_MINUTE } from '../../../domain/constants/time.constants';
import { errorKeyFor } from '../../../domain/helpers/error-key.helper';
import { statusOf } from '../../../application/shared/http-status.helper';
import { retryAfterSeconds } from '../../../application/shared/retry-after.helper';
import { PasswordInputComponent } from '../../shared/password-input/password-input.component';
import { UsernameHintComponent } from '../../shared/username-hint/username-hint.component';

const MIN_WAIT_MINUTES = 1;

@Component({
  selector: 'app-setup',
  imports: [TranslateModule, PasswordInputComponent, UsernameHintComponent],
  templateUrl: './setup.component.html',
  styleUrl: './setup.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class SetupComponent {
  private readonly session = inject(SessionService);
  private readonly router = inject(Router);
  private readonly firstField = viewChild.required<PasswordInputComponent>('firstField');

  readonly minLength = this.session.passwordMinLength;
  readonly maxLength = this.session.passwordMaxLength;
  readonly codeRequired = this.session.setupCodeRequired;
  readonly codeMaxLength = SETUP_CODE_MAX_LENGTH;
  readonly setupCode = signal('');
  readonly password = signal('');
  readonly repeat = signal('');
  readonly busy = signal(false);
  readonly errorKey = signal<string | null>(null);
  readonly ownerExists = signal(false);
  readonly errorParams = signal<Record<string, number>>({});

  readonly lengthOk = computed(() => {
    const length = this.password().length;
    return length >= this.minLength() && length <= this.maxLength();
  });
  readonly repeatOk = computed(() => this.password().length > 0 && this.password() === this.repeat());
  readonly ruleParams = computed(() => ({ min: this.minLength(), max: this.maxLength() }));

  submit(event: Event): void {
    event.preventDefault();
    if (this.busy() || this.ownerExists()) return;
    if (this.password().length > 0 && this.password().trim() === '') {
      this.showKey(PASSWORD_BLANK_KEY);
      return;
    }
    if (!this.lengthOk()) {
      this.showKey(PASSWORD_RULES_KEY);
      return;
    }
    if (!this.repeatOk()) {
      this.showKey(PASSWORD_MISMATCH_KEY);
      return;
    }
    if (this.codeRequired() && this.setupCode().trim() === '') {
      this.showKey(SETUP_CODE_MISSING_KEY);
      return;
    }
    const password = this.password();
    this.password.set('');
    this.repeat.set('');
    this.busy.set(true);
    this.errorKey.set(null);
    this.session
      .setup(password, this.codeRequired() ? this.setupCode() : undefined)
      .pipe(finalize(() => this.busy.set(false)))
      .subscribe({
        next: () => void this.router.navigateByUrl(DEFAULT_SIGNED_IN_URL),
        error: (error: unknown) => this.showFailure(error),
      });
  }

  goToLogin(): void {
    void this.router.navigateByUrl(LOGIN_URL);
  }

  private showFailure(error: unknown): void {
    const status = statusOf(error);
    this.ownerExists.set(status === HttpStatus.CONFLICT);
    const seconds = status === HttpStatus.TOO_MANY_REQUESTS ? retryAfterSeconds(error) : null;
    if (seconds !== null) {
      this.showKey(SETUP_CODE_BLOCKED_KEY, { minutes: Math.max(MIN_WAIT_MINUTES, Math.ceil(seconds / SECONDS_PER_MINUTE)) });
      return;
    }
    this.showKey(errorKeyFor(status, SETUP_ERROR_KEYS));
  }

  private showKey(key: string, params: Record<string, number> = {}): void {
    this.errorParams.set(params);
    this.errorKey.set(key);
    this.firstField().focus();
  }
}
