// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The state tabs above the note list: Open, Stepped back and Done with their counts, and All without one. They are toggle
 * buttons in a named group (aria-pressed), so Tab, Enter and Space are all they need. A click emits the tab; the page writes it
 * into the address. The counts are approximate (a separate read from the list).
 * @param state - The tab that is shown
 * @param counts - The counts of the tabs; null while they are not there (no numbers are shown then)
 * @param chosen - Emits the tab that is clicked
 */
import { ChangeDetectionStrategy, Component, input, output } from '@angular/core';
import { TranslateModule } from '@ngx-translate/core';
import { NOTE_STATE_FILTERS } from '../../../../domain/constants/note-state.constants';
import { NoteStateCounts } from '../../../../domain/models/notes/note-state-counts.interface';
import { NoteStateFilter } from '../../../../domain/models/notes/note-state-filter.type';
import { NOTE_STATE_TAB_KEYS } from '../note-state-keys.constants';

@Component({
  selector: 'app-note-state-tabs',
  imports: [TranslateModule],
  templateUrl: './note-state-tabs.component.html',
  styleUrl: './note-state-tabs.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class NoteStateTabsComponent {
  readonly state = input.required<NoteStateFilter>();
  readonly counts = input.required<NoteStateCounts | null>();
  readonly chosen = output<NoteStateFilter>();

  protected readonly states = NOTE_STATE_FILTERS;
  protected readonly labelKeys = NOTE_STATE_TAB_KEYS;

  protected countOf(state: NoteStateFilter): number | null {
    const counts = this.counts();
    if (counts === null) return null;
    if (state === 'Open') return counts.open;
    if (state === 'SteppedBack') return counts.steppedBack;
    return state === 'Done' ? counts.done : null;
  }
}
