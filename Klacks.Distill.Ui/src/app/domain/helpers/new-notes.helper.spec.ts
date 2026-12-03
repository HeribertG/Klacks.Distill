// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { NoteListItem } from '../models/notes/note-list-item.interface';
import { PagedList } from '../models/shared/paged-list.interface';
import { NewNotesSummary } from '../models/dashboard/new-notes-summary.interface';
import { newNotesOf, summarizeNewNotes } from './new-notes.helper';

const note = (id: string, receivedUtc: string, importance = 3): NoteListItem => ({
  messageRefId: id,
  sourceAccountId: 'a-1',
  sourceAccountName: 'Privat',
  platform: 'Mail',
  senderName: 'Anna',
  senderAddress: 'anna@example.org',
  subject: 'Betreff',
  receivedUtc,
  topic: `Topic ${id}`,
  gist: 'Kurz',
  expectedAction: null,
  deadline: null,
  importance,
  kind: 'Request',
  reason: 'Weil',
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
});

const page = (items: NoteListItem[], totalCount = items.length): PagedList<NoteListItem> => ({ items, totalCount, page: 1, pageSize: 100 });
const MARK = Date.UTC(2026, 10, 28, 8, 0);
const summarize = (listed: PagedList<NoteListItem>): NewNotesSummary => summarizeNewNotes(listed, newNotesOf(listed, MARK));

describe('summarizeNewNotes', () => {
  it('counts only the notes received after the mark', () => {
    const summary = summarize(
      page([
        note('a', '2026-11-28T10:00:00Z', 5),
        note('b', '2026-11-28T09:00:00Z', 4),
        note('c', '2026-11-28T08:30:00Z', 2),
        note('d', '2026-11-28T08:00:00Z', 5),
        note('e', '2026-11-27T20:00:00Z', 5),
      ]),
    );

    expect(summary.count).toBe(3);
    expect(summary.more).toBe(false);
  });

  it('lists the five most important new notes, the newer first among equal importance', () => {
    const summary = summarize(
      page([
        note('n1', '2026-11-28T15:00:00Z', 2),
        note('n2', '2026-11-28T14:00:00Z', 5),
        note('n3', '2026-11-28T13:00:00Z', 3),
        note('n4', '2026-11-28T12:00:00Z', 5),
        note('n5', '2026-11-28T11:00:00Z', 4),
        note('n6', '2026-11-28T10:00:00Z', 1),
        note('n7', '2026-11-28T09:00:00Z', 3),
        note('old', '2026-11-27T09:00:00Z', 5),
      ]),
    );

    expect(summary.top.map((item) => item.messageRefId)).toEqual(['n2', 'n4', 'n5', 'n3', 'n7']);
  });

  it('says "more" only when every listed note is new and the API has more', () => {
    const allNew = Array.from({ length: 100 }, (_, index) => note(`x${index}`, '2026-11-28T09:00:00Z'));

    expect(summarize(page(allNew, 250))).toMatchObject({ count: 100, more: true });
    expect(summarize(page(allNew, 100))).toMatchObject({ count: 100, more: false });
    expect(summarize(page([...allNew.slice(0, 99), note('old', '2026-11-27T09:00:00Z')], 250))).toMatchObject({
      count: 99,
      more: false,
    });
  });

  it('has nothing new for an empty list or a note with an unreadable time', () => {
    expect(summarize(page([]))).toEqual({ count: 0, more: false, top: [] });
    expect(summarize(page([note('bad', 'not a time', 5)], 7)).count).toBe(0);
  });
});

describe('newNotesOf', () => {
  it('keeps the notes received after the mark, in the order of the page', () => {
    const fresh = newNotesOf(
      page([note('a', '2026-11-28T10:00:00Z'), note('b', '2026-11-28T08:00:00Z'), note('c', '2026-11-28T09:00:00Z')]),
      MARK,
    );

    expect(fresh.map((item) => item.messageRefId)).toEqual(['a', 'c']);
  });
});
