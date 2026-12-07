// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The i18n key of the reason badge of a note, or null when it shows none. "Read in the source" names the source (mailbox,
 * Slack, Telegram); a platform this UI does not name gets "read in the original". A note held open by a task or a deadline says
 * "no longer in the inbox" instead of "read" when its mail was moved or deleted. A reason this UI does not know shows no badge,
 * never its raw value.
 * @param note - The reason, the platform and the read state in the source of the note
 */
import { NoteListItem } from '../../../domain/models/notes/note-list-item.interface';
import { HELD_WHEN_GONE_KEYS, NOTE_STATE_REASON_KEYS, READ_IN_SOURCE_FALLBACK_KEY, READ_IN_SOURCE_KEYS } from './note-state-keys.constants';

const GONE_STATE: NoteListItem['sourceReadState'] = 'Gone';

export function noteStateReasonKey(note: Pick<NoteListItem, 'stateReason' | 'platform' | 'sourceReadState'>): string | null {
  const reason = note.stateReason;
  if (reason === null) return null;
  if (reason === 'ReadInSource') {
    return Object.hasOwn(READ_IN_SOURCE_KEYS, note.platform) ? READ_IN_SOURCE_KEYS[note.platform] : READ_IN_SOURCE_FALLBACK_KEY;
  }
  if (note.sourceReadState === GONE_STATE && Object.hasOwn(HELD_WHEN_GONE_KEYS, reason)) return HELD_WHEN_GONE_KEYS[reason] ?? null;
  return Object.hasOwn(NOTE_STATE_REASON_KEYS, reason) ? NOTE_STATE_REASON_KEYS[reason] : null;
}
