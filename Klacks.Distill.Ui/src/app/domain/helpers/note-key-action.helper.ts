// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Which state action a key command of a note card stands for, always one the card itself offers (noteActionsFor), so a key never
 * does more than its button. "done" is done; "reopen" brings the note back to Open: reopen on a done note, keep open on a note
 * Distill took out of Open itself (read, moved or deleted), nothing on an open note; "pin" is keep open or stop keeping open,
 * nothing on a done note. Null when the card offers no such action.
 * @param note - The state and the kept-open time of the note
 * @param command - The key command
 */
import { NoteAction } from '../models/notes/note-action.type';
import { NoteListItem } from '../models/notes/note-list-item.interface';
import { NoteStateKeyCommand } from '../models/notes/note-state-key-command.type';
import { noteActionsFor } from './note-state-action.helper';

const COMMAND_ACTIONS: Readonly<Record<NoteStateKeyCommand, readonly NoteAction[]>> = {
  done: ['done'],
  reopen: ['reopen'],
  pin: ['keep-open', 'release'],
};
const STEPPED_BACK_REOPEN: readonly NoteAction[] = ['keep-open'];

export function noteActionForKey(note: Pick<NoteListItem, 'state' | 'keptOpenUtc'>, command: NoteStateKeyCommand): NoteAction | null {
  const offered = noteActionsFor(note);
  const wanted = command === 'reopen' && note.state === 'SteppedBack' ? STEPPED_BACK_REOPEN : COMMAND_ACTIONS[command];
  return offered.find((action) => wanted.includes(action)) ?? null;
}
