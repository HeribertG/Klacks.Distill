// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Opens a dialog with the rules every dialog of Distill follows: its title gives it its accessible name; Esc, the backdrop
 * and a dismiss are refused while the dialog is busy (or while canLeave says no), but always let through once the session
 * has ended (the session interceptor closes every dialog on a 401) or the opener has ended (browser back); and the dialog
 * is dismissed when its opener ends, so it never stays open over the next page and never writes into a page that is gone.
 * @param modal - The NgbModal service
 * @param component - The dialog component
 * @param options - Injector of the opener, title id and the optional rules (see GuardedDialogOptions)
 */
import { DestroyRef, Type } from '@angular/core';
import { NgbModal, NgbModalRef } from '@ng-bootstrap/ng-bootstrap';
import { SessionService } from '../../../application/session/session.service';
import { SessionState } from '../../../domain/models/session/session-state.type';
import { GuardedDialogOptions } from './guarded-dialog-options.interface';

const SESSION_ENDED: SessionState = 'SignedOut';
const STATIC_BACKDROP = 'static';

const reportsBusy = (dialog: unknown): dialog is { busy: () => boolean } =>
  typeof dialog === 'object' && dialog !== null && typeof (dialog as { busy?: unknown }).busy === 'function';

const notBusy = (dialog: unknown): boolean => !reportsBusy(dialog) || !dialog.busy();

export function openGuardedDialog<TDialog>(
  modal: NgbModal,
  component: Type<TDialog>,
  options: GuardedDialogOptions<TDialog>,
): NgbModalRef {
  const session = options.injector.get(SessionService);
  const canLeave = options.canLeave ?? notBusy;
  let ownerEnded = false;
  const ref: NgbModalRef = modal.open(component, {
    injector: options.injector,
    ariaLabelledBy: options.titleId,
    size: options.size,
    backdrop: options.staticBackdrop ? STATIC_BACKDROP : true,
    beforeDismiss: () => ownerEnded || session.state() === SESSION_ENDED || canLeave(ref.componentInstance as TDialog),
  });
  options.configure?.(ref.componentInstance as TDialog);
  const stopWatching = options.injector.get(DestroyRef).onDestroy(() => {
    ownerEnded = true;
    if (options.dismissWhenOwnerEnds ?? true) ref.dismiss();
  });
  ref.result.then(stopWatching, stopWatching);
  return ref;
}
