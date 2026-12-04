// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Opens the dialog with the licence texts of the third-party components, with the rules of every Distill dialog.
 * @param modal - The NgbModal service
 * @param injector - The injector of the opener
 */
import { Injector } from '@angular/core';
import { NgbModal, NgbModalRef } from '@ng-bootstrap/ng-bootstrap';
import { openGuardedDialog } from '../dialog/open-guarded-dialog.helper';
import { ThirdPartyLicencesDialogComponent } from './third-party-licences-dialog.component';
import { THIRD_PARTY_LICENCES_TITLE_ID } from './third-party-licences-dialog.constants';

const LARGE_DIALOG = 'lg';

export function openThirdPartyLicences(modal: NgbModal, injector: Injector): NgbModalRef {
  return openGuardedDialog(modal, ThirdPartyLicencesDialogComponent, {
    injector,
    titleId: THIRD_PARTY_LICENCES_TITLE_ID,
    size: LARGE_DIALOG,
  });
}
