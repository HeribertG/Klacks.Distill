// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { HttpClient, provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { distillRequestInterceptor } from './distill-request.interceptor';

describe('distillRequestInterceptor', () => {
  let client: HttpClient;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(withInterceptors([distillRequestInterceptor])), provideHttpClientTesting()],
    });
    client = TestBed.inject(HttpClient);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it('marks a GET and a POST below /api with X-Distill-Request: 1', () => {
    client.get('/api/notes').subscribe();
    client.post('/api/session/logout', null).subscribe();

    const read = http.expectOne({ method: 'GET', url: '/api/notes' });
    const write = http.expectOne({ method: 'POST', url: '/api/session/logout' });
    expect(read.request.headers.get('X-Distill-Request')).toBe('1');
    expect(write.request.headers.get('X-Distill-Request')).toBe('1');
    expect(write.request.headers.has('Authorization')).toBe(false);
    read.flush({});
    write.flush(null);
  });

  it('leaves a request outside /api unmarked', () => {
    client.get('/assets/x.json').subscribe();
    client.get('/apix').subscribe();

    const asset = http.expectOne('/assets/x.json');
    const lookalike = http.expectOne('/apix');
    expect(asset.request.headers.has('X-Distill-Request')).toBe(false);
    expect(lookalike.request.headers.has('X-Distill-Request')).toBe(false);
    asset.flush({});
    lookalike.flush({});
  });
});
