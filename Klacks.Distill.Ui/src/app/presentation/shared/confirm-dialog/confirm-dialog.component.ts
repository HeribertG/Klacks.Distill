// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Modal body that asks the user to confirm a destructive action. Open it with openGuardedDialog (title id
 * CONFIRM_DIALOG_TITLE_ID) and call configure(); the dialog closes with true on confirm and is dismissed on cancel.
 * @param titleKey - Translation key of the title
 * @param message - Already translated text of the question
 * @param confirmKey - Translation key of the confirm button
 */
import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FontAwesomeModule } from '@fortawesome/angular-fontawesome';
import { faTriangleExclamation } from '@fortawesome/free-solid-svg-icons';
import { NgbActiveModal } from '@ng-bootstrap/ng-bootstrap';
import { TranslateModule } from '@ngx-translate/core';
import { ConfirmDialogOptions } from './confirm-dialog-options.interface';

@Component({
  selector: 'app-confirm-dialog',
  templateUrl: './confirm-dialog.component.html',
  styleUrl: './confirm-dialog.component.scss',
  imports: [TranslateModule, FontAwesomeModule],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ConfirmDialogComponent {
  readonly activeModal = inject(NgbActiveModal);

  readonly titleKey = signal('common.delete');
  readonly message = signal('');
  readonly confirmKey = signal('common.delete');

  readonly faTriangleExclamation = faTriangleExclamation;

  configure(options: ConfirmDialogOptions): void {
    this.titleKey.set(options.titleKey);
    this.message.set(options.message);
    this.confirmKey.set(options.confirmKey);
  }
}
