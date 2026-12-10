// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting, TestRequest } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { MailboxProposal } from '../../domain/models/mailboxes/mailbox-proposal.interface';
import { MailboxServer } from '../../domain/models/mailboxes/mailbox-server.interface';
import { MailboxAddFlowService } from './mailbox-add-flow.service';
import { MailboxesPageService } from './mailboxes-page.service';

const PROPOSAL_URL = '/api/mailbox-settings/proposal';
const CREATE_URL = '/api/source-accounts';
const LIST_URL = '/api/source-accounts';
const NEW_ID = '7f0c2d3e-0000-4000-8000-000000000001';
const TEST_URL = `/api/source-accounts/${NEW_ID}/test`;
const SECRET = 'hunter2-mailbox-secret';
const SERVER: MailboxServer = { host: 'imap.example.org', port: 993, useSsl: true, userName: 'me@example.org' };

const proposalOf = (overrides: Partial<MailboxProposal> = {}): MailboxProposal => ({
  address: 'me@example.org',
  domain: 'example.org',
  kind: 'Imap',
  source: 'Derived',
  providerName: null,
  host: 'imap.example.org',
  port: 993,
  useSsl: true,
  userName: 'me@example.org',
  appPasswordLikely: false,
  microsoftSignInConfigured: true,
  ...overrides,
});

describe('MailboxAddFlowService', () => {
  let flow: MailboxAddFlowService;
  let page: MailboxesPageService;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting(), MailboxesPageService, MailboxAddFlowService],
    });
    flow = TestBed.inject(MailboxAddFlowService);
    page = TestBed.inject(MailboxesPageService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify({ ignoreCancelled: true }));

  const propose = (address = ' me@example.org '): { result: () => MailboxProposal | null | undefined } => {
    let result: MailboxProposal | null | undefined;
    flow.propose(address).subscribe((value) => (result = value));
    return { result: () => result };
  };
  const proposalRequest = (): TestRequest => http.expectOne({ method: 'POST', url: PROPOSAL_URL });
  const createRequest = (): TestRequest => http.expectOne({ method: 'POST', url: CREATE_URL });
  const toPasswordStep = (): void => {
    propose();
    proposalRequest().flush(proposalOf());
    flow.confirmServer(SERVER);
  };
  const answerList = (): void => {
    http.match({ method: 'GET', url: LIST_URL }).filter((request) => !request.cancelled).forEach((request) => request.flush([]));
  };
  const snapshot = (): string =>
    JSON.stringify([
      flow.step(),
      flow.proposal(),
      flow.server(),
      flow.busy(),
      flow.errorKey(),
      flow.accountId(),
      flow.outcome(),
      page.accounts(),
      page.results(),
      page.activity(),
      page.actionErrorKey(),
    ]);

  describe('the proposal', () => {
    it('sends the address trimmed and nothing else, and is busy until the answer', () => {
      propose();

      const request = proposalRequest();
      expect(request.request.body).toEqual({ address: 'me@example.org' });
      expect(flow.busy()).toBe(true);
      request.flush(proposalOf());
      expect(flow.busy()).toBe(false);
    });

    it('goes on to the server step for a password mailbox', () => {
      const answer = propose();
      proposalRequest().flush(proposalOf());

      expect(flow.step()).toBe('server');
      expect(flow.proposal()?.host).toBe('imap.example.org');
      expect(answer.result()?.kind).toBe('Imap');
    });

    it('stays on the address step for a Microsoft mailbox and hands the proposal to the dialog', () => {
      const answer = propose('me@outlook.com');
      proposalRequest().flush(proposalOf({ kind: 'Microsoft', source: 'KnownProvider', host: null, port: null, useSsl: null }));

      expect(flow.step()).toBe('address');
      expect(answer.result()?.kind).toBe('Microsoft');
    });

    it('stays on the address step for a mailbox Distill cannot read and hands the proposal to the dialog without an error', () => {
      const answer = propose('me@proton.me');
      proposalRequest().flush(
        proposalOf({ kind: 'Unsupported', source: 'KnownProvider', providerName: 'Proton Mail', host: null, port: null, useSsl: null }),
      );

      expect(flow.step()).toBe('address');
      expect(flow.errorKey()).toBeNull();
      expect(flow.busy()).toBe(false);
      expect(answer.result()?.kind).toBe('Unsupported');
    });

    it('goes on to the server step for a server recognised from the mail exchanger records', () => {
      propose('me@kleinfirma.ch');
      proposalRequest().flush(proposalOf({ source: 'MailExchanger', providerName: 'Hostpoint', host: 'imap.mail.hostpoint.ch' }));

      expect(flow.step()).toBe('server');
    });

    it('names an address the API refuses (400) and answers null', () => {
      const answer = propose();
      proposalRequest().flush(null, { status: 400, statusText: 'Bad Request' });

      expect(flow.errorKey()).toBe('mailbox-add.error.address');
      expect(answer.result()).toBeNull();
      expect(flow.step()).toBe('address');
      expect(flow.busy()).toBe(false);
    });

    it('says that Distill does not answer when the API is unreachable', () => {
      propose();
      proposalRequest().error(new ProgressEvent('error'));

      expect(flow.errorKey()).toBe('errors.unreachable');
    });

    it('notes an ended session (401) without a text of its own', () => {
      const answer = propose();
      proposalRequest().flush(null, { status: 401, statusText: 'Unauthorized' });

      expect(flow.sessionEnded()).toBe(true);
      expect(flow.errorKey()).toBeNull();
      expect(answer.result()).toBeNull();
      expect(flow.busy()).toBe(false);
    });

    it('sends no second proposal while one is open', () => {
      propose();
      let second = false;
      flow.propose('other@example.org').subscribe(() => (second = true));

      expect(http.match({ method: 'POST', url: PROPOSAL_URL }).length).toBe(1);
      expect(second).toBe(false);
    });
  });

  describe('the server', () => {
    it('freezes the confirmed server and goes on to the password step', () => {
      toPasswordStep();

      expect(flow.server()).toEqual(SERVER);
      expect(flow.step()).toBe('password');
    });

    it('goes back to the server step and to the address step', () => {
      toPasswordStep();

      flow.backToServer();
      expect(flow.step()).toBe('server');
      flow.backToAddress();
      expect(flow.step()).toBe('address');
    });

    it.each(['outlook.office365.com', 'outlook.office.com', 'imap-mail.outlook.com', 'smtp.office365.com', 'x.outlook.com', 'A.B.OFFICE365.COM'])(
      'does not offer the password step for the Microsoft mail server %s, says why, and freezes no server',
      (host) => {
        propose();
        proposalRequest().flush(proposalOf());

        flow.confirmServer({ ...SERVER, host });

        expect(flow.step()).toBe('server');
        expect(flow.server()).toBeNull();
        expect(flow.errorKey()).toBe('mailbox-add.error.microsoft-host');
      },
    );

    it('creates nothing for a Microsoft mail server even when create is called', () => {
      propose();
      proposalRequest().flush(proposalOf());
      flow.confirmServer({ ...SERVER, host: 'outlook.office365.com' });

      flow.create('Privat', 'secret');

      http.expectNone({ method: 'POST', url: CREATE_URL });
    });

    it('takes the refusal back when the next server is an ordinary one', () => {
      propose();
      proposalRequest().flush(proposalOf());
      flow.confirmServer({ ...SERVER, host: 'outlook.office365.com' });

      flow.confirmServer(SERVER);

      expect(flow.errorKey()).toBeNull();
      expect(flow.step()).toBe('password');
    });
  });

  describe('creating', () => {
    it('sends the name, exactly the confirmed server and the password, then tests the new mailbox', () => {
      toPasswordStep();

      flow.create('Privat', SECRET);

      expect(flow.busy()).toBe(true);
      const request = createRequest();
      expect(request.request.body).toEqual({ displayName: 'Privat', ...SERVER, password: SECRET });
      http.expectNone({ method: 'POST', url: TEST_URL });
      request.flush(NEW_ID);

      expect(flow.accountId()).toBe(NEW_ID);
      expect(flow.step()).toBe('checking');
      expect(flow.busy()).toBe(false);
      expect(flow.testing()).toBe(true);
      http.expectOne({ method: 'POST', url: TEST_URL }).flush({ ok: true, kind: 'Connected', messageCount: 12 });
      answerList();

      expect(flow.step()).toBe('result');
      expect(flow.testing()).toBe(false);
      expect(flow.outcome()).toEqual({ key: 'connection-test.kind.connected', ok: true, messageCount: 12 });
      expect(page.results()[NEW_ID]?.ok).toBe(true);
    });

    it('ends in the result when the test request fails, because the mailbox exists', () => {
      toPasswordStep();
      flow.create('Privat', SECRET);
      createRequest().flush(NEW_ID);

      http.expectOne({ method: 'POST', url: TEST_URL }).error(new ProgressEvent('error'));

      expect(flow.step()).toBe('result');
      expect(flow.outcome()).toEqual({ key: 'errors.unreachable', ok: false, messageCount: null });
      expect(flow.endedWithoutResult()).toBe(false);
    });

    it('notes that the test ended without a result when the session ended during it (401)', () => {
      toPasswordStep();
      flow.create('Privat', SECRET);
      createRequest().flush(NEW_ID);

      http.expectOne({ method: 'POST', url: TEST_URL }).flush(null, { status: 401, statusText: 'Unauthorized' });

      expect(flow.endedWithoutResult()).toBe(true);
    });

    it('says plainly that the mailbox exists already (422), stays on the password step and tests nothing', () => {
      toPasswordStep();
      flow.create('Privat', SECRET);

      createRequest().flush(null, { status: 422, statusText: 'Unprocessable Entity' });

      expect(flow.errorKey()).toBe('mailbox-add.error.duplicate');
      expect(flow.duplicate()).toBe(true);
      expect(flow.step()).toBe('password');
      expect(flow.accountId()).toBeNull();
      expect(flow.busy()).toBe(false);
      http.expectNone({ method: 'POST', url: TEST_URL });
    });

    it.each([
      [400, 'mailbox-add.error.invalid'],
      [500, 'errors.generic'],
      [0, 'errors.unreachable'],
    ])('names a refusal %i of the create with %s', (status, key) => {
      toPasswordStep();
      flow.create('Privat', SECRET);
      const request = createRequest();
      if (status === 0) {
        request.error(new ProgressEvent('error'));
      } else {
        request.flush(null, { status, statusText: 'failure' });
      }

      expect(flow.errorKey()).toBe(key);
      expect(flow.duplicate()).toBe(false);
      expect(flow.step()).toBe('password');
    });

    it('notes an ended session during the create (401) without a text and without being busy', () => {
      toPasswordStep();
      flow.create('Privat', SECRET);

      createRequest().flush(null, { status: 401, statusText: 'Unauthorized' });

      expect(flow.sessionEnded()).toBe(true);
      expect(flow.errorKey()).toBeNull();
      expect(flow.busy()).toBe(false);
    });

    it('sends only one create however often it is asked while the first runs', () => {
      toPasswordStep();

      flow.create('Privat', SECRET);
      flow.create('Privat', SECRET);

      expect(http.match({ method: 'POST', url: CREATE_URL }).length).toBe(1);
    });

    it('creates nothing before a server is confirmed', () => {
      propose();
      proposalRequest().flush(proposalOf());

      flow.create('Privat', SECRET);

      http.expectNone({ method: 'POST', url: CREATE_URL });
    });

    it('keeps the password in the request body only, never in a signal of the flow or the page', () => {
      toPasswordStep();
      flow.create('Privat', SECRET);
      expect(snapshot()).not.toContain(SECRET);
      createRequest().flush(NEW_ID);
      expect(snapshot()).not.toContain(SECRET);
      http.expectOne({ method: 'POST', url: TEST_URL }).flush({ ok: false, kind: 'AuthenticationFailed', messageCount: null });
      answerList();

      expect(snapshot()).not.toContain(SECRET);
    });

    it('keeps the password out of every signal after a refusal too', () => {
      toPasswordStep();
      flow.create('Privat', SECRET);
      createRequest().flush(null, { status: 422, statusText: 'Unprocessable Entity' });

      expect(snapshot()).not.toContain(SECRET);
    });
  });
});
