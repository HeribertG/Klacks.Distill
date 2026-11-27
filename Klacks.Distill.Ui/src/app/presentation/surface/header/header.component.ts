// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Top bar with the product name, the language switch, the light/dark theme button, the password change and the
 * sign-out. The sign-out asks first, because the API then ends every sign-in of the owner everywhere; only a confirmed
 * sign-out (204) opens the sign-in page, a failed one says that the owner may still be signed in.
 * In the middle sits the search of the shown page, only when its route names one (route data "search"): the term lives
 * in the query parameter "q" of the page, so the page reads it from its route and reload and back keep it. Typing
 * writes the trimmed term into the address after the debounce, Enter or the button at once, replacing the history
 * entry. The field follows the address and is emptied when another page opens; each searched page gets its own input,
 * so a term still waiting for its debounce ends with the page it was typed on.
 */
import { ChangeDetectionStrategy, Component, computed, inject, Injector, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { NavigationEnd, Route, Router } from '@angular/router';
import { FontAwesomeModule } from '@fortawesome/angular-fontawesome';
import { faKey, faMoon, faRightFromBracket, faSun } from '@fortawesome/free-solid-svg-icons';
import { NgbModal, NgbTooltip } from '@ng-bootstrap/ng-bootstrap';
import { TranslateModule, TranslateService } from '@ngx-translate/core';
import { filter, finalize } from 'rxjs';
import { LanguageService } from '../../../application/preferences/language.service';
import { ThemeService } from '../../../application/preferences/theme.service';
import { SIGN_OUT_ERROR_KEY } from '../../../application/session/session-error-keys.constants';
import { SessionService } from '../../../application/session/session.service';
import { LOGIN_URL } from '../../../domain/constants/app-paths.constants';
import { SEARCH_MAX_LENGTH, SEARCH_QUERY_PARAMETER } from '../../../domain/constants/search.constants';
import { normalizeSearchText } from '../../../domain/helpers/search-text.helper';
import { UiLanguage } from '../../../domain/models/preferences/ui-language.type';
import { CONFIRM_DIALOG_TITLE_ID } from '../../shared/confirm-dialog/confirm-dialog-title.constants';
import { ConfirmDialogComponent } from '../../shared/confirm-dialog/confirm-dialog.component';
import { openGuardedDialog } from '../../shared/dialog/open-guarded-dialog.helper';
import { SearchInputComponent } from '../../shared/search-input/search-input.component';
import { ToastService } from '../../toast/toast.service';
import { ChangePasswordDialogComponent } from '../change-password-dialog/change-password-dialog.component';
import { HEADER_SEARCH_ROUTE_DATA } from './header-search.constants';
import { HeaderSearch } from './header-search.interface';

const CHANGE_PASSWORD_TITLE_ID = 'change-password-title';
const SIGN_OUT_KEY = 'header.sign-out';
const SIGN_OUT_QUESTION_KEY = 'header.sign-out-question';

@Component({
  selector: 'app-header',
  imports: [TranslateModule, NgbTooltip, FontAwesomeModule, SearchInputComponent],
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
  readonly search = signal<HeaderSearch | null>(null);
  readonly searchOfPage = computed(() => {
    const search = this.search();
    return search ? [search] : [];
  });
  readonly searchTerm = signal('');
  readonly searchMaxLength = SEARCH_MAX_LENGTH;
  private searchedPage: Route | null = null;

  readonly faSun = faSun;
  readonly faMoon = faMoon;
  readonly faKey = faKey;
  readonly faRightFromBracket = faRightFromBracket;

  constructor() {
    this.router.events
      .pipe(
        filter((event) => event instanceof NavigationEnd),
        takeUntilDestroyed(),
      )
      .subscribe(() => this.followRoute());
    this.followRoute();
  }

  applySearch(term: string): void {
    this.searchTerm.set(term);
    const trimmed = normalizeSearchText(term);
    void this.router.navigate([], {
      queryParams: { [SEARCH_QUERY_PARAMETER]: trimmed || null },
      queryParamsHandling: 'merge',
      replaceUrl: true,
    });
  }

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

  private followRoute(): void {
    let route = this.router.routerState.snapshot.root;
    while (route.firstChild) route = route.firstChild;
    const term = route.queryParamMap.get(SEARCH_QUERY_PARAMETER) ?? '';
    const samePage = route.routeConfig === this.searchedPage;
    this.searchedPage = route.routeConfig;
    this.search.set((route.data[HEADER_SEARCH_ROUTE_DATA] as HeaderSearch | undefined) ?? null);
    if (!samePage || normalizeSearchText(this.searchTerm()) !== term) this.searchTerm.set(term);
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
