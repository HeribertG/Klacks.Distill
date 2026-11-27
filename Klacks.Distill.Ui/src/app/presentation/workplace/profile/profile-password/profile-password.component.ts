// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Tile of the profile page that opens the password change dialog. The dialog keeps its rules (openGuardedDialog): it
 * cannot be closed while the change runs, it is closed by the session interceptor on a 401, and it closes when the
 * profile page ends.
 */
import { ChangeDetectionStrategy, Component, inject, Injector } from '@angular/core';
import { NgbModal } from '@ng-bootstrap/ng-bootstrap';
import { TranslateModule } from '@ngx-translate/core';
import { openGuardedDialog } from '../../../shared/dialog/open-guarded-dialog.helper';
import { CHANGE_PASSWORD_TITLE_ID } from '../../../surface/change-password-dialog/change-password-dialog-title.constants';
import { ChangePasswordDialogComponent } from '../../../surface/change-password-dialog/change-password-dialog.component';

@Component({
  selector: 'app-profile-password',
  imports: [TranslateModule],
  templateUrl: './profile-password.component.html',
  styleUrl: './profile-password.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ProfilePasswordComponent {
  private readonly modal = inject(NgbModal);
  private readonly injector = inject(Injector);

  openChangePassword(): void {
    openGuardedDialog(this.modal, ChangePasswordDialogComponent, { injector: this.injector, titleId: CHANGE_PASSWORD_TITLE_ID });
  }
}
