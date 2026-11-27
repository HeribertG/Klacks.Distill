// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting, TestRequest } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { CreateSlackAccountRequest } from '../../domain/models/slack/create-slack-account-request.interface';
import { SlackAccountCreated } from '../../domain/models/slack/slack-account-created.interface';
import { MailboxesPageService } from '../mailboxes/mailboxes-page.service';
import { SlackAddFlowService } from './slack-add-flow.service';

const MANIFEST_URL = '/api/slack/app-manifest';
const CREATE_URL = '/api/slack-accounts';
const LIST_URL = '/api/source-accounts';
const TOKEN = 'xoxp-1111-2222-3333-secret';
const MANIFEST = 'display_information:\n  name: Distill (nur lesen)\n';
const REQUEST: CreateSlackAccountRequest = { displayName: 'Team', userToken: TOKEN, processingMode: 'Distill', notifyPreviewEnabled: true, includeBotMessages: true };
const CREATED: SlackAccountCreated = { accountId: 's-1', workspaceName: 'Team Muster', workspaceDomain: 'team.slack.com', slackUserName: 'anna' };

describe('SlackAddFlowService', () => {
  let flow: SlackAddFlowService;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting(), MailboxesPageService, SlackAddFlowService],
    });
    flow = TestBed.inject(SlackAddFlowService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify({ ignoreCancelled: true }));

  const manifestRequest = (): TestRequest => http.expectOne({ method: 'GET', url: MANIFEST_URL });
  const createRequest = (): TestRequest => http.expectOne({ method: 'POST', url: CREATE_URL });
  const answerList = (): void => {
    http.match({ method: 'GET', url: LIST_URL }).filter((request) => !request.cancelled).forEach((request) => request.flush([]));
  };
  const state = (): string => JSON.stringify([flow.manifest(), flow.manifestState(), flow.busy(), flow.refusal(), flow.created(), flow.sessionEnded()]);

  describe('the manifest', () => {
    it('reads the manifest as text and says it is ready', () => {
      flow.loadManifest();
      expect(flow.manifestState()).toBe('loading');

      const request = manifestRequest();
      expect(request.request.responseType).toBe('text');
      request.flush(MANIFEST);

      expect(flow.manifest()).toBe(MANIFEST);
      expect(flow.manifestState()).toBe('ready');
    });

    it('says that the manifest failed and reads it again on request', () => {
      flow.loadManifest();
      manifestRequest().flush(null, { status: 500, statusText: 'Server Error' });
      expect(flow.manifestState()).toBe('failed');

      flow.loadManifest();
      manifestRequest().flush(MANIFEST);

      expect(flow.manifestState()).toBe('ready');
    });

    it('ends quietly when the session ended (401)', () => {
      flow.loadManifest();
      manifestRequest().flush(null, { status: 401, statusText: 'Unauthorized' });

      expect(flow.sessionEnded()).toBe(true);
      expect(flow.manifestState()).not.toBe('ready');
    });
  });

  describe('creating', () => {
    it('sends exactly the request, is busy until the answer, keeps the answer and reads the page list again', () => {
      flow.create(REQUEST);
      expect(flow.busy()).toBe(true);

      const request = createRequest();
      expect(request.request.body).toEqual(REQUEST);
      request.flush(CREATED, { status: 201, statusText: 'Created' });

      expect(flow.busy()).toBe(false);
      expect(flow.created()).toEqual(CREATED);
      expect(flow.refusal()).toBeNull();
      http.expectOne({ method: 'GET', url: LIST_URL }).flush([]);
    });

    it('sends only one request when asked twice while the first runs', () => {
      flow.create(REQUEST);
      flow.create(REQUEST);

      expect(http.match({ method: 'POST', url: CREATE_URL }).length).toBe(1);
    });

    it('never creates a second account once one was created', () => {
      flow.create(REQUEST);
      createRequest().flush(CREATED, { status: 201, statusText: 'Created' });
      answerList();

      flow.create(REQUEST);

      http.expectNone({ method: 'POST', url: CREATE_URL });
    });

    it('keeps the refusal with the known missing permissions of a 412 and creates nothing', () => {
      flow.create(REQUEST);
      createRequest().flush({ missingScopes: ['search:read'] }, { status: 412, statusText: 'Precondition Failed' });

      expect(flow.refusal()).toEqual({ key: 'slack-token.error.missing-scopes', missingScopes: ['search:read'], retryAfterSeconds: null });
      expect(flow.created()).toBeNull();
      expect(flow.busy()).toBe(false);
    });

    it('keeps the wait of a 429 and lets the owner try again', () => {
      flow.create(REQUEST);
      createRequest().flush(null, { status: 429, statusText: 'Too Many Requests', headers: { 'Retry-After': '120' } });
      expect(flow.refusal()).toEqual({ key: 'slack-token.error.rate-limited-wait', missingScopes: [], retryAfterSeconds: 120 });

      flow.create(REQUEST);
      createRequest().flush(CREATED, { status: 201, statusText: 'Created' });
      answerList();

      expect(flow.refusal()).toBeNull();
      expect(flow.created()).toEqual(CREATED);
    });

    it('says that the account exists already (422)', () => {
      flow.create(REQUEST);
      createRequest().flush(null, { status: 422, statusText: 'Unprocessable Entity' });

      expect(flow.refusal()?.key).toBe('slack-add.error.duplicate');
    });

    it('gives no text when the session ended (401)', () => {
      flow.create(REQUEST);
      createRequest().flush(null, { status: 401, statusText: 'Unauthorized' });

      expect(flow.sessionEnded()).toBe(true);
      expect(flow.refusal()).toBeNull();
    });

    it('clears an old refusal on request', () => {
      flow.create(REQUEST);
      createRequest().flush(null, { status: 424, statusText: 'Failed Dependency' });

      flow.clearRefusal();

      expect(flow.refusal()).toBeNull();
    });

    it('never keeps the token in its state, whatever the answer', () => {
      flow.create(REQUEST);
      createRequest().flush(null, { status: 424, statusText: 'Failed Dependency' });
      expect(state()).not.toContain(TOKEN);

      flow.create(REQUEST);
      createRequest().flush(CREATED, { status: 201, statusText: 'Created' });
      answerList();

      expect(state()).not.toContain(TOKEN);
    });
  });
});
