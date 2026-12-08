// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The browser-side check of a verified service mail's entry page, the second check after the API's: the address the API sent in
 * serviceEntryUrl only when the mail's service verdict is verified, the API named the service (serviceName, shown on the link), the
 * address is an absolute https address and its host is exactly the entry host of the mail's service in the own table; the address
 * as the check normalises it, otherwise null. A forged or ordinary mail never gets a service link.
 * @param note - The note from the list
 */
import { SERVICE_ENTRY_HOSTS } from '../constants/service-entry-hosts.constants';
import { VAULT_TRUSTED_AUTHENTICITY } from '../constants/vault.constants';
import { NoteListItem } from '../models/notes/note-list-item.interface';
import { safeHttpsUrl } from './safe-https-url.helper';

export function serviceEntryLink(note: NoteListItem): string | null {
  const { serviceKey, serviceName, serviceEntryUrl } = note;
  if (note.serviceAuthenticity !== VAULT_TRUSTED_AUTHENTICITY || !serviceName) return null;
  if (typeof serviceKey !== 'string' || typeof serviceEntryUrl !== 'string') return null;
  const host = SERVICE_ENTRY_HOSTS.get(serviceKey);
  return host === undefined ? null : safeHttpsUrl(serviceEntryUrl, [host]);
}
