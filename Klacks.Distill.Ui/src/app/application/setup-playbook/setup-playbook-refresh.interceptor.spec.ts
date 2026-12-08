// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { HttpClient, provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { setupPlaybookRefreshInterceptor } from './setup-playbook-refresh.interceptor';
import { SetupPlaybookRunService } from './setup-playbook-run.service';

const SERVER_ERROR = 500;

describe('setupPlaybookRefreshInterceptor', () => {
  let client: HttpClient;
  let http: HttpTestingController;
  let runs: { refresh: ReturnType<typeof vi.fn> };
  let created: number;

  beforeEach(() => {
    runs = { refresh: vi.fn() };
    created = 0;
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(withInterceptors([setupPlaybookRefreshInterceptor])),
        provideHttpClientTesting(),
        {
          provide: SetupPlaybookRunService,
          useFactory: () => {
            created++;
            return runs;
          },
        },
      ],
    });
    client = TestBed.inject(HttpClient);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it.each([
    ['POST', '/api/mailbox-settings/proposal'],
    ['POST', '/api/source-accounts'],
    ['POST', '/api/source-accounts/abc/test'],
    ['PUT', '/api/source-accounts/abc/password'],
    ['POST', '/api/microsoft-sign-ins'],
    ['POST', '/api/microsoft-sign-ins/abc/complete'],
    ['POST', '/api/linked-device-links'],
    ['GET', '/api/linked-device-links/abc'],
    ['POST', '/api/slack-accounts'],
    ['POST', '/api/mastodon-accounts'],
    ['POST', '/api/hacker-news-accounts'],
    ['POST', '/api/misskey-accounts/authorisations/abc/poll'],
    ['POST', '/api/discourse-accounts/authorisations/abc/poll'],
    ['POST', '/api/telegram-sign-ins/abc/code'],
    ['POST', '/api/telegram-sign-ins/abc/password'],
  ])('refreshes the run after %s %s', (method, url) => {
    client.request(method, url, { body: {} }).subscribe();

    expect(runs.refresh).not.toHaveBeenCalled();
    http.expectOne(url).flush({});

    expect(runs.refresh).toHaveBeenCalledTimes(1);
  });

  it('refreshes after a refused request too', () => {
    client.post('/api/source-accounts/abc/test', {}).subscribe({ error: () => undefined });

    http.expectOne('/api/source-accounts/abc/test').flush(null, { status: SERVER_ERROR, statusText: 'Server Error' });

    expect(runs.refresh).toHaveBeenCalledTimes(1);
  });

  it.each([
    ['GET', '/api/source-accounts'],
    ['GET', '/api/linked-device-links'],
    ['GET', '/api/slack-accounts'],
    ['GET', '/api/setup-playbook/run?language=de'],
    ['POST', '/api/setup-playbook/run'],
    ['DELETE', '/api/setup-playbook/run'],
    ['POST', '/api/setup-playbook/run/provider'],
    ['POST', '/api/notes/done'],
  ])('does not refresh after %s %s', (method, url) => {
    client.request(method, url, { body: {} }).subscribe();

    http.expectOne(url).flush({});

    expect(runs.refresh).not.toHaveBeenCalled();
  });

  it('does not create the run service for a request it does not watch, and creates it for a watched one', () => {
    client.get('/api/notes').subscribe();
    http.expectOne('/api/notes').flush({});
    expect(created).toBe(0);

    client.post('/api/source-accounts', {}).subscribe();
    http.expectOne('/api/source-accounts').flush({});
    expect(created).toBe(1);
  });
});
