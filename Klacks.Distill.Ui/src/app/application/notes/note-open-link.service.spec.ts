// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { NoteOpenLinkResult } from './note-open-link-result.type';
import { NoteOpenLinkService } from './note-open-link.service';

const ROUTE = '/api/notes/ref-1/open-link';
const OUTLOOK = 'https://outlook.live.com/owa/?ItemID=AQMk&exvsurl=1&viewmodel=ReadMessageItem';

describe('NoteOpenLinkService', () => {
  let http: HttpTestingController;
  let service: NoteOpenLinkService;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    http = TestBed.inject(HttpTestingController);
    service = TestBed.inject(NoteOpenLinkService);
  });

  afterEach(() => http.verify());

  const ask = (): { answer: () => NoteOpenLinkResult | null } => {
    let result: NoteOpenLinkResult | null = null;
    service.resolve('ref-1').subscribe((value) => (result = value));
    return { answer: () => result };
  };

  it('resolves the checked Outlook address', () => {
    const call = ask();
    const request = http.expectOne(ROUTE);
    expect(request.request.method).toBe('POST');
    expect(request.request.body).toBeNull();
    request.flush({ linkKind: 'Exact', url: OUTLOOK });

    expect(call.answer()).toEqual({ kind: 'resolved', url: OUTLOOK });
  });

  it.each([
    ['an address outside the Outlook hosts', { linkKind: 'Exact', url: 'https://evil.example/owa/?ItemID=x' }],
    ['a Gmail address', { linkKind: 'Exact', url: 'https://mail.google.com/mail/u/?authuser=a%40b.c' }],
    ['another link kind', { linkKind: 'Search', url: OUTLOOK }],
    ['a script address', { linkKind: 'Exact', url: 'javascript:alert(1)' }],
  ])('refuses %s, even on a 200', (_label, body) => {
    const call = ask();
    http.expectOne(ROUTE).flush(body);

    expect(call.answer()).toEqual({ kind: 'failed', messageKey: 'notes.open-error.unavailable' });
  });

  it.each([
    [404, null, 'notes.open-error.not-found'],
    [409, { kind: 'Ambiguous' }, 'notes.open-error.ambiguous'],
    [410, { kind: 'MessageGone' }, 'notes.open-error.gone'],
    [412, { kind: 'OpenLinksNotSetUp' }, 'notes.open-error.setup'],
    [412, { kind: 'OpenLinksNeedRenewal' }, 'notes.open-error.renew'],
    [422, { kind: 'NoOpenLink' }, 'notes.open-error.no-link'],
    [422, { kind: 'NotMailNote' }, 'notes.open-error.no-link'],
    [424, { kind: 'MailboxNeedsSignIn' }, 'notes.open-error.sign-in'],
    [424, { kind: 'MicrosoftNotConfigured' }, 'notes.open-error.not-configured'],
    [429, { kind: 'GraphThrottled' }, 'notes.open-error.rate-limited'],
    [502, { kind: 'MicrosoftUnavailable' }, 'notes.open-error.unavailable'],
    [502, { kind: 'MicrosoftAnswerRefused' }, 'notes.open-error.unavailable'],
    [502, { kind: 'SomethingNew' }, 'notes.open-error.unavailable'],
    [409, null, 'notes.open-error.ambiguous'],
    [500, null, 'errors.generic'],
    [0, null, 'errors.unreachable'],
  ])('says why on %i with %o', (status, body, key) => {
    const call = ask();
    const request = http.expectOne(ROUTE);
    if (status === 0) request.error(new ProgressEvent('error'));
    else request.flush(body, { status, statusText: 'failure' });

    expect(call.answer()).toEqual({ kind: 'failed', messageKey: key });
  });

  it('prefers the kind of the body over the status', () => {
    const call = ask();
    http.expectOne(ROUTE).flush({ kind: 'OpenLinksNeedRenewal' }, { status: 409, statusText: 'x' });

    expect(call.answer()).toEqual({ kind: 'failed', messageKey: 'notes.open-error.renew' });
  });

  it('says nothing of its own when the session ended (401)', () => {
    const call = ask();
    http.expectOne(ROUTE).flush(null, { status: 401, statusText: 'failure' });

    expect(call.answer()).toEqual({ kind: 'failed', messageKey: null });
  });
});
