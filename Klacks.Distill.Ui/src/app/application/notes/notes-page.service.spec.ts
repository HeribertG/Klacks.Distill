// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting, TestRequest } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { Subject } from 'rxjs';
import { NoteListItem } from '../../domain/models/notes/note-list-item.interface';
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
});

const pageOf = (topic: string, totalCount = 1, page = 1): PagedList<NoteListItem> => ({
  items: [note(topic)],
  totalCount,
  page,
  pageSize: 50,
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

  afterEach(() => http.verify());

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

  it('asks for the mailboxes and the notes on load, and shows loading until the notes answer', () => {
    service.load();

    expect(service.loading()).toBe(true);
    http.expectOne({ method: 'GET', url: '/api/source-accounts' }).flush([]);
    onlyNotesRequest().flush(pageOf('Rechnung'));

    expect(service.loading()).toBe(false);
    expect(service.result()?.items[0].topic).toBe('Rechnung');
  });

  it('keeps the notes when the mailbox list fails, and the mailbox filter stays empty', () => {
    service.load();

    http.expectOne('/api/source-accounts').flush(null, { status: 500, statusText: 'x' });
    onlyNotesRequest().flush(pageOf('Rechnung'));

    expect(service.accounts()).toEqual([]);
    expect(service.result()?.totalCount).toBe(1);
    expect(service.errorKey()).toBeNull();
  });

  it('goes back to page 1 when a filter changes, and sends the filter', () => {
    service.load();
    http.expectOne('/api/source-accounts').flush([]);
    onlyNotesRequest().flush(pageOf('a', 120));
    service.changePage(3);
    onlyNotesRequest().flush(pageOf('b', 120, 3));
    expect(service.filter().page).toBe(3);

    service.changeFilter({ kind: 'Request' });

    expect(service.filter().page).toBe(1);
    const request = onlyNotesRequest();
    expect(request.request.params.get('kind')).toBe('Request');
    expect(request.request.params.get('page')).toBe('1');
    request.flush(pageOf('c'));
  });

  it('keeps the other filters when one changes, and an unset filter is not sent', () => {
    service.changeFilter({ minImportance: 4 });
    onlyNotesRequest().flush(pageOf('a'));
    service.changeFilter({ hasDeadline: true });
    onlyNotesRequest().flush(pageOf('b'));
    service.changeFilter({ minImportance: null });

    const request = onlyNotesRequest();
    expect(request.request.params.has('minImportance')).toBe(false);
    expect(request.request.params.get('hasDeadline')).toBe('true');
    request.flush(pageOf('c'));
  });

  it('changes the page without touching the filters', () => {
    service.changeFilter({ kind: 'Reply' });
    onlyNotesRequest().flush(pageOf('a', 120));

    service.changePage(2);

    const request = onlyNotesRequest();
    expect(request.request.params.get('page')).toBe('2');
    expect(request.request.params.get('kind')).toBe('Reply');
    request.flush(pageOf('b', 120, 2));
  });

  it('cancels the older request when the filter changes again, so a slow answer never overwrites a newer one', () => {
    service.changeFilter({ kind: 'Request' });
    const first = onlyNotesRequest();

    service.changeFilter({ kind: 'Reply' });
    const second = onlyNotesRequest();

    expect(first.cancelled).toBe(true);
    expect(second.cancelled).toBe(false);
    second.flush(pageOf('Antwort'));
    expect(service.result()?.items[0].topic).toBe('Antwort');
    expect(service.loading()).toBe(false);
  });

  it('shows the newest answer when the answers would arrive in the wrong order', () => {
    service.changeFilter({ kind: 'Request' });
    const older = onlyNotesRequest();
    service.changeFilter({ kind: 'Reply' });
    const newer = onlyNotesRequest();

    newer.flush(pageOf('neu'));

    expect(older.cancelled).toBe(true);
    expect(service.result()?.items[0].topic).toBe('neu');
    expect(service.filter().kind).toBe('Reply');
  });

  it('keeps loading while the newer request is still open after an older one was cancelled', () => {
    service.changeFilter({ kind: 'Request' });
    onlyNotesRequest();

    service.changeFilter({ kind: 'Reply' });

    expect(service.loading()).toBe(true);
    onlyNotesRequest().flush(pageOf('x'));
    expect(service.loading()).toBe(false);
  });

  it('loads with the search text it starts with', () => {
    service.load('anna');

    http.expectOne('/api/source-accounts').flush([]);
    const request = onlyNotesRequest();
    expect(request.request.params.get('search')).toBe('anna');
    request.flush(pageOf('a'));
    expect(service.filter().search).toBe('anna');
  });

  it('goes back to page 1 when the search text changes, keeps the other filters, and sends the trimmed text', () => {
    service.changeFilter({ kind: 'Reply' });
    onlyNotesRequest().flush(pageOf('a', 120));
    service.changePage(3);
    onlyNotesRequest().flush(pageOf('b', 120, 3));

    service.changeSearch('  offer  ');

    expect(service.filter().page).toBe(1);
    expect(service.filter().search).toBe('offer');
    const request = onlyNotesRequest();
    expect(request.request.params.get('search')).toBe('offer');
    expect(request.request.params.get('kind')).toBe('Reply');
    expect(request.request.params.get('page')).toBe('1');
    request.flush(pageOf('c'));
  });

  it('does not ask again when the search text only differs by spaces at the ends', () => {
    service.changeSearch('offer');
    onlyNotesRequest().flush(pageOf('a'));

    service.changeSearch(' offer ');

    expect(notesRequests()).toEqual([]);
  });

  it('resets every filter and the search text, keeps the order, and asks once', () => {
    service.changeFilter({ kind: 'Reply', minImportance: 4, sort: 'Received' });
    onlyNotesRequest().flush(pageOf('a'));
    service.changeSearch('offer');
    onlyNotesRequest().flush(pageOf('b'));

    service.resetFilters();
    service.changeSearch('');

    expect(service.filter()).toEqual({ ...DEFAULT_NOTE_FILTER, sort: 'Received', search: '' });
    const request = onlyNotesRequest();
    expect(request.request.params.has('search')).toBe(false);
    expect(request.request.params.has('kind')).toBe(false);
    request.flush(pageOf('c'));
  });

  it('sets the generic error on a 500, keeps the previous result and ends loading; a later success clears it', () => {
    service.changeFilter({ kind: 'Request' });
    onlyNotesRequest().flush(pageOf('alt'));

    service.reload();
    onlyNotesRequest().flush(null, { status: 500, statusText: 'x' });

    expect(service.errorKey()).toBe('errors.generic');
    expect(service.result()?.items[0].topic).toBe('alt');
    expect(service.loading()).toBe(false);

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

    service.changeFilter({ kind: 'Notification' });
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
          },
        },
        { provide: DataSourceAccountsService, useValue: { list: () => new Subject() } },
      ],
    });
    service = TestBed.inject(NotesPageService);
  });

  it('ignores a slow answer of an older filter that arrives after the newer answer', () => {
    service.changeFilter({ kind: 'Request' });
    service.changeFilter({ kind: 'Reply' });
    expect(answers.length).toBe(2);

    answers[1].next(pageOf('neu'));
    answers[0].next(pageOf('alt'));

    expect(service.result()?.items[0].topic).toBe('neu');
    expect(service.filter().kind).toBe('Reply');
    expect(service.loading()).toBe(false);
    expect(service.errorKey()).toBeNull();
  });

  it('ignores a slow answer of an older search text that arrives after the newer answer', () => {
    service.changeSearch('ann');
    service.changeSearch('anna');
    expect(answers.length).toBe(2);

    answers[1].next(pageOf('neu'));
    answers[0].next(pageOf('alt'));

    expect(service.result()?.items[0].topic).toBe('neu');
    expect(service.filter().search).toBe('anna');
    expect(service.loading()).toBe(false);
  });

  it('ignores a slow failure of an older filter that arrives after the newer answer', () => {
    service.changeFilter({ kind: 'Request' });
    service.changeFilter({ kind: 'Reply' });

    answers[1].next(pageOf('neu'));
    answers[0].error(new Error('late'));

    expect(service.result()?.items[0].topic).toBe('neu');
    expect(service.errorKey()).toBeNull();
  });
});
