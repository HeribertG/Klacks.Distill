// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Opens the step-up dialog once for every protected change that the API refused for a stale sign-in, and answers whether the
 * owner confirmed it. The dialog code is loaded when a refusal needs it, so it stays out of the initial bundle; when it
 * cannot be loaded or opened, the answer is "not confirmed". Several refusals at the same time (also while the code is
 * still loading) share one dialog and one answer. The dialog follows the rules of
 * openGuardedDialog (no close while its request runs, always once the session has ended); it belongs to no page, so it is not
 * dismissed when a page ends. passkeyOnly opens it with the passkey as the only way (a refusal that only a passkey can answer); a
 * refusal that arrives while a dialog is open shares that dialog, and a second refusal after the wrong kind of confirmation is passed on.
 */
import { inject, Injectable, Injector } from '@angular/core';
import { NgbModal } from '@ng-bootstrap/ng-bootstrap';
import { from, Observable } from 'rxjs';
import { openGuardedDialog } from '../dialog/open-guarded-dialog.helper';

const TITLE_ID = 'step-up-title';

@Injectable({ providedIn: 'root' })
export class StepUpDialogService {
  private readonly modal = inject(NgbModal);
  private readonly injector = inject(Injector);
  private pending: Observable<boolean> | null = null;

  confirm(passkeyOnly = false): Observable<boolean> {
    if (this.pending === null) {
      const answer = import('./step-up-dialog.component')
        .then(
          ({ StepUpDialogComponent }) =>
            openGuardedDialog(this.modal, StepUpDialogComponent, {
              injector: this.injector,
              titleId: TITLE_ID,
              staticBackdrop: true,
              dismissWhenOwnerEnds: false,
              configure: (dialog) => dialog.passkeyOnly.set(passkeyOnly),
            }).result,
        )
        .then(
          () => true,
          () => false,
        );
      void answer.then(() => (this.pending = null));
      this.pending = from(answer);
    }
    return this.pending;
  }
}