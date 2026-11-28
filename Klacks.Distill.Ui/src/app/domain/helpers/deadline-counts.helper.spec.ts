// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { NoteListItem } from '../models/notes/note-list-item.interface';
import { PagedList } from '../models/shared/paged-list.interface';
import { countDeadlines } from './deadline-counts.helper';

const withDeadline = (deadline: string | null): NoteListItem =>
  ({ messageRefId: `ref-${deadline}`, deadline, importance: 3, receivedUtc: '2026-11-20T08:00:00Z' }) as NoteListItem;

const page = (items: NoteListItem[], totalCount = items.length): PagedList<NoteListItem> => ({ items, totalCount, page: 1, pageSize: 100 });

describe('countDeadlines', () => {
  const now = new Date(2026, 10, 28, 10, 0).getTime();

  it('counts overdue and due-today deadlines by the local calendar day, like the note cards', () => {
    const counts = countDeadlines(
      page([withDeadline('2026-11-27'), withDeadline('2026-11-01'), withDeadline('2026-11-28'), withDeadline('2026-11-29'), withDeadline(null)]),
      now,
    );

    expect(counts).toEqual({ overdue: 2, today: 1, partial: false });
  });

  it('says the counts are partial when the API has more notes with a deadline than it listed', () => {
    expect(countDeadlines(page([withDeadline('2026-11-28')], 140), now)).toEqual({ overdue: 0, today: 1, partial: true });
  });
});
