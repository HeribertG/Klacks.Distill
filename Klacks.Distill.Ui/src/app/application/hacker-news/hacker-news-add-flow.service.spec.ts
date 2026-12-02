// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting, TestRequest } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { CreateHackerNewsAccountRequest } from '../../domain/models/hacker-news/create-hacker-news-account-request.interface';
import { HackerNewsAccountCreated } from '../../domain/models/hacker-news/hacker-news-account-created.interface';
import { MailboxesPageService } from '../mailboxes/mailboxes-page.service';
import { HackerNewsAddFlowService } from './hacker-news-add-flow.service';

const CREATE_URL = '/api/hacker-news-accounts';
const LIST_URL = '/api/source-accounts';
const REQUEST: CreateHackerNewsAccountRequest = { userName: 'pg', processingMode: 'Distill', notifyPreviewEnabled: true };
const CREATED: HackerNewsAccountCreated = { accountId: 'h-1', userName: 'pg' };

describe('HackerNewsAddFlowService', () => {
  let flow: HackerNewsAddFlowService;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting(), MailboxesPageService, HackerNewsAddFlowService] });
    flow = TestBed.inject(HackerNewsAddFlowService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify({ ignoreCancelled: true }));

  const createRequest = (): TestRequest => http.expectOne({ method: 'POST', url: CREATE_URL });
  const answerList = (): void => {
    http.match({ method: 'GET', url: LIST_URL }).filter((request) => !request.cancelled).forEach((request) => request.flush([]));
  };

  it('sends the request as it is, is busy meanwhile, keeps the answer and reads the list again', () => {
    flow.create(REQUEST);

    expect(flow.busy()).toBe(true);
    const request = createRequest();
    expect(request.request.body).toEqual(REQUEST);
    request.flush(CREATED, { status: 201, statusText: 'Created' });

    expect(flow.busy()).toBe(false);
    expect(flow.created()).toEqual(CREATED);
    expect(flow.refusalKey()).toBeNull();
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
    [400, 'hacker-news-add.error.invalid'],
    [413, 'hacker-news-add.error.invalid'],
    [422, 'hacker-news-add.error.duplicate'],
    [424, 'hacker-news-add.error.unknown-user'],
    [502, 'hacker-news-add.error.unreachable'],
    [500, 'errors.generic'],
    [0, 'errors.unreachable'],
  ])('keeps the refusal of a %i as its own sentence and creates nothing', (status, key) => {
    flow.create(REQUEST);
    createRequest().flush(null, { status, statusText: 'Refused' });

    expect(flow.refusalKey()).toBe(key);
    expect(flow.created()).toBeNull();
    expect(flow.busy()).toBe(false);
    http.expectNone({ method: 'GET', url: LIST_URL });
  });

  it('allows a new try after a refusal, and clears the refusal on request', () => {
    flow.create(REQUEST);
    createRequest().flush(null, { status: 424, statusText: 'x' });
    flow.clearRefusal();
    expect(flow.refusalKey()).toBeNull();

    flow.create(REQUEST);
    createRequest().flush(CREATED, { status: 201, statusText: 'Created' });

    expect(flow.created()).toEqual(CREATED);
    answerList();
  });

  it('says nothing but "session ended" on a 401', () => {
    flow.create(REQUEST);
    createRequest().flush(null, { status: 401, statusText: 'Unauthorized' });

    expect(flow.sessionEnded()).toBe(true);
    expect(flow.refusalKey()).toBeNull();
  });
});
