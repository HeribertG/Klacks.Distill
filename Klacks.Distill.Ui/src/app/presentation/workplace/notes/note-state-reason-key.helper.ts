// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The i18n key of the reason badge of a note, or null when it shows none. "Read in the source" names the source (mailbox,
 * Slack, Telegram); a platform this UI does not name gets "read in the original". A reason this UI does not know shows no badge,
 * never its raw value.
 * @param note - The reason and the platform of the note
 */
import { NoteListItem } from '../../../domain/models/notes/note-list-item.interface';
import { NOTE_STATE_REASON_KEYS, READ_IN_SOURCE_FALLBACK_KEY, READ_IN_SOURCE_KEYS } from './note-state-keys.constants';

export function noteStateReasonKey(note: Pick<NoteListItem, 'stateReason' | 'platform'>): string | null {
  const reason = note.stateReason;
  if (reason === null) return null;
  if (reason === 'ReadInSource') {
    return Object.hasOwn(READ_IN_SOURCE_KEYS, note.platform) ? READ_IN_SOURCE_KEYS[note.platform] : READ_IN_SOURCE_FALLBACK_KEY;
  }
  return Object.hasOwn(NOTE_STATE_REASON_KEYS, reason) ? NOTE_STATE_REASON_KEYS[reason] : null;
}
