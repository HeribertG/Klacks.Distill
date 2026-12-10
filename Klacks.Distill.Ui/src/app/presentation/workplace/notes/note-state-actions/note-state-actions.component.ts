// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The state commands of one note card, as icons in the top right of its header (commands are icons with a tooltip, never text
 * buttons): a pin for "keep open" (outline) and "stop keeping open" (filled, the note is kept open), then a check mark in a
 * circle for "done" (outline, grey, green on hover) and "reopen" (filled green, the note is done). Which ones a note offers is
 * decided by noteActionsFor. Each is a real button whose accessible name carries the topic; its tooltip names the action, and
 * each names its key (done E, reopen R, keep open and stop keeping open P; see the keys of the card list). A click emits the action;
 * the page sends it.
 * @param note - The note of the card
 * @param busy - True while an action of this note is in flight: the commands are then aria-disabled and ignore a click, but
 * stay focusable, so the focus is not lost
 * @param acted - Emits the chosen action
 */
import { ChangeDetectionStrategy, Component, computed, input, output } from '@angular/core';
import { TranslateModule } from '@ngx-translate/core';
import { NOTE_RETENTION_DAYS } from '../../../../domain/constants/note-state.constants';
import { noteActionsFor } from '../../../../domain/helpers/note-state-action.helper';
import { NoteAction } from '../../../../domain/models/notes/note-action.type';
import { NoteListItem } from '../../../../domain/models/notes/note-list-item.interface';
import { IconCheckCircleComponent } from '../../../icons/icon-check-circle.component';
import { IconPinComponent } from '../../../icons/icon-pin.component';
import { NOTE_ACTION_SHORTCUT_KEYS } from '../keyboard/note-shortcut-keys.constants';
import { NOTE_ACTION_LABEL_KEYS, NOTE_ACTION_TITLE_KEYS } from '../note-state-keys.constants';

const PIN_ACTIONS: ReadonlySet<NoteAction> = new Set<NoteAction>(['keep-open', 'release']);
const FILLED_ACTIONS: ReadonlySet<NoteAction> = new Set<NoteAction>(['release', 'reopen']);
const COMMAND_ICON_SIZE = 22;

@Component({
  selector: 'app-note-state-actions',
  imports: [TranslateModule, IconCheckCircleComponent, IconPinComponent],
  templateUrl: './note-state-actions.component.html',
  styleUrl: './note-state-actions.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class NoteStateActionsComponent {
  readonly note = input.required<NoteListItem>();
  readonly busy = input(false);
  readonly acted = output<NoteAction>();

  protected readonly actions = computed(() => {
    const offered = noteActionsFor(this.note());
    return [...offered.filter((action) => PIN_ACTIONS.has(action)), ...offered.filter((action) => !PIN_ACTIONS.has(action))];
  });
  protected readonly titleKeys = NOTE_ACTION_TITLE_KEYS;
  protected readonly retentionParams = { days: NOTE_RETENTION_DAYS };
  protected readonly labelKeys = NOTE_ACTION_LABEL_KEYS;
  protected readonly shortcutKeys = NOTE_ACTION_SHORTCUT_KEYS;
  protected readonly iconSize = COMMAND_ICON_SIZE;

  protected choose(action: NoteAction): void {
    if (!this.busy()) this.acted.emit(action);
  }

  protected isPin(action: NoteAction): boolean {
    return PIN_ACTIONS.has(action);
  }

  protected isFilled(action: NoteAction): boolean {
    return FILLED_ACTIONS.has(action);
  }
}
