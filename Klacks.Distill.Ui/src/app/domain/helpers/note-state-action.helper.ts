// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Which actions a note card offers, and whether an action certainly moves the note out of the tab that is shown.
 * A done note offers "reopen"; a stepped-back note "done" and "keep open"; an open note "done" and "keep open", or "done"
 * and "stop keeping open" when it is kept open (independent of the read state of the source). A note state this UI does
 * not know is treated like an open one. Only the three moves that the rule makes certain count as leaving: done out of
 * Open or Stepped back, reopen out of Done, keep open out of Stepped back. Every other change is shown after the reload.
 * @param note - The state and the kept-open time of the note
 * @param tab - The state tab that is shown
 * @param action - The action the owner chose
 */
import { NoteAction } from '../models/notes/note-action.type';
import { NoteListItem } from '../models/notes/note-list-item.interface';
import { NoteStateFilter } from '../models/notes/note-state-filter.type';

const DONE_OR_RELEASE: readonly NoteAction[] = ['done', 'release'];
const DONE_OR_KEEP_OPEN: readonly NoteAction[] = ['done', 'keep-open'];
const REOPEN_ONLY: readonly NoteAction[] = ['reopen'];

export function noteActionsFor(note: Pick<NoteListItem, 'state' | 'keptOpenUtc'>): readonly NoteAction[] {
  if (note.state === 'Done') return REOPEN_ONLY;
  if (note.state === 'SteppedBack') return DONE_OR_KEEP_OPEN;
  return note.keptOpenUtc === null ? DONE_OR_KEEP_OPEN : DONE_OR_RELEASE;
}

export function leavesStateTab(tab: NoteStateFilter, action: NoteAction): boolean {
  if (action === 'done') return tab === 'Open' || tab === 'SteppedBack';
  if (action === 'reopen') return tab === 'Done';
  if (action === 'keep-open') return tab === 'SteppedBack';
  return false;
}
