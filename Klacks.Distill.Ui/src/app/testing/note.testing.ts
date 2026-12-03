// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * A complete note of the list for component specs: an open mail note of an IMAP account with the topic "Topic" and no open
 * link, changed by the given fields.
 * @param change - The fields that differ from the default note
 */
import { NoteListItem } from '../domain/models/notes/note-list-item.interface';

export const noteOf = (change: Partial<NoteListItem> = {}): NoteListItem => ({
  messageRefId: 'ref-1',
  sourceAccountId: 'a-1',
  sourceAccountName: 'Privat',
  platform: 'Mail',
  senderName: 'Anna',
  senderAddress: 'anna@example.org',
  subject: 'Subject',
  receivedUtc: '2026-11-26T08:30:00Z',
  topic: 'Topic',
  gist: 'Short',
  expectedAction: null,
  deadline: null,
  importance: 3,
  kind: 'Request',
  reason: 'Because',
  gistKind: 'Summary',
  chatContext: null,
  withoutAi: false,
  openUrl: null,
  state: 'Open',
  stateReason: null,
  doneUtc: null,
  keptOpenUtc: null,
  sourceReadState: 'Unknown',
  sourceReadUtc: null,
  notice: 'None',
  ...change,
});
