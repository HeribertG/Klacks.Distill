// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The i18n key of the reason badge of a note, or null when it shows none. A note Distill took out of Open itself carries the
 * short mark "read" (read in its source, the same word for every source), "moved" (left the inbox, maybe unread, and was not
 * found in the trash) or "deleted" (found in the mailbox's trash), or "answered" (the owner replied to the mail); an answered note the answered switch
 * keeps open says "answered, task open". A note held open by a task or a deadline says "no longer in the
 * inbox" instead of "read" when its mail was moved; a deleted mail never holds a note open. A reason this UI does not know shows no badge, never its raw value.
 * @param note - The reason and the read state in the source of the note
 */
import { NoteListItem } from '../../../domain/models/notes/note-list-item.interface';
import { HELD_WHEN_GONE_KEYS, NOTE_STATE_REASON_KEYS } from './note-state-keys.constants';

const GONE_STATE: NoteListItem['sourceReadState'] = 'Gone';

export function noteStateReasonKey(note: Pick<NoteListItem, 'stateReason' | 'sourceReadState'>): string | null {
  const reason = note.stateReason;
  if (reason === null) return null;
  if (note.sourceReadState === GONE_STATE && Object.hasOwn(HELD_WHEN_GONE_KEYS, reason)) return HELD_WHEN_GONE_KEYS[reason] ?? null;
  return Object.hasOwn(NOTE_STATE_REASON_KEYS, reason) ? NOTE_STATE_REASON_KEYS[reason] : null;
}
