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
    [424, { kind: 'MicrosoftAppRejected' }, 'notes.open-error.app-rejected'],
    [429, { kind: 'GraphThrottled' }, 'notes.open-error.rate-limited'],
    [429, null, 'notes.open-error.rate-limited'],
    [412, { kind: 'SomethingNew' }, 'errors.generic'],
    [412, null, 'errors.generic'],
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

  describe('the wait of a throttled answer', () => {
    const throttled = (headers: Record<string, string>, body: object | null = { kind: 'GraphThrottled' }): NoteOpenLinkResult | null => {
      const call = ask();
      http.expectOne(ROUTE).flush(body, { status: 429, statusText: 'Too Many Requests', headers });
      return call.answer();
    };

    it.each([
      ['1', { messageKey: 'notes.open-error.rate-limited-second' }],
      ['45', { messageKey: 'notes.open-error.rate-limited-seconds', messageParams: { count: 45 } }],
      ['90', { messageKey: 'notes.open-error.rate-limited-seconds', messageParams: { count: 90 } }],
      ['91', { messageKey: 'notes.open-error.rate-limited-minutes', messageParams: { count: 2 } }],
      ['600', { messageKey: 'notes.open-error.rate-limited-minutes', messageParams: { count: 10 } }],
      ['3600', { messageKey: 'notes.open-error.rate-limited-minutes', messageParams: { count: 60 } }],
    ])('carries the Retry-After of %s seconds into the text', (seconds, text) => {
      expect(throttled({ 'Retry-After': seconds })).toEqual({ kind: 'failed', ...text });
    });

    it.each(['0', '-3', 'abc', '3601', '99999999999', '1.5', 'Wed, 21 Oct 2026 07:28:00 GMT', ''])('names no time for the header value "%s"', (value) => {
      expect(throttled({ 'Retry-After': value })).toEqual({ kind: 'failed', messageKey: 'notes.open-error.rate-limited' });
    });

    it('names no time without the header, with or without a body', () => {
      expect(throttled({})).toEqual({ kind: 'failed', messageKey: 'notes.open-error.rate-limited' });
    });

    it('reads the header also when only the status says 429', () => {
      expect(throttled({ 'Retry-After': '60' }, null)).toEqual({ kind: 'failed', messageKey: 'notes.open-error.rate-limited-seconds', messageParams: { count: 60 } });
    });

    it('ignores the header on other answers', () => {
      const call = ask();
      http.expectOne(ROUTE).flush({ kind: 'MicrosoftUnavailable' }, { status: 502, statusText: 'Bad Gateway', headers: { 'Retry-After': '30' } });

      expect(call.answer()).toEqual({ kind: 'failed', messageKey: 'notes.open-error.unavailable' });
    });
  });
});
