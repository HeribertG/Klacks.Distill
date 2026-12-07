// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Top bar with the Distill logo, a link to the dashboard (named "Distill – Übersicht" for screen readers, "Übersicht" as tooltip), the search of the shown page, the bell with the open notifications (before the sign-out) and the sign-out (the sister product's sign-out icon, named for screen readers); theme, language and the password change
 * live on the profile page. The sign-out asks first, because the API then ends every sign-in of the owner everywhere;
 * only a confirmed sign-out (204) opens the sign-in page, a failed one says that the owner may still be signed in. The
 * question dialog is loaded when the sign-out is clicked, so it stays out of the initial bundle; when it cannot be loaded,
 * the same "may still be signed in" error shows, and when the header ends before it is loaded, no dialog opens.
 * In the middle sits the search of the shown page, only when its route names one (route data "search"); its field is
 * loaded right after the first render (@defer). The term lives in the query parameter "q" of the page, so the page reads
 * it from its route and reload and back keep it. Typing writes the trimmed term into the address after the debounce,
 * Enter or the button at once, replacing the history entry. The field follows the address and is emptied when another
 * page opens; each searched page gets its own input, so a term still waiting for its debounce ends with the page it was
 * typed on. Next to the search sits the header slot (HeaderSlotService): a template of the shown page, such as the
 * filter menu of the notes page.
 */
import { NgTemplateOutlet } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, DestroyRef, inject, Injector, signal, Type } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { NavigationEnd, Route, Router, RouterLink } from '@angular/router';
import { NgbModal, NgbTooltip } from '@ng-bootstrap/ng-bootstrap';
import { TranslateModule, TranslateService } from '@ngx-translate/core';
import { filter, finalize, from } from 'rxjs';
import { SIGN_OUT_ERROR_KEY } from '../../../application/session/session-error-keys.constants';
import { SessionService } from '../../../application/session/session.service';
import { AppPaths, LOGIN_URL } from '../../../domain/constants/app-paths.constants';
import { SEARCH_MAX_LENGTH, SEARCH_QUERY_PARAMETER } from '../../../domain/constants/search.constants';
import { normalizeSearchText } from '../../../domain/helpers/search-text.helper';
import { CONFIRM_DIALOG_TITLE_ID } from '../../shared/confirm-dialog/confirm-dialog-title.constants';
import type { ConfirmDialogComponent } from '../../shared/confirm-dialog/confirm-dialog.component';
import { openGuardedDialog } from '../../shared/dialog/open-guarded-dialog.helper';
import { IconLogoComponent } from '../../icons/icon-logo.component';
import { IconSignOutComponent } from '../../icons/icon-sign-out.component';
import { SearchInputComponent } from '../../shared/search-input/search-input.component';
import { ToastService } from '../../toast/toast.service';
import { HEADER_SEARCH_ROUTE_DATA } from './header-search.constants';
import { HeaderSearch } from './header-search.interface';
import { HeaderSlotService } from './header-slot.service';
import { NotificationBellComponent } from './notification-bell.component';

const SIGN_OUT_KEY = 'header.sign-out';
const SIGN_OUT_QUESTION_KEY = 'header.sign-out-question';

@Component({
  selector: 'app-header',
  imports: [TranslateModule, NgbTooltip, RouterLink, NgTemplateOutlet, SearchInputComponent, IconLogoComponent, IconSignOutComponent, NotificationBellComponent],
  templateUrl: './header.component.html',
  styleUrl: './header.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class HeaderComponent {
  private readonly session = inject(SessionService);
  private readonly modal = inject(NgbModal);
  private readonly injector = inject(Injector);
  private readonly destroyRef = inject(DestroyRef);
  private readonly router = inject(Router);
  private readonly toast = inject(ToastService);
  private readonly translate = inject(TranslateService);

  protected readonly slot = inject(HeaderSlotService);

  protected readonly dashboardUrl = `/${AppPaths.DASHBOARD}`;
  readonly signingOut = signal(false);
  readonly search = signal<HeaderSearch | null>(null);
  readonly searchOfPage = computed(() => {
    const search = this.search();
    return search ? [search] : [];
  });
  readonly searchTerm = signal('');
  readonly searchMaxLength = SEARCH_MAX_LENGTH;
  private searchedPage: Route | null = null;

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

  signOut(): void {
    if (this.signingOut()) return;
    this.signingOut.set(true);
    from(import('../../shared/confirm-dialog/confirm-dialog.component'))
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: ({ ConfirmDialogComponent }) => this.askSignOut(ConfirmDialogComponent),
        error: () => {
          this.signingOut.set(false);
          this.toast.showError(this.translate.instant(SIGN_OUT_ERROR_KEY));
        },
      });
  }

  private askSignOut(dialogType: Type<ConfirmDialogComponent>): void {
    const dialog = openGuardedDialog(this.modal, dialogType, {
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
