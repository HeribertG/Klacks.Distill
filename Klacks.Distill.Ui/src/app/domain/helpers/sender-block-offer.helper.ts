// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * When a note offers "Solche nicht mehr in Distill" and which domain the dialog names: only a note of a mailbox (also a
 * notification mail of LinkedIn or Reddit, whose platform is the service) with a sender address, and never a note whose sender
 * failed the check of the service (a forged mail: its warning must always appear). The domain is the part after the last "@" of
 * the address, in lower case; an address without one has no domain.
 * @param note - The note of the card
 * @param address - The sender address of the note
 */
import { SENDER_ADDRESS_DOMAIN_SEPARATOR, SENDER_BLOCK_FORGED_AUTHENTICITY } from '../constants/sender-block.constants';
import { NoteListItem } from '../models/notes/note-list-item.interface';

export function offersHideSender(note: NoteListItem): boolean {
  return note.fromMailbox === true && note.senderAddress.trim() !== '' && note.serviceAuthenticity !== SENDER_BLOCK_FORGED_AUTHENTICITY;
}

export function senderDomainOf(address: string): string | null {
  const at = address.lastIndexOf(SENDER_ADDRESS_DOMAIN_SEPARATOR);
  const domain = at < 0 ? '' : address.slice(at + 1).trim().toLowerCase();
  return domain === '' ? null : domain;
}
