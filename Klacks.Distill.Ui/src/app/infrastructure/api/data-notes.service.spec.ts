// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { NoteAction } from '../../domain/models/notes/note-action.type';
import { NoteListFilter } from '../../domain/models/notes/note-list-filter.interface';
import { PagedList } from '../../domain/models/shared/paged-list.interface';
import { NoteListItem } from '../../domain/models/notes/note-list-item.interface';
import { NoteStateCounts } from '../../domain/models/notes/note-state-counts.interface';
import { DataNotesService } from './data-notes.service';

const DEFAULT_FILTER: NoteListFilter = {
  minImportance: null,
  kind: null,
  accountId: null,
  hasDeadline: null,
  olderThanDays: null,
  receivedBefore: null,
  state: 'Open',
  readOrMoved: false,
  sort: 'Importance',
  page: 1,
  pageSize: 50,
};

describe('DataNotesService', () => {
  let service: DataNotesService;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    service = TestBed.inject(DataNotesService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it('sends only sort, page, page size and the tab for the default filter', () => {
    service.list(DEFAULT_FILTER).subscribe();

    const request = http.expectOne((candidate) => candidate.url === '/api/notes');
    expect(request.request.method).toBe('GET');
    expect(request.request.params.keys().sort()).toEqual(['page', 'pageSize', 'sort', 'state']);
    expect(request.request.urlWithParams).toBe('/api/notes?sort=Importance&page=1&pageSize=50&state=Open');
    request.flush({ items: [], totalCount: 0, page: 1, pageSize: 50 });
  });

  it('sends the state SteppedBack for the done or all tab while "read or moved" is chosen, and the tab under open', () => {
    service.list({ ...DEFAULT_FILTER, state: 'Done', readOrMoved: true }).subscribe();
    service.list({ ...DEFAULT_FILTER, state: 'All', readOrMoved: true }).subscribe();
    service.list({ ...DEFAULT_FILTER, state: 'Open', readOrMoved: true }).subscribe();

    const states = http.match((candidate) => candidate.url === '/api/notes').map((request) => {
      request.flush({ items: [], totalCount: 0, page: 1, pageSize: 50 });
      return request.request.params.get('state');
    });
    expect(states).toEqual(['SteppedBack', 'SteppedBack', 'Open']);
  });

  it('sends all nine parameters for a full filter, also a deadline filter of false, but never the age in days', () => {
    service
      .list({ minImportance: 4, kind: 'Request', accountId: 'a-1', hasDeadline: false, olderThanDays: 7, receivedBefore: '2026-11-21T12:00:00.000Z', state: 'Done', readOrMoved: false, sort: 'Received', page: 3, pageSize: 50 })
      .subscribe();

    const request = http.expectOne((candidate) => candidate.url === '/api/notes');
    const params = request.request.params;
    expect(params.keys().sort()).toEqual(['accountId', 'hasDeadline', 'kind', 'minImportance', 'page', 'pageSize', 'receivedBefore', 'sort', 'state']);
    expect(params.get('state')).toBe('Done');
    expect(params.get('receivedBefore')).toBe('2026-11-21T12:00:00.000Z');
    expect(params.get('minImportance')).toBe('4');
    expect(params.get('kind')).toBe('Request');
    expect(params.get('accountId')).toBe('a-1');
    expect(params.get('hasDeadline')).toBe('false');
    expect(params.get('sort')).toBe('Received');
    expect(params.get('page')).toBe('3');
    request.flush({ items: [], totalCount: 0, page: 3, pageSize: 50 });
  });

  it('sends the trimmed search text as search', () => {
    service.list({ ...DEFAULT_FILTER, search: '  anna offer ' }).subscribe();

    const request = http.expectOne((candidate) => candidate.url === '/api/notes');
    expect(request.request.params.get('search')).toBe('anna offer');
    request.flush({ items: [], totalCount: 0, page: 1, pageSize: 50 });
  });

  it('sends no search parameter for an empty or blank search text', () => {
    service.list({ ...DEFAULT_FILTER, search: '' }).subscribe();
    service.list({ ...DEFAULT_FILTER, search: '   ' }).subscribe();

    for (const request of http.match((candidate) => candidate.url === '/api/notes')) {
      expect(request.request.params.has('search')).toBe(false);
      request.flush({ items: [], totalCount: 0, page: 1, pageSize: 50 });
    }
  });

  it('returns the page the API answered', () => {
    let result: PagedList<NoteListItem> | undefined;
    service.list(DEFAULT_FILTER).subscribe((page) => (result = page));

    http.expectOne((candidate) => candidate.url === '/api/notes').flush({ items: [], totalCount: 7, page: 1, pageSize: 50 });

    expect(result?.totalCount).toBe(7);
  });
  it('asks for the counts with the filters of the list but without tab, order and page', () => {
    let answer: NoteStateCounts | undefined;
    service
      .counts({ ...DEFAULT_FILTER, minImportance: 4, receivedBefore: '2026-11-21T12:00:00.000Z', search: '  anna  ', state: 'Done', page: 3 })
      .subscribe((counts) => (answer = counts));

    const request = http.expectOne((candidate) => candidate.url === '/api/notes/counts');
    expect(request.request.method).toBe('GET');
    expect(request.request.params.keys().sort()).toEqual(['minImportance', 'receivedBefore', 'search']);
    expect(request.request.params.get('search')).toBe('anna');
    request.flush({
      open: 1,
      steppedBack: 0,
      done: 2,
      listedAtUtc: '2026-11-28T09:00:00.123Z',
      openDigest: '9e107d9d372bb6826bd81d3542a419d6',
      steppedBackDigest: 'd41d8cd98f00b204e9800998ecf8427e',
    });
    expect(answer?.listedAtUtc).toBe('2026-11-28T09:00:00.123Z');
  });

  it('sends the undo of a done as DELETE …/done?undo=true, and an explicit reopen without it', () => {
    service.act('ref/1', 'reopen', true).subscribe();
    service.act('ref/1', 'reopen').subscribe();

    const requests = http.match((candidate) => candidate.url === '/api/notes/ref%2F1/done');
    expect(requests.map((request) => [request.request.method, request.request.urlWithParams])).toEqual([
      ['DELETE', '/api/notes/ref%2F1/done?undo=true'],
      ['DELETE', '/api/notes/ref%2F1/done'],
    ]);
    requests.forEach((request) => request.flush(null, { status: 204, statusText: 'No Content' }));
  });

  it.each<[NoteAction, string, string]>([
    ['done', 'PUT', '/api/notes/ref%2F1/done'],
    ['reopen', 'DELETE', '/api/notes/ref%2F1/done'],
    ['keep-open', 'PUT', '/api/notes/ref%2F1/kept-open'],
    ['release', 'DELETE', '/api/notes/ref%2F1/kept-open'],
  ])('sends %s as %s %s and completes on the 204', (action, method, url) => {
    let completed = false;
    service.act('ref/1', action).subscribe({ complete: () => (completed = true) });

    const request = http.expectOne(url);
    expect(request.request.method).toBe(method);
    request.flush(null, { status: 204, statusText: 'No Content' });
    expect(completed).toBe(true);
  });

  it('sends "mark all shown done" with the filter of the list, a blank search as null, the tab, the count, the list time and the digest unchanged', () => {
    service
      .markShownDone(
        { ...DEFAULT_FILTER, kind: 'Request', search: '   ', receivedBefore: '2026-11-21T12:00:00.000Z' },
        { state: 'Open', count: 12, listedAtUtc: '2026-11-28T09:00:00.123Z', digest: '0cc175b9c0f1b6a831c399e269772661' },
      )
      .subscribe();

    const request = http.expectOne('/api/notes/done');
    expect(request.request.method).toBe('POST');
    expect(request.request.body).toEqual({
      filter: { minImportance: null, kind: 'Request', accountId: null, hasDeadline: null, search: null, receivedBefore: '2026-11-21T12:00:00.000Z', state: 'Open' },
      count: 12,
      listedAtUtc: '2026-11-28T09:00:00.123Z',
      digest: '0cc175b9c0f1b6a831c399e269772661',
    });
    request.flush({ marked: 12 });
  });

  it('asks the open-link route with POST, no body and an encoded id', () => {
    let answer: unknown = null;
    service.resolveOpenLink('ref/1').subscribe((resolved) => (answer = resolved));

    const request = http.expectOne('/api/notes/ref%2F1/open-link');
    expect(request.request.method).toBe('POST');
    expect(request.request.body).toBeNull();
    request.flush({ linkKind: 'Exact', url: 'https://outlook.live.com/owa/?ItemID=x' });
    expect(answer).toEqual({ linkKind: 'Exact', url: 'https://outlook.live.com/owa/?ItemID=x' });
  });

  it('asks the recheck route with POST, no body and an encoded id, and hands on the note', () => {
    let answer: unknown = null;
    service.recheck('ref/1').subscribe((note) => (answer = note));

    const request = http.expectOne('/api/notes/ref%2F1/recheck');
    expect(request.request.method).toBe('POST');
    expect(request.request.body).toBeNull();
    request.flush({ messageRefId: 'ref/1', stateReason: 'AnsweredInSource' });
    expect(answer).toEqual({ messageRefId: 'ref/1', stateReason: 'AnsweredInSource' });
  });
});
