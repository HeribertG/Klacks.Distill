// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting, TestRequest } from '@angular/common/http/testing';
import { createEnvironmentInjector, EnvironmentInjector } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { SourceAccountSummary } from '../../domain/models/mailboxes/source-account-summary.interface';
import { MailboxPasswordChange } from './mailbox-password-change.interface';
import { MailboxConnectionSave } from './mailbox-connection-save.interface';
import { MailboxesPageService } from './mailboxes-page.service';
import { AccountAppearanceChange } from './account-appearance-change.interface';
import { AccountAppearanceSave } from './account-appearance-save.interface';
import { ProcessingModeChange } from './processing-mode-change.interface';
import { MastodonTokenRenewal } from './mastodon-token-renewal.interface';
import { SlackTokenRenewal } from './slack-token-renewal.interface';
import { StepBackChange } from './step-back-change.interface';

const LIST = '/api/source-accounts';
const TEST = '/api/source-accounts/a-1/test';
const PASSWORD = '/api/source-accounts/a-1/password';
const CONNECTION = '/api/source-accounts/a-1/connection';
const ACCOUNT = '/api/source-accounts/a-1';
const NO_CONTENT = { status: 204, statusText: 'No Content' };
const SECRET = 'hunter2-secret-password';

const account = (overrides: Partial<SourceAccountSummary> = {}): SourceAccountSummary => ({
  id: 'a-1',
  displayName: 'Privat',
  host: 'imap.example.org',
  userName: 'ich@example.org',
  folder: 'INBOX',
  isEnabled: true,
  lastSyncUtc: '2026-11-26T09:00:00Z',
  lastError: null,
  authKind: 'Password',
  needsSignIn: false,
  kind: 'Imap',
  processingMode: 'Distill',
  aiAllowed: true,
  notifyPreviewEnabled: true,
  includeBotMessages: true,
  ...overrides,
});

describe('MailboxesPageService', () => {
  let service: MailboxesPageService;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting(), MailboxesPageService] });
    service = TestBed.inject(MailboxesPageService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify({ ignoreCancelled: true }));

  const one = (method: string, url: string): TestRequest => http.expectOne({ method, url });
  const reload = (accounts: readonly SourceAccountSummary[] = [account()]): void => one('GET', LIST).flush(accounts);
  const snapshot = (): string =>
    JSON.stringify([
      service.accounts(),
      service.loading(),
      service.loadErrorKey(),
      service.activity(),
      service.results(),
      [...service.staleErrorIds()],
      service.actionErrorKey(),
    ]);

  describe('the list', () => {
    it('loads the mailboxes and says that it is loading until they arrive', () => {
      service.load();
      expect(service.loading()).toBe(true);

      reload([account(), account({ id: 'a-2', displayName: 'Arbeit' })]);

      expect(service.loading()).toBe(false);
      expect(service.accounts().map((item) => item.displayName)).toEqual(['Privat', 'Arbeit']);
      expect(service.loadErrorKey()).toBeNull();
    });

    it('says that Distill does not answer when the list cannot be loaded, and keeps the list it had', () => {
      service.load();
      reload();

      service.load();
      one('GET', LIST).error(new ProgressEvent('error'));

      expect(service.loadErrorKey()).toBe('errors.unreachable');
      expect(service.accounts().length).toBe(1);
    });

    it('does not let a slow older answer overwrite a newer one', () => {
      service.load();
      const older = one('GET', LIST);
      service.load();
      expect(older.cancelled).toBe(true);
      one('GET', LIST).flush([account({ displayName: 'Neu' })]);

      expect(service.accounts().map((item) => item.displayName)).toEqual(['Neu']);
    });
  });

  describe('after the page has ended', () => {
    const endedPage = (): { page: MailboxesPageService; end: () => void } => {
      const injector = createEnvironmentInjector([MailboxesPageService], TestBed.inject(EnvironmentInjector));
      return { page: injector.get(MailboxesPageService), end: () => injector.destroy() };
    };

    it('says that it is gone only once the page ended', () => {
      const { page, end } = endedPage();
      expect(page.gone()).toBe(false);

      end();

      expect(page.gone()).toBe(true);
    });

    it('does not leave a mailbox busy when a test is asked for after the page ended', () => {
      const { page, end } = endedPage();
      end();

      page.test('a-1');

      expect(page.activity()['a-1']).toBeUndefined();
      expect(page.activity()).toEqual({});
      http.expectNone({ method: 'POST', url: TEST });
    });

    it('ends the busy state when the page ends while the test runs, and cancels the request', () => {
      const { page, end } = endedPage();
      page.test('a-1');
      const open = one('POST', TEST);
      expect(page.activity()['a-1']).toBe('testing');

      end();

      expect(open.cancelled).toBe(true);
      expect(page.activity()['a-1']).toBeUndefined();
    });
  });

  describe('the connection test', () => {
    it('marks the mailbox as busy until the answer is in and shows the answer in plain words', () => {
      service.test('a-1');

      expect(service.activity()['a-1']).toBe('testing');
      one('POST', TEST).flush({ ok: false, kind: 'TlsFailed', messageCount: null });
      reload();

      expect(service.activity()['a-1']).toBeUndefined();
      expect(service.results()['a-1']).toEqual({ key: 'connection-test.kind.tls-failed', ok: false, messageCount: null });
    });

    it('shows a connected mailbox with the number of mails and reads the list again', () => {
      service.test('a-1');
      one('POST', TEST).flush({ ok: true, kind: 'Connected', messageCount: 42 });
      reload();

      expect(service.results()['a-1']).toEqual({ key: 'connection-test.kind.connected', ok: true, messageCount: 42 });
    });

    it('reads the test answer of a Slack account in Slack words', () => {
      service.load();
      reload([account({ kind: 'Slack', authKind: 'SlackUserToken', host: 'team.slack.com', userName: 'anna', folder: '' })]);

      service.test('a-1');
      one('POST', TEST).flush({ ok: true, kind: 'Connected', messageCount: null });
      reload();

      expect(service.results()['a-1']).toEqual({ key: 'connection-test.kind.slack-connected', ok: true, messageCount: null });
    });

    it('starts only one test per mailbox, however often it is asked', () => {
      service.test('a-1');
      service.test('a-1');
      service.test('a-1');

      const requests = http.match({ method: 'POST', url: TEST });
      expect(requests.length).toBe(1);
      expect(service.activity()['a-1']).toBe('testing');
      requests[0].flush({ ok: true, kind: 'Connected', messageCount: 1 });
      reload();
    });

    it('lets two different mailboxes be tested at the same time', () => {
      service.test('a-1');
      service.test('a-2');

      expect(service.activity()).toEqual({ 'a-1': 'testing', 'a-2': 'testing' });
      one('POST', TEST).flush({ ok: true, kind: 'Connected', messageCount: 1 });
      one('POST', '/api/source-accounts/a-2/test').flush({ ok: true, kind: 'Connected', messageCount: 1 });
      http.match({ method: 'GET', url: LIST }).filter((request) => !request.cancelled).forEach((request) => request.flush([]));
    });

    it('forgets the old result as soon as a new test starts', () => {
      service.test('a-1');
      one('POST', TEST).flush({ ok: false, kind: 'Failed', messageCount: null });
      reload();
      expect(service.results()['a-1']).toBeDefined();

      service.test('a-1');
      expect(service.results()['a-1']).toBeUndefined();
      one('POST', TEST).flush({ ok: true, kind: 'Connected', messageCount: 1 });
      reload();
    });

    it('shows the general failure text for a kind it does not know', () => {
      service.test('a-1');
      one('POST', TEST).flush({ ok: false, kind: 'SomethingNew', messageCount: null });
      reload();

      expect(service.results()['a-1'].key).toBe('connection-test.kind.failed');
    });

    it('says that Distill does not answer when the test request fails, and does not read the list again', () => {
      service.test('a-1');
      one('POST', TEST).error(new ProgressEvent('error'));

      expect(service.results()['a-1']).toEqual({ key: 'errors.unreachable', ok: false, messageCount: null });
      expect(service.activity()['a-1']).toBeUndefined();
    });

    it('answers a 404 with a page message that stays after the list is read again, and reads the list again', () => {
      service.test('a-1');
      one('POST', TEST).flush(null, { status: 404, statusText: 'Not Found' });
      expect(service.actionErrorKey()).toBe('mailboxes.error.gone');
      reload([]);

      expect(service.accounts()).toEqual([]);
      expect(service.actionErrorKey()).toBe('mailboxes.error.gone');
    });

    it('shows nothing for a 401 (the sign-in page takes over)', () => {
      service.test('a-1');
      one('POST', TEST).flush(null, { status: 401, statusText: 'Unauthorized' });

      expect(service.results()['a-1']).toBeUndefined();
      expect(service.actionErrorKey()).toBeNull();
      expect(service.activity()['a-1']).toBeUndefined();
    });

    it('names the generic text for any status nobody expects', () => {
      service.test('a-1');
      one('POST', TEST).flush(null, { status: 500, statusText: 'Server Error' });

      expect(service.results()['a-1'].key).toBe('errors.generic');
    });
  });

  describe('an error that is still in the list after a successful test', () => {
    it('is reported when the list read after the test still shows the old error', () => {
      service.test('a-1');
      one('POST', TEST).flush({ ok: true, kind: 'Connected', messageCount: 5 });
      reload([account({ lastError: 'AuthenticationException' })]);

      expect([...service.staleErrorIds()]).toEqual(['a-1']);
    });

    it('is not reported when the list is clean', () => {
      service.test('a-1');
      one('POST', TEST).flush({ ok: true, kind: 'Connected', messageCount: 5 });
      reload([account({ lastError: null })]);

      expect([...service.staleErrorIds()]).toEqual([]);
    });

    it('is not reported when the list only shows a warning of a Slack account', () => {
      const slack = account({ kind: 'Slack', authKind: 'SlackUserToken', lastError: 'SlackRateLimited' });
      service.load();
      reload([slack]);

      service.test('a-1');
      one('POST', TEST).flush({ ok: true, kind: 'Connected', messageCount: null });
      reload([slack]);

      expect([...service.staleErrorIds()]).toEqual([]);
    });

    it('is not reported after a test that failed', () => {
      service.test('a-1');
      one('POST', TEST).flush({ ok: false, kind: 'AuthenticationFailed', messageCount: null });
      reload([account({ lastError: 'AuthenticationException' })]);

      expect([...service.staleErrorIds()]).toEqual([]);
    });

    it('is not reported before the list read after the test has arrived', () => {
      service.test('a-1');
      one('POST', TEST).flush({ ok: true, kind: 'Connected', messageCount: 5 });

      expect([...service.staleErrorIds()]).toEqual([]);
      reload([account({ lastError: 'AuthenticationException' })]);
    });

    it('goes away when the next test starts', () => {
      service.test('a-1');
      one('POST', TEST).flush({ ok: true, kind: 'Connected', messageCount: 5 });
      reload([account({ lastError: 'AuthenticationException' })]);

      service.test('a-1');
      expect([...service.staleErrorIds()]).toEqual([]);
      one('POST', TEST).flush({ ok: true, kind: 'Connected', messageCount: 5 });
      reload();
    });
  });

  describe('delete', () => {
    it('removes the mailbox, answers true and reads the list again', () => {
      let answer: boolean | undefined;
      service.remove('a-1').subscribe((removed) => (answer = removed));

      expect(service.activity()['a-1']).toBe('deleting');
      one('DELETE', ACCOUNT).flush(null, NO_CONTENT);
      reload([]);

      expect(answer).toBe(true);
      expect(service.activity()['a-1']).toBeUndefined();
      expect(service.accounts()).toEqual([]);
      expect(service.actionErrorKey()).toBeNull();
    });

    it('answers false with the page message and reads the list again on a 404', () => {
      let answer: boolean | undefined;
      service.remove('a-1').subscribe((removed) => (answer = removed));
      one('DELETE', ACCOUNT).flush(null, { status: 404, statusText: 'Not Found' });
      reload([]);

      expect(answer).toBe(false);
      expect(service.actionErrorKey()).toBe('mailboxes.error.gone');
    });

    it('answers false with the generic text on any other failure and does not read the list again', () => {
      let answer: boolean | undefined;
      service.remove('a-1').subscribe((removed) => (answer = removed));
      one('DELETE', ACCOUNT).flush(null, { status: 500, statusText: 'Server Error' });

      expect(answer).toBe(false);
      expect(service.actionErrorKey()).toBe('errors.generic');
    });

    it('says nothing for a 401', () => {
      service.remove('a-1').subscribe();
      one('DELETE', ACCOUNT).flush(null, { status: 401, statusText: 'Unauthorized' });

      expect(service.actionErrorKey()).toBeNull();
    });

    it('puts the Devices notice on the page when Distill could not end its Telegram session, until the next action', () => {
      service.remove('a-1').subscribe();
      one('DELETE', ACCOUNT).flush(null, { ...NO_CONTENT, headers: { 'X-Distill-Remote-Logout': 'failed' } });
      reload([]);

      expect(service.noticeKey()).toBe('mailboxes.delete.remote-logout-failed');
      expect(service.actionErrorKey()).toBeNull();

      service.clearActionError();
      expect(service.noticeKey()).toBeNull();
    });

    it.each([['done'], [null]])('puts no notice on the page for the header %j', (header) => {
      service.remove('a-1').subscribe();
      const headers: Record<string, string> = header === null ? {} : { 'X-Distill-Remote-Logout': header };
      one('DELETE', ACCOUNT).flush(null, { ...NO_CONTENT, headers });
      reload([]);

      expect(service.noticeKey()).toBeNull();
    });

    it('clears an old notice when the next action begins', () => {
      service.remove('a-1').subscribe();
      one('DELETE', ACCOUNT).flush(null, { ...NO_CONTENT, headers: { 'X-Distill-Remote-Logout': 'failed' } });
      reload([account({ id: 'a-2' })]);

      service.test('a-2');
      expect(service.noticeKey()).toBeNull();
      one('POST', '/api/source-accounts/a-2/test').flush({ ok: true, kind: 'Connected', messageCount: 1 });
      reload([account({ id: 'a-2' })]);
    });

    it('puts no notice on the page when the removal itself fails', () => {
      service.remove('a-1').subscribe();
      one('DELETE', ACCOUNT).flush(null, { status: 500, statusText: 'Server Error', headers: { 'X-Distill-Remote-Logout': 'failed' } });

      expect(service.noticeKey()).toBeNull();
      expect(service.actionErrorKey()).toBe('errors.generic');
    });

    it('sends only one request however often it is asked while the first runs', () => {
      service.remove('a-1').subscribe();
      service.remove('a-1').subscribe();

      expect(http.match({ method: 'DELETE', url: ACCOUNT }).length).toBe(1);
    });

    it('does not delete a mailbox that is being tested', () => {
      service.test('a-1');
      let emitted = false;
      service.remove('a-1').subscribe(() => (emitted = true));

      http.expectNone({ method: 'DELETE', url: ACCOUNT });
      expect(emitted).toBe(false);
      one('POST', TEST).flush({ ok: true, kind: 'Connected', messageCount: 1 });
      reload();
    });
  });

  describe('change the connection', () => {
    const SETTINGS = { host: 'imap.example.org', port: 143, useSsl: false, userName: 'ich@example.org' };
    const change = (password: string | null = null): { result: () => MailboxConnectionSave | undefined } => {
      let result: MailboxConnectionSave | undefined;
      service.changeConnection('a-1', { ...SETTINGS, password }).subscribe((value) => (result = value));
      return { result: () => result };
    };

    it('sends the settings once and, when they are stored, makes the test the result of the row and reads the list again', () => {
      const outcome = change();

      expect(service.activity()['a-1']).toBe('saving-connection');
      const put = one('PUT', CONNECTION);
      expect(put.request.body).toEqual({ ...SETTINGS, password: null });
      put.flush({ saved: true, test: { ok: true, kind: 'Connected', messageCount: 4 } });
      reload();

      expect(outcome.result()).toEqual({ saved: true, errorKey: null, outcome: { key: 'connection-test.kind.connected', ok: true, messageCount: 4 } });
      expect(service.results()['a-1'].ok).toBe(true);
      expect(service.activity()['a-1']).toBeUndefined();
      http.expectNone({ method: 'POST', url: TEST });
    });

    it('hands back the test of settings that were not stored, without making it the result of the row or reading the list', () => {
      const outcome = change(SECRET);
      one('PUT', CONNECTION).flush({ saved: false, test: { ok: false, kind: 'AuthenticationFailed', messageCount: null } });

      http.expectNone({ method: 'GET', url: LIST });
      expect(outcome.result()).toEqual({
        saved: false,
        errorKey: null,
        outcome: { key: 'connection-test.kind.authentication-failed', ok: false, messageCount: null },
      });
      expect(service.results()['a-1']).toBeUndefined();
      expect(service.activity()['a-1']).toBeUndefined();
    });

    it.each([
      [400, 'mailbox-connection.error.invalid'],
      [422, 'mailbox-connection.error.duplicate'],
    ])('names a refusal (%s)', (status, key) => {
      const outcome = change();
      one('PUT', CONNECTION).flush(null, { status, statusText: 'Refused' });

      expect(outcome.result()).toEqual({ saved: false, errorKey: key, outcome: null });
    });

    it('names a mailbox that is not a password mailbox (409) and reads the list again', () => {
      const outcome = change();
      one('PUT', CONNECTION).flush(null, { status: 409, statusText: 'Conflict' });
      reload();

      expect(outcome.result()).toEqual({ saved: false, errorKey: 'mailbox-connection.error.not-password', outcome: null });
    });

    it('names a mailbox that is gone (404), puts the message on the page and reads the list again', () => {
      const outcome = change();
      one('PUT', CONNECTION).flush(null, { status: 404, statusText: 'Not Found' });
      reload([]);

      expect(outcome.result()).toEqual({ saved: false, errorKey: 'mailboxes.error.gone', outcome: null });
      expect(service.actionErrorKey()).toBe('mailboxes.error.gone');
    });

    it('says nothing for a 401', () => {
      const outcome = change();
      one('PUT', CONNECTION).flush(null, { status: 401, statusText: 'Unauthorized' });

      expect(outcome.result()).toEqual({ saved: false, errorKey: null, outcome: null });
    });

    it('does not start a second change, a password change or a test of the same mailbox while one runs', () => {
      change();
      let second = false;
      service.changeConnection('a-1', { ...SETTINGS, password: null }).subscribe(() => (second = true));
      service.changePassword('a-1', SECRET).subscribe(() => (second = true));
      service.test('a-1');

      expect(http.match({ method: 'PUT', url: CONNECTION }).length).toBe(1);
      http.expectNone({ method: 'PUT', url: PASSWORD });
      http.expectNone({ method: 'POST', url: TEST });
      expect(second).toBe(false);
    });

    it('never keeps the password: it is in the request body only, not in any signal of the page', () => {
      const outcome = change(SECRET);
      expect(snapshot()).not.toContain(SECRET);
      one('PUT', CONNECTION).flush({ saved: true, test: { ok: true, kind: 'Connected', messageCount: 1 } });
      reload();

      expect(snapshot()).not.toContain(SECRET);
      expect(JSON.stringify(outcome.result())).not.toContain(SECRET);
    });
  });

  describe('change the password', () => {
    const change = (): { result: () => MailboxPasswordChange | undefined } => {
      let result: MailboxPasswordChange | undefined;
      service.changePassword('a-1', SECRET).subscribe((value) => (result = value));
      return { result: () => result };
    };

    it('stores the password, then tests the connection, and answers with that test', () => {
      const outcome = change();

      expect(service.activity()['a-1']).toBe('saving-password');
      const put = one('PUT', PASSWORD);
      expect(put.request.body).toEqual({ password: SECRET });
      http.expectNone({ method: 'POST', url: TEST });
      put.flush(null, NO_CONTENT);
      one('POST', TEST).flush({ ok: true, kind: 'Connected', messageCount: 7 });
      reload();

      expect(outcome.result()).toEqual({
        stored: true,
        errorKey: null,
        outcome: { key: 'connection-test.kind.connected', ok: true, messageCount: 7 },
      });
      expect(service.activity()['a-1']).toBeUndefined();
      expect(service.results()['a-1'].ok).toBe(true);
    });

    it('says that the password is stored even though the test failed, and keeps the failed test as the result', () => {
      const outcome = change();
      one('PUT', PASSWORD).flush(null, NO_CONTENT);
      one('POST', TEST).flush({ ok: false, kind: 'AuthenticationFailed', messageCount: null });
      reload();

      expect(outcome.result()).toEqual({
        stored: true,
        errorKey: null,
        outcome: { key: 'connection-test.kind.authentication-failed', ok: false, messageCount: null },
      });
    });

    it('says that the password is stored when only the test request fails', () => {
      const outcome = change();
      one('PUT', PASSWORD).flush(null, NO_CONTENT);
      one('POST', TEST).error(new ProgressEvent('error'));

      expect(outcome.result()?.stored).toBe(true);
      expect(outcome.result()?.outcome?.key).toBe('errors.unreachable');
    });

    it('does not test a Microsoft mailbox (409), names the reason and reads the list again', () => {
      const outcome = change();
      one('PUT', PASSWORD).flush(null, { status: 409, statusText: 'Conflict' });
      http.expectNone({ method: 'POST', url: TEST });
      reload();

      expect(outcome.result()).toEqual({ stored: false, errorKey: 'mailbox-password.error.microsoft', outcome: null });
    });

    it('names a password the API refuses (400)', () => {
      const outcome = change();
      one('PUT', PASSWORD).flush(null, { status: 400, statusText: 'Bad Request' });

      expect(outcome.result()).toEqual({ stored: false, errorKey: 'mailbox-password.error.invalid', outcome: null });
    });

    it('names a mailbox that is gone (404), puts the message on the page and reads the list again', () => {
      const outcome = change();
      one('PUT', PASSWORD).flush(null, { status: 404, statusText: 'Not Found' });
      reload([]);

      expect(outcome.result()).toEqual({ stored: false, errorKey: 'mailboxes.error.gone', outcome: null });
      expect(service.actionErrorKey()).toBe('mailboxes.error.gone');
    });

    it('says nothing for a 401', () => {
      const outcome = change();
      one('PUT', PASSWORD).flush(null, { status: 401, statusText: 'Unauthorized' });

      expect(outcome.result()).toEqual({ stored: false, errorKey: null, outcome: null });
    });

    it('does not start a second change or a test of the same mailbox while one runs', () => {
      change();
      let second = false;
      service.changePassword('a-1', SECRET).subscribe(() => (second = true));
      service.test('a-1');

      expect(http.match({ method: 'PUT', url: PASSWORD }).length).toBe(1);
      http.expectNone({ method: 'POST', url: TEST });
      expect(second).toBe(false);
    });

    it('keeps the mailbox busy during the test that follows, so a click on the row cannot start a second test', () => {
      change();
      one('PUT', PASSWORD).flush(null, NO_CONTENT);
      service.test('a-1');

      expect(http.match({ method: 'POST', url: TEST }).length).toBe(1);
    });

    it('never keeps the password: it is in the request body only, not in any signal of the page', () => {
      change();
      expect(snapshot()).not.toContain(SECRET);
      one('PUT', PASSWORD).flush(null, NO_CONTENT);
      expect(snapshot()).not.toContain(SECRET);
      one('POST', TEST).flush({ ok: false, kind: 'AuthenticationFailed', messageCount: null });
      reload([account({ lastError: 'AuthenticationException' })]);

      expect(snapshot()).not.toContain(SECRET);
    });

    it('never keeps the password after a refusal either', () => {
      change();
      one('PUT', PASSWORD).flush(null, { status: 400, statusText: 'Bad Request' });

      expect(snapshot()).not.toContain(SECRET);
    });
  });

  describe('renewing the key of a Slack account', () => {
    const RENEW = '/api/slack-accounts/a-1/token';
    const TOKEN = 'xoxp-1111-2222-3333-secret';
    const renew = (): (() => SlackTokenRenewal | undefined) => {
      let result: SlackTokenRenewal | undefined;
      service.renewSlackToken('a-1', TOKEN).subscribe((answer) => (result = answer));
      return () => result;
    };

    it('sends the token as the only field, marks the account busy, reads the list again and says the key is stored', () => {
      const result = renew();
      expect(service.activity()['a-1']).toBe('renewing-token');

      const request = one('PUT', RENEW);
      expect(request.request.body).toEqual({ userToken: TOKEN });
      request.flush(null, NO_CONTENT);
      reload();

      expect(result()).toEqual({ stored: true, refusal: null });
      expect(service.activity()['a-1']).toBeUndefined();
    });

    it('sends nothing while another action runs on the same account', () => {
      service.test('a-1');

      const result = renew();

      http.expectNone({ method: 'PUT', url: RENEW });
      expect(result()).toBeUndefined();
      one('POST', TEST).flush({ ok: true, kind: 'Connected', messageCount: 1 });
      reload();
    });

    it('names the known missing permissions of a 412', () => {
      const result = renew();
      one('PUT', RENEW).flush({ missingScopes: ['im:history'] }, { status: 412, statusText: 'Precondition Failed' });

      expect(result()).toEqual({ stored: false, refusal: { key: 'slack-token.error.missing-scopes', missingScopes: ['im:history'], retryAfterSeconds: null } });
    });

    it('says that the key belongs to another workspace or person (422) and leaves the page as it is', () => {
      const result = renew();
      one('PUT', RENEW).flush(null, { status: 422, statusText: 'Unprocessable Entity' });

      expect(result()?.refusal?.key).toBe('slack-token.error.other-identity');
      expect(service.actionErrorKey()).toBeNull();
      http.expectNone({ method: 'GET', url: LIST });
    });

    it('says on the page that the account is gone (404) and reads the list again', () => {
      const result = renew();
      one('PUT', RENEW).flush(null, { status: 404, statusText: 'Not Found' });
      reload([]);

      expect(result()?.refusal?.key).toBe('mailboxes.error.gone');
      expect(service.actionErrorKey()).toBe('mailboxes.error.gone');
    });

    it('reads the list again when the account is not a Slack account (409)', () => {
      const result = renew();
      one('PUT', RENEW).flush(null, { status: 409, statusText: 'Conflict' });
      reload();

      expect(result()?.refusal?.key).toBe('slack-token.error.not-slack');
    });

    it('gives no text when the session ended (401)', () => {
      const result = renew();
      one('PUT', RENEW).flush(null, { status: 401, statusText: 'Unauthorized' });

      expect(result()).toEqual({ stored: false, refusal: null });
    });

    it('never keeps the token in the state of the page', () => {
      renew();
      one('PUT', RENEW).flush(null, NO_CONTENT);
      reload();

      expect(snapshot()).not.toContain(TOKEN);
    });

    it('never keeps the token in the state of the page after a refusal either', () => {
      renew();
      one('PUT', RENEW).flush(null, { status: 424, statusText: 'Failed Dependency' });

      expect(snapshot()).not.toContain(TOKEN);
    });
  });

  describe('renewing the key of a Mastodon account', () => {
    const RENEW = '/api/mastodon-accounts/a-1/token';
    const TOKEN = 'AbCdEf0123456789secretToken';
    const NONE = { missingScopes: [], writableScopes: [], retryAfterSeconds: null };
    const renew = (): (() => MastodonTokenRenewal | undefined) => {
      let result: MastodonTokenRenewal | undefined;
      service.renewMastodonToken('a-1', TOKEN).subscribe((answer) => (result = answer));
      return () => result;
    };

    it('sends the token as the only field, marks the account busy, reads the list again and says the key is stored', () => {
      const result = renew();
      expect(service.activity()['a-1']).toBe('renewing-token');

      const request = one('PUT', RENEW);
      expect(request.request.body).toEqual({ accessToken: TOKEN });
      request.flush(null, NO_CONTENT);
      reload();

      expect(result()).toEqual({ stored: true, refusal: null });
      expect(service.activity()['a-1']).toBeUndefined();
    });

    it('sends nothing while another action runs on the same account', () => {
      service.test('a-1');

      const result = renew();

      http.expectNone({ method: 'PUT', url: RENEW });
      expect(result()).toBeUndefined();
      one('POST', TEST).flush({ ok: true, kind: 'Connected', messageCount: 1 });
      reload();
    });

    it('names the missing and the writable rights of a 412', () => {
      const result = renew();
      one('PUT', RENEW).flush({ missingScopes: ['profile'], writableScopes: ['write:statuses'] }, { status: 412, statusText: 'Precondition Failed' });

      expect(result()).toEqual({
        stored: false,
        refusal: { key: 'mastodon-token.error.scopes-both', missingScopes: ['profile'], writableScopes: ['write:statuses'], retryAfterSeconds: null },
      });
    });

    it('says that the key belongs to another account or instance (422) and leaves the page as it is', () => {
      const result = renew();
      one('PUT', RENEW).flush(null, { status: 422, statusText: 'Unprocessable Entity' });

      expect(result()).toEqual({ stored: false, refusal: { key: 'mastodon-token.error.other-identity', ...NONE } });
      expect(service.actionErrorKey()).toBeNull();
      http.expectNone({ method: 'GET', url: LIST });
    });

    it('says on the page that the account is gone (404) and reads the list again', () => {
      const result = renew();
      one('PUT', RENEW).flush(null, { status: 404, statusText: 'Not Found' });
      reload([]);

      expect(result()?.refusal?.key).toBe('mailboxes.error.gone');
      expect(service.actionErrorKey()).toBe('mailboxes.error.gone');
    });

    it('reads the list again when the account is not a Mastodon account (409)', () => {
      const result = renew();
      one('PUT', RENEW).flush(null, { status: 409, statusText: 'Conflict' });
      reload();

      expect(result()?.refusal?.key).toBe('mastodon-token.error.not-mastodon');
    });

    it('keeps the wait of a 429', () => {
      const result = renew();
      one('PUT', RENEW).flush(null, { status: 429, statusText: 'Too Many Requests', headers: { 'Retry-After': '45' } });

      expect(result()?.refusal).toEqual({ key: 'mastodon-token.error.rate-limited-wait', missingScopes: [], writableScopes: [], retryAfterSeconds: 45 });
    });

    it('gives no text when the session ended (401)', () => {
      const result = renew();
      one('PUT', RENEW).flush(null, { status: 401, statusText: 'Unauthorized' });

      expect(result()).toEqual({ stored: false, refusal: null });
    });

    it('never keeps the token in the state of the page, after a success and after a refusal', () => {
      renew();
      one('PUT', RENEW).flush(null, NO_CONTENT);
      reload();
      expect(snapshot()).not.toContain(TOKEN);

      renew();
      one('PUT', RENEW).flush(null, { status: 424, statusText: 'Failed Dependency' });

      expect(snapshot()).not.toContain(TOKEN);
    });
  });

  describe('changing the name and the icon', () => {
    const NAME = '/api/source-accounts/a-1/display-name';
    const ICON = '/api/source-accounts/a-1/icon';
    const change = (request: AccountAppearanceChange): (() => AccountAppearanceSave | undefined) => {
      let result: AccountAppearanceSave | undefined;
      service.changeAppearance('a-1', request).subscribe((answer) => (result = answer));
      return () => result;
    };

    it('sends the name first and then the icon, marks the account busy, reads the list again and says it is stored', () => {
      const result = change({ displayName: 'Arbeit', iconKey: 'mail-at' });
      expect(service.activity()['a-1']).toBe('saving-appearance');

      http.expectNone({ method: 'PUT', url: ICON });
      one('PUT', NAME).flush(null, NO_CONTENT);
      const icon = one('PUT', ICON);
      expect(icon.request.body).toEqual({ iconKey: 'mail-at' });
      icon.flush(null, NO_CONTENT);
      reload();

      expect(result()).toEqual({ stored: true, errorKey: null });
      expect(service.activity()['a-1']).toBeUndefined();
    });

    it('sends only the icon when only the icon is given', () => {
      const result = change({ iconKey: null });

      http.expectNone({ method: 'PUT', url: NAME });
      const icon = one('PUT', ICON);
      expect(icon.request.body).toEqual({ iconKey: null });
      icon.flush(null, NO_CONTENT);
      reload();
      expect(result()).toEqual({ stored: true, errorKey: null });
    });

    it('sends nothing while another action runs on the same account', () => {
      service.test('a-1');

      const result = change({ displayName: 'Arbeit' });

      http.expectNone({ method: 'PUT', url: NAME });
      expect(result()).toBeUndefined();
      one('POST', TEST).flush({ ok: true, kind: 'Connected', messageCount: 1 });
      reload();
    });

    it('reads the list again when the icon fails after the name was stored, and says why', () => {
      const result = change({ displayName: 'Arbeit', iconKey: 'mail-at' });
      one('PUT', NAME).flush(null, NO_CONTENT);
      one('PUT', ICON).flush(null, { status: 400, statusText: 'Bad Request' });
      reload();

      expect(result()).toEqual({ stored: false, errorKey: 'account-appearance.error.invalid' });
      expect(service.activity()['a-1']).toBeUndefined();
    });

    it('says on the page that the account is gone (404)', () => {
      const result = change({ displayName: 'Arbeit' });
      one('PUT', NAME).flush(null, { status: 404, statusText: 'Not Found' });
      reload();

      expect(result()).toEqual({ stored: false, errorKey: 'mailboxes.error.gone' });
      expect(service.actionErrorKey()).toBe('mailboxes.error.gone');
    });

    it('gives no text and reads nothing again when the session ended (401)', () => {
      const result = change({ displayName: 'Arbeit' });
      one('PUT', NAME).flush(null, { status: 401, statusText: 'Unauthorized' });

      http.expectNone({ method: 'GET', url: LIST });
      expect(result()).toEqual({ stored: false, errorKey: null });
    });
  });

  describe('changing the processing mode', () => {
    const MODE = '/api/source-accounts/a-1/processing-mode';
    const change = (): (() => ProcessingModeChange | undefined) => {
      let result: ProcessingModeChange | undefined;
      service.changeProcessingMode('a-1', { mode: 'NotifyOnly', notifyPreviewEnabled: false }).subscribe((answer) => (result = answer));
      return () => result;
    };

    it('sends mode and preview switch, marks the account busy, reads the list again and says it is stored', () => {
      const result = change();
      expect(service.activity()['a-1']).toBe('saving-mode');

      const request = one('PUT', MODE);
      expect(request.request.body).toEqual({ mode: 'NotifyOnly', notifyPreviewEnabled: false });
      request.flush(null, NO_CONTENT);
      reload();

      expect(result()).toEqual({ stored: true, errorKey: null });
      expect(service.activity()['a-1']).toBeUndefined();
    });

    it('sends nothing while another action runs on the same account', () => {
      service.test('a-1');

      const result = change();

      http.expectNone({ method: 'PUT', url: MODE });
      expect(result()).toBeUndefined();
      one('POST', TEST).flush({ ok: true, kind: 'Connected', messageCount: 1 });
      reload();
    });

    it('says that the setting is not allowed (409) and reads the list again', () => {
      const result = change();
      one('PUT', MODE).flush(null, { status: 409, statusText: 'Conflict' });
      reload();

      expect(result()).toEqual({ stored: false, errorKey: 'processing-mode.error.not-allowed' });
    });

    it('says on the page that the account is gone (404)', () => {
      const result = change();
      one('PUT', MODE).flush(null, { status: 404, statusText: 'Not Found' });
      reload([]);

      expect(result()).toEqual({ stored: false, errorKey: 'mailboxes.error.gone' });
      expect(service.actionErrorKey()).toBe('mailboxes.error.gone');
    });

    it('gives no text when the session ended (401)', () => {
      const result = change();
      one('PUT', MODE).flush(null, { status: 401, statusText: 'Unauthorized' });

      expect(result()).toEqual({ stored: false, errorKey: null });
    });
  });

  describe('switching whether read notes step back', () => {
    const STEP_BACK = '/api/source-accounts/a-1/step-back-when-read';
    const change = (): (() => StepBackChange | undefined) => {
      let result: StepBackChange | undefined;
      service.changeStepBackWhenRead('a-1', false).subscribe((answer) => (result = answer));
      return () => result;
    };

    it('sends the switch, marks the account busy, reads the list again and says it is stored', () => {
      const result = change();
      expect(service.activity()['a-1']).toBe('saving-step-back');

      const request = one('PUT', STEP_BACK);
      expect(request.request.body).toEqual({ enabled: false });
      request.flush(null, NO_CONTENT);
      reload();

      expect(result()).toEqual({ stored: true, errorKey: null });
      expect(service.activity()['a-1']).toBeUndefined();
    });

    it('sends nothing while another action runs on the same account', () => {
      service.test('a-1');

      const result = change();

      http.expectNone({ method: 'PUT', url: STEP_BACK });
      expect(result()).toBeUndefined();
      one('POST', TEST).flush({ ok: true, kind: 'Connected', messageCount: 1 });
      reload();
    });

    it('says on the page that the account is gone (404) and reads the list again', () => {
      const result = change();
      one('PUT', STEP_BACK).flush(null, { status: 404, statusText: 'Not Found' });
      reload([]);

      expect(result()).toEqual({ stored: false, errorKey: 'mailboxes.error.gone' });
      expect(service.actionErrorKey()).toBe('mailboxes.error.gone');
    });

    it('gives the generic text for any other refusal', () => {
      const result = change();
      one('PUT', STEP_BACK).flush(null, { status: 500, statusText: 'Server Error' });

      expect(result()).toEqual({ stored: false, errorKey: 'errors.generic' });
    });

    it('gives no text when the session ended (401)', () => {
      const result = change();
      one('PUT', STEP_BACK).flush(null, { status: 401, statusText: 'Unauthorized' });

      expect(result()).toEqual({ stored: false, errorKey: null });
    });
  });
});
