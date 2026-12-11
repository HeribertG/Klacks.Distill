// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting, TestRequest } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { Subject } from 'rxjs';
import { NoteFilterSelection } from '../../domain/models/notes/note-filter-selection.type';
import { NoteListItem } from '../../domain/models/notes/note-list-item.interface';
import { NoteStateCounts } from '../../domain/models/notes/note-state-counts.interface';
import { PagedList } from '../../domain/models/shared/paged-list.interface';
import { DataNotesService } from '../../infrastructure/api/data-notes.service';
import { DataSourceAccountsService } from '../../infrastructure/api/data-source-accounts.service';
import { DEFAULT_NOTE_FILTER, NotesPageService } from './notes-page.service';

const note = (topic: string): NoteListItem => ({
  messageRefId: `ref-${topic}`,
  sourceAccountId: 'a-1',
  sourceAccountName: 'Privat',
  platform: 'Mail',
  senderName: 'Anna',
  senderAddress: 'anna@example.org',
  subject: 'Betreff',
  receivedUtc: '2026-11-26T08:30:00Z',
  topic,
  gist: 'Kurz gesagt',
  expectedAction: null,
  deadline: null,
  importance: 3,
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

const pageOf = (topic: string, totalCount = 1, page = 1): PagedList<NoteListItem> => ({
  items: [note(topic)],
  totalCount,
  page,
  pageSize: 50,
});

const selection = (change: Partial<NoteFilterSelection> = {}): NoteFilterSelection => ({
  minImportance: null,
  kind: null,
  accountId: null,
  hasDeadline: null,
  olderThanDays: null,
  sort: 'Importance',
  search: '',
  state: 'Open',
  readOrMoved: false,
  ...change,
});

describe('NotesPageService', () => {
  let service: NotesPageService;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [NotesPageService, provideHttpClient(), provideHttpClientTesting()],
    });
    service = TestBed.inject(NotesPageService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    http
      .match((candidate) => candidate.url === '/api/notes/counts')
      .filter((request) => !request.cancelled)
      .forEach((request) => request.flush({ open: 0, steppedBack: 0, done: 0, listedAtUtc: '2026-11-28T09:00:00.000Z', openDigest: 'd41d8cd98f00b204e9800998ecf8427e', steppedBackDigest: 'd41d8cd98f00b204e9800998ecf8427e' }));
    http.verify();
  });

  const notesRequests = (): TestRequest[] => http.match((candidate) => candidate.url === '/api/notes');
  const onlyNotesRequest = (): TestRequest => {
    const requests = notesRequests();
    expect(requests.length).toBe(1);
    return requests[0];
  };

  it('starts with the default filter and no result', () => {
    expect(service.filter()).toEqual(DEFAULT_NOTE_FILTER);
    expect(service.result()).toBeNull();
    expect(service.loading()).toBe(false);
    expect(service.errorKey()).toBeNull();
  });

  it('asks for the mailboxes, and keeps the list empty when that fails', () => {
    service.loadAccounts();
    http.expectOne({ method: 'GET', url: '/api/source-accounts' }).flush(null, { status: 500, statusText: 'x' });

    expect(service.accounts()).toEqual([]);
  });

  it('asks on the first selection even when it is the default, and shows loading until the notes answer', () => {
    service.select(selection());

    expect(service.loading()).toBe(true);
    onlyNotesRequest().flush(pageOf('Rechnung'));
    expect(service.loading()).toBe(false);
    expect(service.result()?.items[0].topic).toBe('Rechnung');
  });

  it('asks for the page that holds a note under the same filter and makes the answered page the current one', () => {
    service.select(selection({ accountId: 'a-1', sort: 'Received' }));
    onlyNotesRequest().flush(pageOf('a', 64));

    service.showPageOf('ref-x');
    const request = onlyNotesRequest();
    expect(request.request.params.get('focus')).toBe('ref-x');
    expect(request.request.params.get('accountId')).toBe('a-1');
    expect(request.request.params.get('sort')).toBe('Received');
    expect(request.request.params.get('page')).toBe('1');
    expect(service.loading()).toBe(true);
    request.flush(pageOf('x', 64, 2));

    expect(service.loading()).toBe(false);
    expect(service.filter().page).toBe(2);
    expect(service.result()?.items[0].topic).toBe('x');

    service.reload();
    const next = onlyNotesRequest();
    expect(next.request.params.get('page')).toBe('2');
    expect(next.request.params.has('focus')).toBe(false);
    next.flush(pageOf('x', 64, 2));
  });

  it('keeps the current page when the note is not in the list', () => {
    service.select(selection());
    onlyNotesRequest().flush(pageOf('a', 64));

    service.showPageOf('ref-gone');
    onlyNotesRequest().flush(pageOf('a', 64, 1));

    expect(service.filter().page).toBe(1);
    expect(service.result()?.items[0].topic).toBe('a');
  });

  it('falls back to the last page when the note is not found and the asked page has become empty', () => {
    service.select(selection());
    onlyNotesRequest().flush(pageOf('a', 120));
    service.changePage(3);
    onlyNotesRequest().flush(pageOf('c', 120, 3));

    service.showPageOf('ref-gone');
    onlyNotesRequest().flush({ items: [], totalCount: 60, page: 3, pageSize: 50 });
    const fallback = onlyNotesRequest();
    expect(fallback.request.params.get('page')).toBe('2');
    expect(fallback.request.params.has('focus')).toBe(false);
    fallback.flush(pageOf('b', 60, 2));

    expect(service.filter().page).toBe(2);
    expect(service.result()?.items[0].topic).toBe('b');
  });

  it('asks nothing when the same selection comes again', () => {
    service.select(selection({ kind: 'Reply' }));
    onlyNotesRequest().flush(pageOf('a'));

    service.select(selection({ kind: 'Reply' }));

    expect(notesRequests()).toEqual([]);
  });

  it('goes back to page 1 when the selection changes, and sends every field of it', () => {
    service.select(selection());
    onlyNotesRequest().flush(pageOf('a', 120));
    service.changePage(3);
    onlyNotesRequest().flush(pageOf('b', 120, 3));

    service.select(selection({ kind: 'Request', minImportance: 4, hasDeadline: false, accountId: 'a-1', sort: 'Received', search: 'offer' }));

    expect(service.filter().page).toBe(1);
    const params = onlyNotesRequest();
    expect(params.request.params.get('kind')).toBe('Request');
    expect(params.request.params.get('minImportance')).toBe('4');
    expect(params.request.params.get('hasDeadline')).toBe('false');
    expect(params.request.params.get('accountId')).toBe('a-1');
    expect(params.request.params.get('sort')).toBe('Received');
    expect(params.request.params.get('search')).toBe('offer');
    expect(params.request.params.get('page')).toBe('1');
    params.flush(pageOf('c'));
  });

  it('does not send a filter that is not set', () => {
    service.select(selection({ minImportance: 4 }));
    onlyNotesRequest().flush(pageOf('a'));

    service.select(selection());

    const request = onlyNotesRequest();
    expect(request.request.params.has('minImportance')).toBe(false);
    expect(request.request.params.has('search')).toBe(false);
    request.flush(pageOf('b'));
  });

  it('changes the page without touching the filters', () => {
    service.select(selection({ kind: 'Reply' }));
    onlyNotesRequest().flush(pageOf('a', 120));

    service.changePage(2);

    const request = onlyNotesRequest();
    expect(request.request.params.get('page')).toBe('2');
    expect(request.request.params.get('kind')).toBe('Reply');
    request.flush(pageOf('b', 120, 2));
  });

  it('cancels the older request when the selection changes again, so a slow answer never overwrites a newer one', () => {
    service.select(selection({ kind: 'Request' }));
    const first = onlyNotesRequest();

    service.select(selection({ kind: 'Reply' }));
    const second = onlyNotesRequest();

    expect(first.cancelled).toBe(true);
    expect(second.cancelled).toBe(false);
    expect(service.loading()).toBe(true);
    second.flush(pageOf('Antwort'));
    expect(service.result()?.items[0].topic).toBe('Antwort');
    expect(service.filter().kind).toBe('Reply');
    expect(service.loading()).toBe(false);
  });

  it('keeps the old notes while a reload after an error is open, and shows the new ones after it', () => {
    service.select(selection());
    onlyNotesRequest().flush(pageOf('alt'));
    service.reload();
    onlyNotesRequest().flush(null, { status: 500, statusText: 'x' });
    expect(service.errorKey()).toBe('errors.generic');

    service.reload();
    onlyNotesRequest().flush(pageOf('neu'));

    expect(service.errorKey()).toBeNull();
    expect(service.result()?.items[0].topic).toBe('neu');
  });

  it('says the API is not reachable when no answer came at all', () => {
    service.reload();

    onlyNotesRequest().error(new ProgressEvent('error'));

    expect(service.errorKey()).toBe('errors.unreachable');
    expect(service.loading()).toBe(false);
  });

  it('keeps working after a failed request', () => {
    service.reload();
    onlyNotesRequest().flush(null, { status: 500, statusText: 'x' });

    service.select(selection({ kind: 'Notification' }));
    onlyNotesRequest().flush(pageOf('ok'));

    expect(service.result()?.items[0].topic).toBe('ok');
    expect(service.errorKey()).toBeNull();
  });
});

describe('NotesPageService with answers in the wrong order', () => {
  const answers: Subject<PagedList<NoteListItem>>[] = [];
  let service: NotesPageService;

  beforeEach(() => {
    answers.length = 0;
    TestBed.configureTestingModule({
      providers: [
        NotesPageService,
        {
          provide: DataNotesService,
          useValue: {
            list: () => {
              const answer = new Subject<PagedList<NoteListItem>>();
              answers.push(answer);
              return answer;
            },
            counts: () => new Subject<NoteStateCounts>(),
          },
        },
        { provide: DataSourceAccountsService, useValue: { list: () => new Subject() } },
      ],
    });
    service = TestBed.inject(NotesPageService);
  });

  it('ignores a slow answer of an older selection that arrives after the newer answer', () => {
    service.select(selection({ search: 'ann' }));
    service.select(selection({ search: 'anna' }));
    expect(answers.length).toBe(2);

    answers[1].next(pageOf('neu'));
    answers[0].next(pageOf('alt'));

    expect(service.result()?.items[0].topic).toBe('neu');
    expect(service.filter().search).toBe('anna');
    expect(service.loading()).toBe(false);
    expect(service.errorKey()).toBeNull();
  });

  it('ignores a slow failure of an older selection that arrives after the newer answer', () => {
    service.select(selection({ kind: 'Request' }));
    service.select(selection({ kind: 'Reply' }));

    answers[1].next(pageOf('neu'));
    answers[0].error(new Error('late'));

    expect(service.result()?.items[0].topic).toBe('neu');
    expect(service.errorKey()).toBeNull();
  });
});
