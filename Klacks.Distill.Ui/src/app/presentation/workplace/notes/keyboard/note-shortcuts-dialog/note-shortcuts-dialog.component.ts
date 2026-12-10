// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The small overlay of the notes page that lists its keyboard shortcuts (opened with "?"). Open it with openGuardedDialog (title
 * id NOTE_SHORTCUTS_DIALOG_TITLE_ID); Esc and the close button close it, and the focus goes back to where it was.
 */
import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { NgbActiveModal } from '@ng-bootstrap/ng-bootstrap';
import { TranslateModule } from '@ngx-translate/core';
import { NOTE_SHORTCUT_ROWS, NOTE_SHORTCUTS_DIALOG_TITLE_ID } from '../note-shortcut-keys.constants';

@Component({
  selector: 'app-note-shortcuts-dialog',
  imports: [TranslateModule],
  templateUrl: './note-shortcuts-dialog.component.html',
  styleUrl: './note-shortcuts-dialog.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class NoteShortcutsDialogComponent {
  protected readonly activeModal = inject(NgbActiveModal);
  protected readonly rows = NOTE_SHORTCUT_ROWS;
  protected readonly titleId = NOTE_SHORTCUTS_DIALOG_TITLE_ID;
}
