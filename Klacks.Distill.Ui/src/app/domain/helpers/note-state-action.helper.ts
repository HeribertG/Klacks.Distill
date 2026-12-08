// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Which actions a note card offers, and whether an action certainly moves the note out of the list that is shown.
 * A done note offers "reopen"; a note Distill took out of Open itself (SteppedBack, listed under Done with the mark "read", "moved" or
 * "deleted") "done" and "keep open"; an open note "done" and "keep open", or "done" and "stop keeping open" when it is kept open
 * (independent of the read state of the source). A note state this UI does not know is treated like an open one. Only the moves
 * that the rule makes certain count as leaving: done out of Open or out of the filter "read, moved or deleted", reopen out of Done (a
 * reopened note whose message was read, moved or deleted is also kept open, so it always goes back to Open), keep open out of Done or
 * out of that filter. Every other change is shown after the reload.
 * @param note - The state and the kept-open time of the note
 * @param state - The state the list asks for (the tab, or SteppedBack while the filter "read, moved or deleted" applies)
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

export function leavesStateTab(state: NoteStateFilter, action: NoteAction): boolean {
  if (action === 'done') return state === 'Open' || state === 'SteppedBack';
  if (action === 'reopen') return state === 'Done';
  if (action === 'keep-open') return state === 'Done' || state === 'SteppedBack';
  return false;
}
