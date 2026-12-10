// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting, TestRequest } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { Subject } from 'rxjs';
import { NoteFilterSelection } from '../../domain/models/notes/note-filter-selection.type';
import { NoteListItem } from '../../domain/models/notes/note-list-item.interface';
import { NoteStateCounts } from '../../domain/models/notes/note-state-counts.interface';
import { PagedList } from '../../domain/models/shared/paged-list.interface';
import { noteOf } from '../../testing/note.testing';
import { CLOCK } from '../polling/clock.token';
import { NoteRecheckService } from './note-recheck.service';
import { NotesPageService } from './notes-page.service';

const NOW_MS = Date.UTC(2026, 11, 10, 9, 0, 0);
const DIGEST = '9e107d9d372bb6826bd81d3542a419d6';
const COUNTS: NoteStateCounts = { open: 2, steppedBack: 0, done: 0, listedAtUtc: '2026-12-10T08:59:59.000Z', openDigest: DIGEST, steppedBackDigest: DIGEST };
const AFTER_COUNTS: NoteStateCounts = { ...COUNTS, open: 1, steppedBack: 1, done: 1 };

const SELECTION: NoteFilterSelection = {
  minImportance: null,
  kind: null,
  accountId: null,
  hasDeadline: null,
  olderThanDays: null,
  sort: 'Importance',
  search: '',
  state: 'Open',
  readOrMoved: false,
};

const pageOf = (items: readonly NoteListItem[]): PagedList<NoteListItem> => ({ items, totalCount: items.length, page: 1, pageSize: 50 });
const first = noteOf({ messageRefId: 'ref-1', topic: 'First' });
const second = noteOf({ messageRefId: 'ref-2', topic: 'Second' });
const answered = { ...first, state: 'SteppedBack', stateReason: 'AnsweredInSource', sourceReadState: 'Read' } as NoteListItem;

describe('NotesPageService: check on return', () => {
  let service: NotesPageService;
  let http: HttpTestingController;
  let rechecked: Subject<NoteListItem>;

  const only = (url: string): TestRequest => {
    const requests = http.match((candidate) => candidate.url === url);
    expect(requests.length).toBe(1);
    return requests[0];
  };
  const none = (url: string): void => {
    expect(http.match((candidate) => candidate.url === url)).toEqual([]);
  };

  beforeEach(() => {
    rechecked = new Subject<NoteListItem>();
    TestBed.configureTestingModule({
      providers: [
        NotesPageService,
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: CLOCK, useValue: () => NOW_MS },
        { provide: NoteRecheckService, useValue: { rechecked } },
      ],
    });
    service = TestBed.inject(NotesPageService);
    http = TestBed.inject(HttpTestingController);
    service.select(SELECTION);
    only('/api/notes').flush(pageOf([first, second]));
    only('/api/notes/counts').flush(COUNTS);
  });

  afterEach(() => {
    try {
      http.verify();
    } finally {
      TestBed.resetTestingModule();
    }
  });

  it('replaces the card in place, at the same position, and reads the counts again but not the list', () => {
    rechecked.next(answered);

    expect(service.items().map((note) => [note.messageRefId, note.stateReason])).toEqual([
      ['ref-1', 'AnsweredInSource'],
      ['ref-2', null],
    ]);
    none('/api/notes');
    only('/api/notes/counts').flush(AFTER_COUNTS);
    expect(service.counts()).toEqual(AFTER_COUNTS);
  });

  it('changes nothing and reads no counts when the answer has the same state as the card', () => {
    rechecked.next({ ...first });

    expect(service.items()).toEqual([first, second]);
    none('/api/notes/counts');
  });

  it('ignores a rechecked note that is not on the shown page', () => {
    rechecked.next(noteOf({ messageRefId: 'ref-elsewhere', stateReason: 'AnsweredInSource' }));

    expect(service.items()).toEqual([first, second]);
    none('/api/notes/counts');
  });

  it('lets a newer page from the API win over an earlier recheck', () => {
    rechecked.next(answered);
    only('/api/notes/counts').flush(AFTER_COUNTS);

    service.reload();
    only('/api/notes').flush(pageOf([first, second]));
    only('/api/notes/counts').flush(COUNTS);

    expect(service.items()).toEqual([first, second]);
  });
});
