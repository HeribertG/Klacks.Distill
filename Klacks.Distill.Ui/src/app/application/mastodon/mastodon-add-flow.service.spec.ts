// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting, TestRequest } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { CreateMastodonAccountRequest } from '../../domain/models/mastodon/create-mastodon-account-request.interface';
import { MastodonAccountCreated } from '../../domain/models/mastodon/mastodon-account-created.interface';
import { MailboxesPageService } from '../mailboxes/mailboxes-page.service';
import { MastodonAddFlowService } from './mastodon-add-flow.service';

const CREATE_URL = '/api/mastodon-accounts';
const LIST_URL = '/api/source-accounts';
const TOKEN = 'AbCdEf0123456789secretToken';
const REQUEST: CreateMastodonAccountRequest = {
  instance: 'mastodon.example',
  accessToken: TOKEN,
  processingMode: 'Distill',
  notifyPreviewEnabled: true,
  includeBotMessages: true,
};
const CREATED: MastodonAccountCreated = { accountId: 'm-1', instanceHost: 'mastodon.example', acct: 'anna@mastodon.example', scopesProven: true };

describe('MastodonAddFlowService', () => {
  let flow: MastodonAddFlowService;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting(), MailboxesPageService, MastodonAddFlowService] });
    flow = TestBed.inject(MastodonAddFlowService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify({ ignoreCancelled: true }));

  const createRequest = (): TestRequest => http.expectOne({ method: 'POST', url: CREATE_URL });
  const answerList = (): void => {
    http.match({ method: 'GET', url: LIST_URL }).filter((request) => !request.cancelled).forEach((request) => request.flush([]));
  };
  const state = (): string => JSON.stringify([flow.busy(), flow.refusal(), flow.created(), flow.sessionEnded()]);

  it('sends the request as it is, is busy meanwhile, and keeps the answer and reads the list again', () => {
    flow.create(REQUEST);

    expect(flow.busy()).toBe(true);
    const request = createRequest();
    expect(request.request.body).toEqual(REQUEST);
    request.flush(CREATED, { status: 201, statusText: 'Created' });

    expect(flow.busy()).toBe(false);
    expect(flow.created()).toEqual(CREATED);
    expect(flow.refusal()).toBeNull();
    answerList();
  });

  it('keeps scopesProven false as it is', () => {
    flow.create(REQUEST);
    createRequest().flush({ ...CREATED, scopesProven: false }, { status: 201, statusText: 'Created' });

    expect(flow.created()?.scopesProven).toBe(false);
    answerList();
  });

  it('ignores a second create while the first runs, and an account that exists is never created again', () => {
    flow.create(REQUEST);
    flow.create(REQUEST);
    createRequest().flush(CREATED, { status: 201, statusText: 'Created' });
    answerList();

    flow.create(REQUEST);

    http.expectNone({ method: 'POST', url: CREATE_URL });
  });

  it.each([
    [400, 'mastodon-token.error.invalid'],
    [413, 'mastodon-token.error.too-long'],
    [422, 'mastodon-add.error.duplicate'],
    [424, 'mastodon-token.error.refused'],
    [502, 'mastodon-token.error.unreachable'],
    [500, 'errors.generic'],
  ])('keeps the refusal of a %i as its own sentence and creates nothing', (status, key) => {
    flow.create(REQUEST);
    createRequest().flush(null, { status, statusText: 'Refused' });

    expect(flow.refusal()?.key).toBe(key);
    expect(flow.created()).toBeNull();
    expect(flow.busy()).toBe(false);
    http.expectNone({ method: 'GET', url: LIST_URL });
  });

  it('names the missing and the writable rights of a 412', () => {
    flow.create(REQUEST);
    createRequest().flush({ missingScopes: ['profile'], writableScopes: ['write:statuses'] }, { status: 412, statusText: 'Precondition Failed' });

    expect(flow.refusal()).toEqual({ key: 'mastodon-token.error.scopes-both', missingScopes: ['profile'], writableScopes: ['write:statuses'], retryAfterSeconds: null });
  });

  it('allows a new try after a refusal, and clears the refusal on request', () => {
    flow.create(REQUEST);
    createRequest().flush(null, { status: 424, statusText: 'x' });
    flow.clearRefusal();
    expect(flow.refusal()).toBeNull();

    flow.create(REQUEST);
    createRequest().flush(CREATED, { status: 201, statusText: 'Created' });

    expect(flow.created()).toEqual(CREATED);
    answerList();
  });

  it('says nothing but "session ended" on a 401', () => {
    flow.create(REQUEST);
    createRequest().flush(null, { status: 401, statusText: 'Unauthorized' });

    expect(flow.sessionEnded()).toBe(true);
    expect(flow.refusal()).toBeNull();
  });

  it('never keeps the token anywhere in its state', () => {
    flow.create(REQUEST);
    createRequest().flush(CREATED, { status: 201, statusText: 'Created' });
    answerList();

    expect(state()).not.toContain(TOKEN);
  });
});
