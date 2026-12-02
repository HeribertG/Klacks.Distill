// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Ends the session in the UI after the API refused a guarded call with 401: marks the session signed out, closes open dialogs and
 * opens the sign-in page with the page the owner was on (the target of a navigation that is still running, else the current URL).
 * Several calls that fail together navigate once: when the session is already signed out, or the sign-in or setup page is open or
 * about to open, nothing navigates. Used by the HTTP interceptor and by the assistant stream, which does not go through HttpClient.
 */
import { inject, Injectable } from '@angular/core';
import { Router } from '@angular/router';
import { NgbModal } from '@ng-bootstrap/ng-bootstrap';
import { LOGIN_URL, RETURN_URL_PARAMETER } from '../../domain/constants/app-paths.constants';
import { isAuthPageUrl, safeReturnUrl } from '../../domain/helpers/return-url.helper';
import { SessionState } from '../../domain/models/session/session-state.type';
import { SessionService } from './session.service';

const SIGNED_OUT: SessionState = 'SignedOut';

@Injectable({ providedIn: 'root' })
export class SessionExpiryService {
  private readonly session = inject(SessionService);
  private readonly router = inject(Router);
  private readonly modal = inject(NgbModal);

  end(): void {
    const alreadySignedOut = this.session.state() === SIGNED_OUT;
    this.session.markSignedOut();
    this.modal.dismissAll();
    const pageUrl = this.currentPageUrl();
    if (!alreadySignedOut && !isAuthPageUrl(pageUrl)) {
      void this.router.navigate([LOGIN_URL], { queryParams: { [RETURN_URL_PARAMETER]: safeReturnUrl(pageUrl) } });
    }
  }

  private currentPageUrl(): string {
    const navigation = this.router.currentNavigation();
    return navigation ? this.router.serializeUrl(navigation.finalUrl ?? navigation.extractedUrl) : this.router.url;
  }
}
