// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { CreateSlackAccountRequest } from '../../domain/models/slack/create-slack-account-request.interface';
import { SlackAccountCreated } from '../../domain/models/slack/slack-account-created.interface';
import { DataSlackAccountsService } from './data-slack-accounts.service';

const TOKEN = 'xoxp-1111-2222-3333-secret';
const MANIFEST = '_metadata:\n  major_version: 1\ndisplay_information:\n  name: Distill (nur lesen)\n';
const CREATED: SlackAccountCreated = {
  accountId: '7f0c2d3e-0000-4000-8000-000000000009',
  workspaceName: 'Team Muster',
  workspaceDomain: 'team-muster.slack.com',
  slackUserName: 'anna',
};

describe('DataSlackAccountsService', () => {
  let service: DataSlackAccountsService;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    service = TestBed.inject(DataSlackAccountsService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it('reads the app manifest with GET /api/slack/app-manifest as plain text, not as JSON', () => {
    let text: string | undefined;
    service.appManifest().subscribe((value) => (text = value));

    const request = http.expectOne({ method: 'GET', url: '/api/slack/app-manifest' });
    expect(request.request.responseType).toBe('text');
    request.flush(MANIFEST);

    expect(text).toBe(MANIFEST);
  });

  it('creates a Slack account with POST /api/slack-accounts, exactly the five fields, and reads the 201 answer', () => {
    const body: CreateSlackAccountRequest = {
      displayName: '',
      userToken: TOKEN,
      processingMode: 'NotifyOnly',
      notifyPreviewEnabled: false,
      includeBotMessages: false,
    };
    let created: SlackAccountCreated | undefined;
    service.create(body).subscribe((value) => (created = value));

    const request = http.expectOne({ method: 'POST', url: '/api/slack-accounts' });
    expect(request.request.body).toEqual(body);
    expect(Object.keys(request.request.body as object).sort()).toEqual(['displayName', 'includeBotMessages', 'notifyPreviewEnabled', 'processingMode', 'userToken']);
    request.flush(CREATED, { status: 201, statusText: 'Created' });

    expect(created).toEqual(CREATED);
  });

  it('renews the key with PUT /api/slack-accounts/{id}/token and the token as the only field', () => {
    let done = false;
    service.renewToken('a-1', { userToken: TOKEN }).subscribe({ complete: () => (done = true) });

    const request = http.expectOne({ method: 'PUT', url: '/api/slack-accounts/a-1/token' });
    expect(request.request.body).toEqual({ userToken: TOKEN });
    request.flush(null, { status: 204, statusText: 'No Content' });

    expect(done).toBe(true);
  });

  it('never puts the token into the address of a request', () => {
    service.create({ displayName: 'x', userToken: TOKEN, processingMode: 'Distill', notifyPreviewEnabled: true, includeBotMessages: true }).subscribe();
    service.renewToken('a-1', { userToken: TOKEN }).subscribe();

    const create = http.expectOne({ method: 'POST', url: '/api/slack-accounts' });
    const renew = http.expectOne({ method: 'PUT', url: '/api/slack-accounts/a-1/token' });
    expect(create.request.urlWithParams).not.toContain('xoxp');
    expect(renew.request.urlWithParams).not.toContain('xoxp');
    create.flush(CREATED, { status: 201, statusText: 'Created' });
    renew.flush(null, { status: 204, statusText: 'No Content' });
  });

  it('encodes an id with a slash, so it stays one path segment', () => {
    service.renewToken('a/b', { userToken: TOKEN }).subscribe();

    http.expectOne({ method: 'PUT', url: '/api/slack-accounts/a%2Fb/token' }).flush(null);
  });
});
