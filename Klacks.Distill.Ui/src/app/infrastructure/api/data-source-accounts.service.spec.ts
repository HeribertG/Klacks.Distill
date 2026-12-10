// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { ConnectionTestResult } from '../../domain/models/mailboxes/connection-test-result.interface';
import { MailboxProposal } from '../../domain/models/mailboxes/mailbox-proposal.interface';
import { SourceAccountSummary } from '../../domain/models/mailboxes/source-account-summary.interface';
import { DataSourceAccountsService } from './data-source-accounts.service';

describe('DataSourceAccountsService', () => {
  let service: DataSourceAccountsService;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    service = TestBed.inject(DataSourceAccountsService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it('lists the mailboxes with GET /api/source-accounts', () => {
    let accounts: readonly SourceAccountSummary[] | undefined;
    service.list().subscribe((list) => (accounts = list));

    const request = http.expectOne({ method: 'GET', url: '/api/source-accounts' });
    request.flush([
      {
        id: 'a-1',
        displayName: 'Privat',
        host: 'imap.example.org',
        userName: 'me@example.org',
        folder: 'INBOX',
        isEnabled: true,
        lastSyncUtc: null,
        lastError: null,
        authKind: 'Password',
        needsSignIn: false,
        kind: 'Imap',
        processingMode: 'Distill',
        aiAllowed: true,
        notifyPreviewEnabled: true,
        includeBotMessages: true,
      },
    ]);

    expect(accounts?.map((account) => account.displayName)).toEqual(['Privat']);
  });

  it('tests the connection with POST /api/source-accounts/{id}/test and no body', () => {
    let result: ConnectionTestResult | undefined;
    service.test('a-1').subscribe((answer) => (result = answer));

    const request = http.expectOne({ method: 'POST', url: '/api/source-accounts/a-1/test' });
    expect(request.request.body).toBeNull();
    request.flush({ ok: false, kind: 'TlsFailed', messageCount: null });

    expect(result).toEqual({ ok: false, kind: 'TlsFailed', messageCount: null });
  });

  it('releases one more try with POST /api/source-accounts/{id}/sign-in-halt/release and no body', () => {
    let released = false;
    service.releaseSignInHalt('a-1').subscribe(() => (released = true));

    const request = http.expectOne({ method: 'POST', url: '/api/source-accounts/a-1/sign-in-halt/release' });
    expect(request.request.body).toBeNull();
    request.flush(null, { status: 204, statusText: 'No Content' });

    expect(released).toBe(true);
  });

  it('deletes with DELETE /api/source-accounts/{id} and reads no log-out header as "none"', () => {
    let logout: string | undefined;
    service.remove('a-1').subscribe((value) => (logout = value));

    http.expectOne({ method: 'DELETE', url: '/api/source-accounts/a-1' }).flush(null, { status: 204, statusText: 'No Content' });

    expect(logout).toBe('none');
  });

  it.each([
    ['done', 'done'],
    ['failed', 'failed'],
  ])('reads the log-out header %s of a removed Telegram account', (header, expected) => {
    let logout: string | undefined;
    service.remove('t-1').subscribe((value) => (logout = value));

    http
      .expectOne({ method: 'DELETE', url: '/api/source-accounts/t-1' })
      .flush(null, { status: 204, statusText: 'No Content', headers: { 'X-Distill-Remote-Logout': header } });

    expect(logout).toBe(expected);
  });

  it('changes the password with PUT /api/source-accounts/{id}/password and the password as the only field', () => {
    service.changePassword('a-1', { password: 'p w' }).subscribe();

    const request = http.expectOne({ method: 'PUT', url: '/api/source-accounts/a-1/password' });
    expect(request.request.body).toEqual({ password: 'p w' });
    request.flush(null, { status: 204, statusText: 'No Content' });
  });

  it('changes the connection with PUT /api/source-accounts/{id}/connection and answers whether it was stored with the test', () => {
    let answer: unknown;
    service
      .changeConnection('a-1', { host: 'imap.example.org', port: 143, useSsl: false, userName: 'me', password: null })
      .subscribe((value) => (answer = value));

    const request = http.expectOne({ method: 'PUT', url: '/api/source-accounts/a-1/connection' });
    expect(request.request.body).toEqual({ host: 'imap.example.org', port: 143, useSsl: false, userName: 'me', password: null });
    request.flush({ saved: false, test: { ok: false, kind: 'AuthenticationFailed', messageCount: null } });
    expect(answer).toEqual({ saved: false, test: { ok: false, kind: 'AuthenticationFailed', messageCount: null } });
  });

  it('creates a mailbox with POST /api/source-accounts and answers the new id from a JSON string body', () => {
    const body = { displayName: 'Privat', host: 'imap.example.org', port: 993, useSsl: true, userName: 'me@example.org', password: 'p w' };
    let id: string | undefined;
    service.create(body).subscribe((answer) => (id = answer));

    const request = http.expectOne({ method: 'POST', url: '/api/source-accounts' });
    expect(request.request.body).toEqual(body);
    request.flush('7f0c2d3e-0000-4000-8000-000000000001');

    expect(id).toBe('7f0c2d3e-0000-4000-8000-000000000001');
  });

  it('asks for the server of a mail address with POST /api/mailbox-settings/proposal and the address as the only field', () => {
    const proposal: MailboxProposal = {
      address: 'me@hostpoint.ch',
      domain: 'hostpoint.ch',
      kind: 'Imap',
      source: 'KnownProvider',
      providerName: 'Hostpoint',
      host: 'imap.mail.hostpoint.ch',
      port: 993,
      useSsl: true,
      userName: 'me@hostpoint.ch',
      appPasswordLikely: false,
      microsoftSignInConfigured: true,
    };
    let answer: MailboxProposal | undefined;
    service.propose({ address: 'me@hostpoint.ch' }).subscribe((value) => (answer = value));

    const request = http.expectOne({ method: 'POST', url: '/api/mailbox-settings/proposal' });
    expect(request.request.body).toEqual({ address: 'me@hostpoint.ch' });
    request.flush(proposal);

    expect(answer).toEqual(proposal);
  });

  it('changes the processing mode with PUT /api/source-accounts/{id}/processing-mode, mode and preview switch only', () => {
    let done = false;
    service.setProcessingMode('a-1', { mode: 'NotifyOnly', notifyPreviewEnabled: false }).subscribe({ complete: () => (done = true) });

    const request = http.expectOne({ method: 'PUT', url: '/api/source-accounts/a-1/processing-mode' });
    expect(request.request.body).toEqual({ mode: 'NotifyOnly', notifyPreviewEnabled: false });
    request.flush(null, { status: 204, statusText: 'No Content' });

    expect(done).toBe(true);
  });

  it('sends the switch for messages from bots and apps along with the mode when it is given', () => {
    service.setProcessingMode('a-1', { mode: 'Distill', notifyPreviewEnabled: true, includeBotMessages: false }).subscribe();

    const request = http.expectOne({ method: 'PUT', url: '/api/source-accounts/a-1/processing-mode' });
    expect(request.request.body).toEqual({ mode: 'Distill', notifyPreviewEnabled: true, includeBotMessages: false });
    request.flush(null, { status: 204, statusText: 'No Content' });
  });

  it('renames an account with PUT /api/source-accounts/{id}/display-name', () => {
    service.rename('a-1', { displayName: 'Arbeit' }).subscribe();

    const request = http.expectOne({ method: 'PUT', url: '/api/source-accounts/a-1/display-name' });
    expect(request.request.body).toEqual({ displayName: 'Arbeit' });
    request.flush(null, { status: 204, statusText: 'No Content' });
  });

  it('sets and clears the icon with PUT /api/source-accounts/{id}/icon, always naming the property', () => {
    service.setIcon('a-1', { iconKey: 'network-forum' }).subscribe();
    service.setIcon('a-2', { iconKey: null }).subscribe();

    expect(http.expectOne({ method: 'PUT', url: '/api/source-accounts/a-1/icon' }).request.body).toEqual({ iconKey: 'network-forum' });
    const cleared = http.expectOne({ method: 'PUT', url: '/api/source-accounts/a-2/icon' });
    expect(cleared.request.body).toEqual({ iconKey: null });
    expect(Object.hasOwn(cleared.request.body as object, 'iconKey')).toBe(true);
  });

  it('switches whether read notes step back with PUT /api/source-accounts/{id}/step-back-when-read', () => {
    service.setStepBackWhenRead('a-1', { enabled: false }).subscribe();

    const request = http.expectOne({ method: 'PUT', url: '/api/source-accounts/a-1/step-back-when-read' });
    expect(request.request.body).toEqual({ enabled: false });
    request.flush(null);
  });

  it('switches whether answered notes step back with PUT /api/source-accounts/{id}/step-back-when-answered', () => {
    service.setStepBackWhenAnswered('a/b', { enabled: true }).subscribe();

    const request = http.expectOne({ method: 'PUT', url: '/api/source-accounts/a%2Fb/step-back-when-answered' });
    expect(request.request.body).toEqual({ enabled: true });
    request.flush(null);
  });

  it('encodes an id with a slash in every route, so it stays one path segment', () => {
    service.test('a/b').subscribe();
    service.remove('a/b').subscribe();
    service.changePassword('a/b', { password: 'x' }).subscribe();
    service.changeConnection('a/b', { host: 'h', port: 993, useSsl: true, userName: 'u', password: null }).subscribe();
    service.setProcessingMode('a/b', { mode: 'Distill', notifyPreviewEnabled: true }).subscribe();
    service.rename('a/b', { displayName: 'x' }).subscribe();
    service.setIcon('a/b', { iconKey: null }).subscribe();
    service.setStepBackWhenRead('a/b', { enabled: true }).subscribe();

    http.expectOne({ method: 'POST', url: '/api/source-accounts/a%2Fb/test' }).flush(null);
    http.expectOne({ method: 'DELETE', url: '/api/source-accounts/a%2Fb' }).flush(null);
    http.expectOne({ method: 'PUT', url: '/api/source-accounts/a%2Fb/password' }).flush(null);
    http.expectOne({ method: 'PUT', url: '/api/source-accounts/a%2Fb/connection' }).flush(null);
    http.expectOne({ method: 'PUT', url: '/api/source-accounts/a%2Fb/processing-mode' }).flush(null);
    http.expectOne({ method: 'PUT', url: '/api/source-accounts/a%2Fb/display-name' }).flush(null);
    http.expectOne({ method: 'PUT', url: '/api/source-accounts/a%2Fb/icon' }).flush(null);
    http.expectOne({ method: 'PUT', url: '/api/source-accounts/a%2Fb/step-back-when-read' }).flush(null);
  });
});
