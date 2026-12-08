// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The vault service key of a note, the key the open link carries for the browser extension: a chat note of a platform with a web
 * password login takes that platform's key; a mail note takes its recognised service only when the service verdict is verified
 * and the key is one of the vault's keys, so a forged or ordinary mail never offers its vault login; anything else has none.
 * @param note - The note of the open link
 */
import { VAULT_CHAT_SERVICE_KEYS, VAULT_SERVICE_KEYS, VAULT_TRUSTED_AUTHENTICITY } from '../constants/vault.constants';
import { NoteListItem } from '../models/notes/note-list-item.interface';

export function vaultServiceKeyOf(note: NoteListItem): string | null {
  const chatKey = VAULT_CHAT_SERVICE_KEYS.get(note.platform);
  if (chatKey !== undefined) return chatKey;
  const key = note.serviceKey;
  return note.serviceAuthenticity === VAULT_TRUSTED_AUTHENTICITY && typeof key === 'string' && VAULT_SERVICE_KEYS.includes(key) ? key : null;
}
