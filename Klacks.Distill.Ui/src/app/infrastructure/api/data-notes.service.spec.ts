// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { NoteListFilter } from '../../domain/models/notes/note-list-filter.interface';
import { PagedList } from '../../domain/models/shared/paged-list.interface';
import { NoteListItem } from '../../domain/models/notes/note-list-item.interface';
import { DataNotesService } from './data-notes.service';

const DEFAULT_FILTER: NoteListFilter = {
  minImportance: null,
  kind: null,
  accountId: null,
  hasDeadline: null,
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

  it('sends only sort, page and page size for the default filter', () => {
    service.list(DEFAULT_FILTER).subscribe();

    const request = http.expectOne((candidate) => candidate.url === '/api/notes');
    expect(request.request.method).toBe('GET');
    expect(request.request.params.keys().sort()).toEqual(['page', 'pageSize', 'sort']);
    expect(request.request.urlWithParams).toBe('/api/notes?sort=Importance&page=1&pageSize=50');
    request.flush({ items: [], totalCount: 0, page: 1, pageSize: 50 });
  });

  it('sends all seven parameters for a full filter, also a deadline filter of false', () => {
    service
      .list({ minImportance: 4, kind: 'Request', accountId: 'a-1', hasDeadline: false, sort: 'Received', page: 3, pageSize: 50 })
      .subscribe();

    const request = http.expectOne((candidate) => candidate.url === '/api/notes');
    const params = request.request.params;
    expect(params.keys().sort()).toEqual(['accountId', 'hasDeadline', 'kind', 'minImportance', 'page', 'pageSize', 'sort']);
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
});
