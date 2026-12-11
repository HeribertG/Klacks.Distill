// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { PrivateDestination } from '../../domain/models/private-destinations/private-destination.interface';
import { PrivateDestinationCandidates } from '../../domain/models/private-destinations/private-destination-candidates.interface';
import { PrivateDestinations } from '../../domain/models/private-destinations/private-destinations.interface';
import { distillRequestInterceptor } from '../http/distill-request.interceptor';
import { DataPrivateDestinationsService } from './data-private-destinations.service';

const URL = '/api/private-destinations';
const RESOLVE_URL = '/api/private-destinations/resolve';
const ID = '6f1c2b8e-1d2a-4c55-9a7e-0b1f2e3d4c5a';
const ENTRY: PrivateDestination = { id: ID, network: '192.168.1.20', port: 993, note: 'Office mail server' };

describe('DataPrivateDestinationsService', () => {
  let api: DataPrivateDestinationsService;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(withInterceptors([distillRequestInterceptor])), provideHttpClientTesting()] });
    api = TestBed.inject(DataPrivateDestinationsService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it('reads the list with a GET', () => {
    let list: PrivateDestinations | null = null;
    api.list().subscribe((value) => (list = value));

    const request = http.expectOne(URL);
    const answer: PrivateDestinations = { internetMode: true, locked: false, maxEntries: 20, entries: [ENTRY] };
    request.flush(answer);

    expect(request.request.method).toBe('GET');
    expect(list).toEqual(answer);
  });

  it('looks a text up with a POST of the JSON body and the guard header, and gives the candidates back', () => {
    let found: PrivateDestinationCandidates | null = null;
    api.resolve({ destination: 'mail.office.example' }).subscribe((value) => (found = value));

    const request = http.expectOne(RESOLVE_URL);
    const answer: PrivateDestinationCandidates = { candidates: [{ network: '192.168.1.20', state: 'Approvable' }] };
    request.flush(answer);

    expect(request.request.method).toBe('POST');
    expect(request.request.body).toEqual({ destination: 'mail.office.example' });
    expect(request.request.headers.get('X-Distill-Request')).toBe('1');
    expect(found).toEqual(answer);
  });

  it('approves an address with a POST of the JSON body and the guard header, and gives the stored entry back', () => {
    let stored: PrivateDestination | null = null;
    api.add({ network: '192.168.1.20', port: 993, note: 'Office mail server' }).subscribe((value) => (stored = value));

    const request = http.expectOne(URL);
    request.flush(ENTRY, { status: 201, statusText: 'Created' });

    expect(request.request.method).toBe('POST');
    expect(request.request.body).toEqual({ network: '192.168.1.20', port: 993, note: 'Office mail server' });
    expect(request.request.headers.get('X-Distill-Request')).toBe('1');
    expect(stored).toEqual(ENTRY);
  });

  it('sends an approval without a port and a note with both as null', () => {
    api.add({ network: '10.0.0.0/8', port: null, note: null }).subscribe();

    const request = http.expectOne(URL);
    request.flush({ id: ID, network: '10.0.0.0/8', port: null, note: null }, { status: 201, statusText: 'Created' });

    expect(request.request.body).toEqual({ network: '10.0.0.0/8', port: null, note: null });
  });

  it('changes the port and the note of an entry with a PUT to its id and the guard header', () => {
    let stored: PrivateDestination | null = null;
    api.update(ID, { port: 143, note: null }).subscribe((value) => (stored = value));

    const request = http.expectOne(`${URL}/${ID}`);
    request.flush({ ...ENTRY, port: 143, note: null });

    expect(request.request.method).toBe('PUT');
    expect(request.request.body).toEqual({ port: 143, note: null });
    expect(request.request.headers.get('X-Distill-Request')).toBe('1');
    expect(stored).toEqual({ ...ENTRY, port: 143, note: null });
  });

  it('removes an entry with a DELETE to its id and the guard header', () => {
    let done = false;
    api.remove(ID).subscribe(() => (done = true));

    const request = http.expectOne(`${URL}/${ID}`);
    request.flush(null, { status: 204, statusText: 'No Content' });

    expect(request.request.method).toBe('DELETE');
    expect(request.request.headers.get('X-Distill-Request')).toBe('1');
    expect(done).toBe(true);
  });

  it('encodes the id in the address', () => {
    api.remove('a/b').subscribe();

    http.expectOne(`${URL}/a%2Fb`).flush(null, { status: 204, statusText: 'No Content' });
  });

  it('sends a write once: a refusal is not repeated', () => {
    let failed = false;
    api.add({ network: '192.168.1.20', port: null, note: null }).subscribe({ error: () => (failed = true) });

    http.expectOne(URL).flush({ result: 'LimitReached' }, { status: 409, statusText: 'Conflict' });

    expect(failed).toBe(true);
    http.expectNone(URL);
  });
});
