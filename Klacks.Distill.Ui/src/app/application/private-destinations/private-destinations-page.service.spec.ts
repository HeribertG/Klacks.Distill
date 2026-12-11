// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { firstValueFrom, Observable } from 'rxjs';
import { PrivateDestinationsErrorKeys } from '../../domain/constants/private-destinations-error-keys.constants';
import { UNREACHABLE_ERROR_KEY } from '../../domain/helpers/error-key.helper';
import { PrivateDestinationWriteResult } from '../../domain/models/private-destinations/private-destination-write-result.interface';
import { PrivateDestinationsPageService } from './private-destinations-page.service';

const URL = '/api/private-destinations';
const RESOLVE_URL = '/api/private-destinations/resolve';
const ID = '6f1c2b8e-1d2a-4c55-9a7e-0b1f2e3d4c5a';
const ENTRY = { id: ID, network: '192.168.1.20', port: 993, note: 'Office mail server' };
const LIST = { internetMode: true, locked: false, maxEntries: 20, entries: [ENTRY] };
const ADD = { network: '192.168.1.20', port: 993, note: 'Office mail server' };
const CHANGE = { port: 143, note: null };
const NO_CONTENT = { status: 204, statusText: 'No Content' };
const BAD_REQUEST = { status: 400, statusText: 'Bad Request' };
const OK = { destinationErrorKey: null, portErrorKey: null, noteErrorKey: null, errorKey: null, sessionEnded: false };

describe('PrivateDestinationsPageService', () => {
  let page: PrivateDestinationsPageService;
  let http: HttpTestingController;

  const reads = (): number => http.match((request) => request.url === URL && request.method === 'GET').length;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting(), PrivateDestinationsPageService] });
    page = TestBed.inject(PrivateDestinationsPageService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    http.verify();
    TestBed.resetTestingModule();
  });

  it('loads the list', () => {
    page.load();
    expect(page.loading()).toBe(true);

    http.expectOne(URL).flush(LIST);

    expect(page.loading()).toBe(false);
    expect(page.destinations()).toEqual(LIST);
    expect(page.errorKey()).toBeNull();
  });

  it('names a failed load', () => {
    page.load();

    http.expectOne(URL).error(new ProgressEvent('error'));

    expect(page.errorKey()).toBe(UNREACHABLE_ERROR_KEY);
    expect(page.destinations()).toBeNull();
  });

  describe('looking a text up', () => {
    it('sends the text and hands the candidates back, without reloading the list', async () => {
      const result = firstValueFrom(page.resolve('mail.office.example'));

      const post = http.expectOne(RESOLVE_URL);
      expect(post.request.method).toBe('POST');
      expect(post.request.body).toEqual({ destination: 'mail.office.example' });
      post.flush({ candidates: [{ network: '192.168.1.20', state: 'Approvable' }] });

      expect(await result).toEqual({ ...OK, candidates: [{ network: '192.168.1.20', state: 'Approvable' }] });
      expect(reads()).toBe(0);
    });

    it('hands an empty list back for a name that leads nowhere', async () => {
      const result = firstValueFrom(page.resolve('unknown.example'));

      http.expectOne(RESOLVE_URL).flush({ candidates: [] });

      expect((await result).candidates).toEqual([]);
    });

    it('names the text for a 400 with the key Destination and gives no candidates', async () => {
      const result = firstValueFrom(page.resolve('not an address'));

      http.expectOne(RESOLVE_URL).flush({ errors: { Destination: ['x'] } }, BAD_REQUEST);

      expect(await result).toEqual({ ...OK, destinationErrorKey: PrivateDestinationsErrorKeys.DESTINATION, candidates: null });
    });

    it('names the lock of the IT for a 403 with the title providerSettingsLocked', async () => {
      const result = firstValueFrom(page.resolve('192.168.1.20'));

      http.expectOne(RESOLVE_URL).flush({ title: 'providerSettingsLocked' }, { status: 403, statusText: 'Forbidden' });

      expect(await result).toEqual({ ...OK, errorKey: PrivateDestinationsErrorKeys.LOCKED, candidates: null });
    });

    it('reports a session that ended without a text', async () => {
      const result = firstValueFrom(page.resolve('192.168.1.20'));

      http.expectOne(RESOLVE_URL).flush(null, { status: 401, statusText: 'Unauthorized' });

      expect(await result).toEqual({ ...OK, sessionEnded: true, candidates: null });
    });
  });

  it('approves an address and reloads the list when it worked', async () => {
    const result = firstValueFrom(page.approve(ADD));

    const post = http.expectOne((request) => request.method === 'POST');
    expect(post.request.url).toBe(URL);
    expect(post.request.body).toEqual(ADD);
    post.flush(ENTRY, { status: 201, statusText: 'Created' });

    expect(await result).toEqual(OK);
    expect(reads()).toBe(1);
  });

  it('changes an entry and reloads the list when it worked', async () => {
    const result = firstValueFrom(page.update(ID, CHANGE));

    const put = http.expectOne(`${URL}/${ID}`);
    expect(put.request.method).toBe('PUT');
    expect(put.request.body).toEqual(CHANGE);
    put.flush({ ...ENTRY, ...CHANGE });

    expect(await result).toEqual(OK);
    expect(reads()).toBe(1);
  });

  it('removes an entry and reloads the list when it worked', async () => {
    const result = firstValueFrom(page.remove(ID));

    const remove = http.expectOne(`${URL}/${ID}`);
    expect(remove.request.method).toBe('DELETE');
    remove.flush(null, NO_CONTENT);

    expect(await result).toEqual(OK);
    expect(reads()).toBe(1);
  });

  it('names the fields of a 400 and reloads nothing', async () => {
    const result = firstValueFrom(page.approve(ADD));

    http.expectOne(URL).flush({ errors: { PortRequired: ['x'], Note: ['y'] } }, BAD_REQUEST);

    expect(await result).toEqual({ ...OK, portErrorKey: PrivateDestinationsErrorKeys.PORT_REQUIRED, noteErrorKey: PrivateDestinationsErrorKeys.NOTE });
    expect(reads()).toBe(0);
  });

  it('names an address that is already in the list for the whole card', async () => {
    const result = firstValueFrom(page.update(ID, CHANGE));

    http.expectOne(`${URL}/${ID}`).flush({ errors: { NetworkTaken: ['x'] } }, BAD_REQUEST);

    expect(await result).toEqual({ ...OK, errorKey: PrivateDestinationsErrorKeys.TAKEN });
    expect(reads()).toBe(0);
  });

  it('names a full list for a 409 and reloads nothing', async () => {
    const result = firstValueFrom(page.approve(ADD));

    http.expectOne(URL).flush({ result: 'LimitReached' }, { status: 409, statusText: 'Conflict' });

    expect((await result).errorKey).toBe(PrivateDestinationsErrorKeys.LIMIT);
    expect(reads()).toBe(0);
  });

  it('names the local mode for a 409 and reloads the list, so the card shows its note', async () => {
    const result = firstValueFrom(page.approve(ADD));

    http.expectOne(URL).flush({ result: 'NotAvailableInLocalMode' }, { status: 409, statusText: 'Conflict' });

    expect((await result).errorKey).toBe(PrivateDestinationsErrorKeys.LOCAL_MODE);
    expect(reads()).toBe(1);
  });

  it.each([
    ['approve', (): Observable<PrivateDestinationWriteResult> => page.approve(ADD), URL],
    ['update', (): Observable<PrivateDestinationWriteResult> => page.update(ID, CHANGE), `${URL}/${ID}`],
    ['remove', (): Observable<PrivateDestinationWriteResult> => page.remove(ID), `${URL}/${ID}`],
  ])('names the lock of the IT for a refused %s and reloads the list, so the card turns read only', async (_name, send, url) => {
    const result = firstValueFrom(send());

    http.expectOne((request) => request.url === url && request.method !== 'GET').flush({ title: 'providerSettingsLocked' }, { status: 403, statusText: 'Forbidden' });

    expect((await result).errorKey).toBe(PrivateDestinationsErrorKeys.LOCKED);
    expect(reads()).toBe(1);
  });

  it('names a vanished entry for a 404 and reloads the list', async () => {
    const result = firstValueFrom(page.remove(ID));

    http.expectOne(`${URL}/${ID}`).flush(null, { status: 404, statusText: 'Not Found' });

    expect((await result).errorKey).toBe(PrivateDestinationsErrorKeys.NOT_FOUND);
    expect(reads()).toBe(1);
  });

  it('reports a session that ended without a text', async () => {
    const result = firstValueFrom(page.update(ID, CHANGE));

    http.expectOne(`${URL}/${ID}`).flush(null, { status: 401, statusText: 'Unauthorized' });

    expect(await result).toEqual({ ...OK, sessionEnded: true });
  });
});
