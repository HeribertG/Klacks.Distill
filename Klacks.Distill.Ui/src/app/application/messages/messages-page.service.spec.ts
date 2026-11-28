// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting, TestRequest } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { Subject } from 'rxjs';
import { BulkMessageItem } from '../../domain/models/messages/bulk-message-item.interface';
import { FailedMessageItem } from '../../domain/models/messages/failed-message-item.interface';
import { PagedList } from '../../domain/models/shared/paged-list.interface';
import { DataMessagesService } from '../../infrastructure/api/data-messages.service';
import { DEFAULT_BULK_QUERY, MessagesPageService } from './messages-page.service';

const bulkItem = (subject: string): BulkMessageItem => ({
  messageRefId: `ref-${subject}`,
  sourceAccountId: 'a-1',
  sourceAccountName: 'Privat',
  platform: 'Mail',
  senderName: 'Newsletter',
  senderAddress: 'news@example.org',
  subject,
  receivedUtc: '2026-11-26T08:30:00Z',
  preChecked: false,
  promoted: true,
  chatContext: null,
});

const failedItem = (subject: string): FailedMessageItem => ({
  messageRefId: `ref-${subject}`,
  sourceAccountId: 'a-1',
  sourceAccountName: 'Privat',
  platform: 'Mail',
  senderName: 'Anna',
  senderAddress: 'anna@example.org',
  subject,
  receivedUtc: '2026-11-26T08:30:00Z',
  attempts: 3,
  externalId: '1700000000:4711',
  failureReason: 'Other',
  chatContext: null,
});

const bulkPage = (subject: string, totalCount = 1, page = 1): PagedList<BulkMessageItem> => ({
  items: [bulkItem(subject)],
  totalCount,
  page,
  pageSize: 50,
});

const failedPage = (subject: string, totalCount = 1, page = 1): PagedList<FailedMessageItem> => ({
  items: [failedItem(subject)],
  totalCount,
  page,
  pageSize: 50,
});

describe('MessagesPageService', () => {
  let service: MessagesPageService;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [MessagesPageService, provideHttpClient(), provideHttpClientTesting()] });
    service = TestBed.inject(MessagesPageService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  const bulkRequests = (): TestRequest[] => http.match((candidate) => candidate.url === '/api/messages/bulk');
  const failedRequests = (): TestRequest[] => http.match((candidate) => candidate.url === '/api/messages/failed');
  const onlyBulk = (): TestRequest => {
    const requests = bulkRequests();
    expect(requests.length).toBe(1);
    return requests[0];
  };
  const onlyFailed = (): TestRequest => {
    const requests = failedRequests();
    expect(requests.length).toBe(1);
    return requests[0];
  };

  it('starts on the bulk tab with the default query, nothing loaded and nothing requested', () => {
    expect(service.activeTab()).toBe('bulk');
    expect(service.bulkQuery()).toEqual(DEFAULT_BULK_QUERY);
    expect(service.failedPage()).toBe(1);
    expect(service.bulk.result()).toBeNull();
    expect(service.bulk.loading()).toBe(false);
    expect(service.bulk.errorKey()).toBeNull();
    expect(service.failed.result()).toBeNull();
    http.expectNone((candidate) => candidate.url.startsWith('/api/messages'));
  });

  it('loads the bulk list, shows loading until the answer and then the page', () => {
    service.loadBulk();

    expect(service.bulk.loading()).toBe(true);
    const request = onlyBulk();
    expect(request.request.params.toString()).toBe('waitingOnly=false&page=1&pageSize=50');
    request.flush(bulkPage('Angebot'));

    expect(service.bulk.loading()).toBe(false);
    expect(service.bulk.result()?.items[0].subject).toBe('Angebot');
    expect(service.bulk.errorKey()).toBeNull();
  });

  it('goes back to page 1 when the filter "important, waiting" changes, and sends it', () => {
    service.changeBulkPage(3);
    onlyBulk().flush(bulkPage('a', 200, 3));
    expect(service.bulkQuery().page).toBe(3);

    service.setWaitingOnly(true);

    expect(service.bulkQuery()).toEqual({ waitingOnly: true, page: 1, pageSize: 50 });
    const request = onlyBulk();
    expect(request.request.params.toString()).toBe('waitingOnly=true&page=1&pageSize=50');
    request.flush(bulkPage('b'));
  });

  it('changes the bulk page and keeps the filter', () => {
    service.setWaitingOnly(true);
    onlyBulk().flush(bulkPage('a', 200));

    service.changeBulkPage(2);

    const request = onlyBulk();
    expect(request.request.params.toString()).toBe('waitingOnly=true&page=2&pageSize=50');
    request.flush(bulkPage('b', 200, 2));
  });

  it('loads the given-up list only when asked, and changes its page', () => {
    service.loadFailed();

    const first = onlyFailed();
    expect(first.request.params.toString()).toBe('page=1&pageSize=50');
    first.flush(failedPage('x', 120));
    expect(service.failed.result()?.items[0].attempts).toBe(3);

    service.changeFailedPage(2);

    expect(service.failedPage()).toBe(2);
    const second = onlyFailed();
    expect(second.request.params.get('page')).toBe('2');
    second.flush(failedPage('y', 120, 2));
  });

  it('goes to page 1 of a list when its tab is shown, and loads it', () => {
    service.changeBulkPage(3);
    onlyBulk().flush(bulkPage('a', 200, 3));
    service.loadFailed();
    onlyFailed().flush(failedPage('x', 200));
    service.changeFailedPage(4);
    onlyFailed().flush(failedPage('y', 200, 4));

    service.selectTab('failed');

    expect(service.activeTab()).toBe('failed');
    expect(service.failedPage()).toBe(1);
    expect(onlyFailed().request.params.get('page')).toBe('1');
    http.expectNone((candidate) => candidate.url === '/api/messages/bulk');
  });

  it('goes to page 1 of the bulk list when its tab is shown again, with the filter kept', () => {
    service.setWaitingOnly(true);
    onlyBulk().flush(bulkPage('a', 200));
    service.changeBulkPage(3);
    onlyBulk().flush(bulkPage('b', 200, 3));
    service.selectTab('failed');
    onlyFailed().flush(failedPage('x'));

    service.selectTab('bulk');

    expect(service.activeTab()).toBe('bulk');
    expect(service.bulkQuery()).toEqual({ waitingOnly: true, page: 1, pageSize: 50 });
    expect(onlyBulk().request.params.toString()).toBe('waitingOnly=true&page=1&pageSize=50');
  });

  it('reloads the list of the shown tab only', () => {
    service.selectTab('failed');
    onlyFailed().flush(failedPage('x'));

    service.reload();

    onlyFailed().flush(failedPage('x'));
    http.expectNone((candidate) => candidate.url === '/api/messages/bulk');
  });

  it('cancels an older bulk request when a newer one starts', () => {
    service.setWaitingOnly(true);
    const first = onlyBulk();

    service.setWaitingOnly(false);
    const second = onlyBulk();

    expect(first.cancelled).toBe(true);
    expect(second.cancelled).toBe(false);
    expect(service.bulk.loading()).toBe(true);
    second.flush(bulkPage('neu'));
    expect(service.bulk.result()?.items[0].subject).toBe('neu');
    expect(service.bulk.loading()).toBe(false);
  });

  it('sets the generic error on a 500, keeps the other list untouched, and a later success clears it', () => {
    service.loadBulk();
    onlyBulk().flush(bulkPage('alt'));
    service.loadFailed();

    onlyFailed().flush(null, { status: 500, statusText: 'x' });

    expect(service.failed.errorKey()).toBe('errors.generic');
    expect(service.failed.loading()).toBe(false);
    expect(service.bulk.errorKey()).toBeNull();
    expect(service.bulk.result()?.items[0].subject).toBe('alt');

    service.loadFailed();
    onlyFailed().flush(failedPage('ok'));

    expect(service.failed.errorKey()).toBeNull();
    expect(service.failed.result()?.items[0].subject).toBe('ok');
  });

  it('says the API is not reachable when no answer came, and keeps working afterwards', () => {
    service.loadBulk();

    onlyBulk().error(new ProgressEvent('error'));

    expect(service.bulk.errorKey()).toBe('errors.unreachable');
    expect(service.bulk.loading()).toBe(false);
    service.loadBulk();
    onlyBulk().flush(bulkPage('ok'));
    expect(service.bulk.errorKey()).toBeNull();
  });

  it('reads the accounts only when asked, so the lists can name them', () => {
    expect(service.accounts()).toEqual([]);
    http.expectNone('/api/source-accounts');

    service.loadAccounts();

    http.expectOne('/api/source-accounts').flush([{ id: 's-1', displayName: 'Team', kind: 'Slack' }]);
    expect(service.accounts().map((account) => account.id)).toEqual(['s-1']);
  });

  it('keeps an empty account list when the accounts cannot be read, and the lists keep working', () => {
    service.loadAccounts();

    http.expectOne('/api/source-accounts').flush(null, { status: 500, statusText: 'Server Error' });

    expect(service.accounts()).toEqual([]);
    expect(service.bulk.errorKey()).toBeNull();
    expect(service.failed.errorKey()).toBeNull();
  });
});

describe('MessagesPageService search', () => {
  let service: MessagesPageService;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [MessagesPageService, provideHttpClient(), provideHttpClientTesting()] });
    service = TestBed.inject(MessagesPageService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  const only = (url: string): TestRequest => {
    const requests = http.match((candidate) => candidate.url === url);
    expect(requests.length).toBe(1);
    return requests[0];
  };

  it('loads the bulk list with the search text it starts with', () => {
    service.load('shop');

    const request = only('/api/messages/bulk');
    expect(request.request.params.get('search')).toBe('shop');
    request.flush(bulkPage('a'));
  });

  it('goes to page 1 of both lists when the search text changes, reloads only the shown tab and keeps the filter', () => {
    service.setWaitingOnly(true);
    only('/api/messages/bulk').flush(bulkPage('a', 200));
    service.changeBulkPage(3);
    only('/api/messages/bulk').flush(bulkPage('b', 200, 3));

    service.changeSearch(' shop ');

    expect(service.bulkQuery()).toEqual({ waitingOnly: true, search: 'shop', page: 1, pageSize: 50 });
    const request = only('/api/messages/bulk');
    expect(request.request.params.get('search')).toBe('shop');
    expect(request.request.params.get('waitingOnly')).toBe('true');
    request.flush(bulkPage('c'));
    http.expectNone('/api/messages/failed');
  });

  it('keeps the search text when the tab changes and sends it with the given-up list', () => {
    service.load('shop');
    only('/api/messages/bulk').flush(bulkPage('a'));

    service.selectTab('failed');

    const request = only('/api/messages/failed');
    expect(request.request.params.get('search')).toBe('shop');
    expect(request.request.params.get('page')).toBe('1');
    request.flush(failedPage('x'));
    expect(service.search()).toBe('shop');
  });

  it('does not ask again when the search text only differs by spaces at the ends', () => {
    service.load('shop');
    only('/api/messages/bulk').flush(bulkPage('a'));

    service.changeSearch('shop  ');

    http.expectNone('/api/messages/bulk');
  });
});

describe('MessagesPageService with answers in the wrong order', () => {
  const bulkAnswers: Subject<PagedList<BulkMessageItem>>[] = [];
  const failedAnswers: Subject<PagedList<FailedMessageItem>>[] = [];
  let service: MessagesPageService;

  beforeEach(() => {
    bulkAnswers.length = 0;
    failedAnswers.length = 0;
    TestBed.configureTestingModule({
      providers: [
        MessagesPageService,
        {
          provide: DataMessagesService,
          useValue: {
            bulk: () => {
              const answer = new Subject<PagedList<BulkMessageItem>>();
              bulkAnswers.push(answer);
              return answer;
            },
            failed: () => {
              const answer = new Subject<PagedList<FailedMessageItem>>();
              failedAnswers.push(answer);
              return answer;
            },
          },
        },
      ],
    });
    service = TestBed.inject(MessagesPageService);
  });

  it('ignores a slow bulk answer of an older filter that arrives after the newer answer', () => {
    service.setWaitingOnly(true);
    service.setWaitingOnly(false);
    expect(bulkAnswers.length).toBe(2);

    bulkAnswers[1].next(bulkPage('neu'));
    bulkAnswers[0].next(bulkPage('alt'));

    expect(service.bulk.result()?.items[0].subject).toBe('neu');
    expect(service.bulkQuery().waitingOnly).toBe(false);
    expect(service.bulk.loading()).toBe(false);
    expect(service.bulk.errorKey()).toBeNull();
  });

  it('ignores a slow bulk failure of an older request that arrives after the newer answer', () => {
    service.setWaitingOnly(true);
    service.setWaitingOnly(false);

    bulkAnswers[1].next(bulkPage('neu'));
    bulkAnswers[0].error(new Error('late'));

    expect(service.bulk.result()?.items[0].subject).toBe('neu');
    expect(service.bulk.errorKey()).toBeNull();
  });

  it('ignores a slow given-up answer of an older page that arrives after the newer answer', () => {
    service.changeFailedPage(2);
    service.changeFailedPage(3);
    expect(failedAnswers.length).toBe(2);

    failedAnswers[1].next(failedPage('neu', 200, 3));
    failedAnswers[0].next(failedPage('alt', 200, 2));

    expect(service.failed.result()?.items[0].subject).toBe('neu');
    expect(service.failed.loading()).toBe(false);
  });

  it('ignores a slow answer of an older search text in either list', () => {
    service.changeSearch('sho');
    service.changeSearch('shop');
    bulkAnswers[1].next(bulkPage('neu'));
    bulkAnswers[0].next(bulkPage('alt'));
    service.selectTab('failed');
    service.changeSearch('50');
    failedAnswers[1].next(failedPage('neu'));
    failedAnswers[0].next(failedPage('alt'));

    expect(service.bulk.result()?.items[0].subject).toBe('neu');
    expect(service.failed.result()?.items[0].subject).toBe('neu');
  });

  it('does not let a slow bulk answer touch the given-up list', () => {
    service.loadBulk();
    service.selectTab('failed');

    failedAnswers[0].next(failedPage('x'));
    bulkAnswers[0].next(bulkPage('y'));

    expect(service.failed.result()?.items[0].subject).toBe('x');
    expect(service.bulk.result()?.items[0].subject).toBe('y');
  });
});
