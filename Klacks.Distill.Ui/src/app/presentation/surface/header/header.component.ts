// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Top bar with the product name, the language switch, the light/dark theme button, the password change and the
 * sign-out. The sign-out asks first, because the API then ends every sign-in of the owner everywhere; only a confirmed
 * sign-out (204) opens the sign-in page, a failed one says that the owner may still be signed in.
 */
import { ChangeDetectionStrategy, Component, inject, Injector, signal } from '@angular/core';
import { Router } from '@angular/router';
import { FontAwesomeModule } from '@fortawesome/angular-fontawesome';
import { faKey, faMoon, faRightFromBracket, faSun } from '@fortawesome/free-solid-svg-icons';
import { NgbModal, NgbTooltip } from '@ng-bootstrap/ng-bootstrap';
import { TranslateModule, TranslateService } from '@ngx-translate/core';
import { finalize } from 'rxjs';
import { LanguageService } from '../../../application/preferences/language.service';
import { ThemeService } from '../../../application/preferences/theme.service';
import { SIGN_OUT_ERROR_KEY } from '../../../application/session/session-error-keys.constants';
import { SessionService } from '../../../application/session/session.service';
import { LOGIN_URL } from '../../../domain/constants/app-paths.constants';
import { UiLanguage } from '../../../domain/models/preferences/ui-language.type';
import { CONFIRM_DIALOG_TITLE_ID } from '../../shared/confirm-dialog/confirm-dialog-title.constants';
import { ConfirmDialogComponent } from '../../shared/confirm-dialog/confirm-dialog.component';
import { openGuardedDialog } from '../../shared/dialog/open-guarded-dialog.helper';
import { ToastService } from '../../toast/toast.service';
import { ChangePasswordDialogComponent } from '../change-password-dialog/change-password-dialog.component';

const CHANGE_PASSWORD_TITLE_ID = 'change-password-title';
const SIGN_OUT_KEY = 'header.sign-out';
const SIGN_OUT_QUESTION_KEY = 'header.sign-out-question';

@Component({
  selector: 'app-header',
  imports: [TranslateModule, NgbTooltip, FontAwesomeModule],
  templateUrl: './header.component.html',
  styleUrl: './header.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class HeaderComponent {
  private readonly languageService = inject(LanguageService);
  private readonly themeService = inject(ThemeService);
  private readonly session = inject(SessionService);
  private readonly modal = inject(NgbModal);
  private readonly injector = inject(Injector);
  private readonly router = inject(Router);
  private readonly toast = inject(ToastService);
  private readonly translate = inject(TranslateService);

  readonly language = this.languageService.language;
  readonly theme = this.themeService.theme;
  readonly signingOut = signal(false);

  readonly faSun = faSun;
  readonly faMoon = faMoon;
  readonly faKey = faKey;
  readonly faRightFromBracket = faRightFromBracket;

  setLanguage(language: UiLanguage): void {
    this.languageService.setLanguage(language);
  }

  toggleTheme(): void {
    this.themeService.toggle();
  }

  openChangePassword(): void {
    openGuardedDialog(this.modal, ChangePasswordDialogComponent, { injector: this.injector, titleId: CHANGE_PASSWORD_TITLE_ID });
  }

  signOut(): void {
    if (this.signingOut()) return;
    this.signingOut.set(true);
    const dialog = openGuardedDialog(this.modal, ConfirmDialogComponent, {
      injector: this.injector,
      titleId: CONFIRM_DIALOG_TITLE_ID,
      configure: (confirm) =>
        confirm.configure({
          titleKey: SIGN_OUT_KEY,
          message: this.translate.instant(SIGN_OUT_QUESTION_KEY),
          confirmKey: SIGN_OUT_KEY,
        }),
    });
    dialog.result.then(
      () => this.sendSignOut(),
      () => this.signingOut.set(false),
    );
  }

  private sendSignOut(): void {
    this.session
      .logout()
      .pipe(finalize(() => this.signingOut.set(false)))
      .subscribe({
        next: () => void this.router.navigateByUrl(LOGIN_URL),
        error: () => this.toast.showError(this.translate.instant(SIGN_OUT_ERROR_KEY)),
      });
  }
}
