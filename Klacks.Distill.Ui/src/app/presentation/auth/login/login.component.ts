// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Sign-in page: one password field (the installation has one owner account). On success it opens the requested page;
 * every refusal is shown by its status code only (wrong password, locked with the wait time, no owner yet). The password
 * field is emptied when the request is sent, whatever the answer. When the API did not answer the state request, the
 * page says so and offers to ask again.
 * @param returnUrl - Query parameter: the page to open after sign-in (accepted only inside the app)
 */
import { ChangeDetectionStrategy, Component, inject, input, signal, viewChild } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { TranslateModule } from '@ngx-translate/core';
import { finalize } from 'rxjs';
import { EMPTY_PASSWORD_KEY, LOCKED_WITH_WAIT_KEY, LOGIN_ERROR_KEYS } from '../../../application/session/session-error-keys.constants';
import { SessionService } from '../../../application/session/session.service';
import { AppPaths, SETUP_URL } from '../../../domain/constants/app-paths.constants';
import { LICENCE_NAME } from '../../../domain/constants/source-code.constants';
import { HttpStatus } from '../../../domain/constants/http-status.constants';
import { SECONDS_PER_MINUTE } from '../../../domain/constants/time.constants';
import { errorKeyFor } from '../../../domain/helpers/error-key.helper';
import { statusOf } from '../../../application/shared/http-status.helper';
import { retryAfterSeconds } from '../../../application/shared/retry-after.helper';
import { safeReturnUrl } from '../../../domain/helpers/return-url.helper';
import { PasswordInputComponent } from '../../shared/password-input/password-input.component';
import { UsernameHintComponent } from '../../shared/username-hint/username-hint.component';

const MIN_WAIT_MINUTES = 1;

@Component({
  selector: 'app-login',
  imports: [TranslateModule, RouterLink, PasswordInputComponent, UsernameHintComponent],
  templateUrl: './login.component.html',
  styleUrl: './login.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class LoginComponent {
  private readonly session = inject(SessionService);
  private readonly router = inject(Router);
  private readonly passwordField = viewChild.required(PasswordInputComponent);

  readonly licence = LICENCE_NAME;
  readonly licencePath = `/${AppPaths.LICENCE}`;
  readonly returnUrl = input<string | undefined>(undefined);
  readonly password = signal('');
  readonly busy = signal(false);
  readonly errorKey = signal<string | null>(null);
  readonly errorParams = signal<Record<string, number>>({});
  readonly unreachable = this.session.checkFailed;
  readonly maxLength = this.session.passwordMaxLength;

  submit(event: Event): void {
    event.preventDefault();
    if (this.busy()) return;
    const password = this.password();
    this.password.set('');
    if (password.length === 0) {
      this.showKey(EMPTY_PASSWORD_KEY);
      return;
    }
    this.busy.set(true);
    this.errorKey.set(null);
    this.session
      .login(password)
      .pipe(finalize(() => this.busy.set(false)))
      .subscribe({
        next: () => void this.router.navigateByUrl(safeReturnUrl(this.returnUrl())),
        error: (error: unknown) => this.showFailure(error),
      });
  }

  retryConnection(): void {
    this.session.refresh().subscribe((state) => {
      if (state === 'SetupRequired') void this.router.navigateByUrl(SETUP_URL);
      if (state === 'SignedIn') void this.router.navigateByUrl(safeReturnUrl(this.returnUrl()));
    });
  }

  private showFailure(error: unknown): void {
    const status = statusOf(error);
    if (status === HttpStatus.CONFLICT) {
      void this.router.navigateByUrl(SETUP_URL);
      return;
    }
    const seconds = status === HttpStatus.TOO_MANY_REQUESTS ? retryAfterSeconds(error) : null;
    if (seconds !== null) {
      this.showKey(LOCKED_WITH_WAIT_KEY, { minutes: Math.max(MIN_WAIT_MINUTES, Math.ceil(seconds / SECONDS_PER_MINUTE)) });
      return;
    }
    this.showKey(errorKeyFor(status, LOGIN_ERROR_KEYS));
  }

  private showKey(key: string, params: Record<string, number> = {}): void {
    this.errorParams.set(params);
    this.errorKey.set(key);
    this.passwordField().focus();
  }
}
