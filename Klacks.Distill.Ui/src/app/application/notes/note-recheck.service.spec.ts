// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { NoteListItem } from '../../domain/models/notes/note-list-item.interface';
import { MessagePlatform } from '../../domain/models/shared/message-platform.type';
import { CLOCK } from '../polling/clock.token';
import { RECHECK_MIN_INTERVAL_MS, RECHECK_OPENED_WINDOW_MS, RECHECK_RETURN_DEBOUNCE_MS } from './note-recheck.constants';
import { NoteRecheckService } from './note-recheck.service';

const START_MS = Date.UTC(2026, 11, 10, 9, 0, 0);
const UNPROCESSABLE = { status: 422, statusText: 'Unprocessable Entity' };
const SERVER_ERROR = { status: 500, statusText: 'Internal Server Error' };
const TOO_MANY = { status: 429, statusText: 'Too Many Requests' };

const opened = (id: string, platform: MessagePlatform = 'Mail') => ({ messageRefId: id, platform, chatContext: null });
const recheckUrl = (id: string): string => `/api/notes/${id}/recheck`;
const answered = (id: string): NoteListItem => ({ messageRefId: id, state: 'SteppedBack', stateReason: 'AnsweredInSource' }) as NoteListItem;
const stillOpen = (id: string): NoteListItem => ({ messageRefId: id, state: 'Open', stateReason: null }) as NoteListItem;

describe('NoteRecheckService', () => {
  let service: NoteRecheckService;
  let http: HttpTestingController;
  let now: number;
  let visibility: DocumentVisibilityState;
  let received: NoteListItem[];

  const comeBack = (event: 'focus' | 'visibilitychange' = 'visibilitychange'): void => {
    visibility = 'visible';
    if (event === 'focus') window.dispatchEvent(new Event('focus'));
    else document.dispatchEvent(new Event('visibilitychange'));
    vi.advanceTimersByTime(RECHECK_RETURN_DEBOUNCE_MS);
  };

  const pendingIds = (): string[] => {
    const ids: string[] = [];
    for (;;) {
      const requests = http.match((request) => request.method === 'POST' && request.url.endsWith('/recheck'));
      if (requests.length === 0) return ids;
      expect(requests.length).toBe(1);
      const id = requests[0].request.url.split('/')[3];
      requests[0].flush(stillOpen(id));
      ids.push(id);
    }
  };

  beforeEach(() => {
    vi.useFakeTimers();
    now = START_MS;
    visibility = 'visible';
    Object.defineProperty(document, 'visibilityState', { configurable: true, get: () => visibility });
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting(), { provide: CLOCK, useValue: () => now }],
    });
    service = TestBed.inject(NoteRecheckService);
    http = TestBed.inject(HttpTestingController);
    received = [];
    service.rechecked.subscribe((note) => received.push(note));
  });

  afterEach(() => {
    http.verify();
    vi.useRealTimers();
    delete (document as { visibilityState?: unknown }).visibilityState;
  });

  it('asks nothing on return when no note was opened', () => {
    comeBack();

    http.expectNone(() => true);
  });

  it('rechecks the opened mail note once when the owner comes back, and hands the answered note on', () => {
    service.noteOpened(opened('m-1'));

    comeBack();

    const request = http.expectOne(recheckUrl('m-1'));
    expect(request.request.method).toBe('POST');
    expect(request.request.body).toBeNull();
    request.flush(answered('m-1'));
    expect(received.map((note) => note.stateReason)).toEqual(['AnsweredInSource']);
  });

  it('counts a focus and a visibility change in a row as one return (debounce)', () => {
    service.noteOpened(opened('m-1'));
    visibility = 'visible';

    window.dispatchEvent(new Event('focus'));
    vi.advanceTimersByTime(RECHECK_RETURN_DEBOUNCE_MS - 1);
    http.expectNone(recheckUrl('m-1'));
    document.dispatchEvent(new Event('visibilitychange'));
    vi.advanceTimersByTime(RECHECK_RETURN_DEBOUNCE_MS);

    expect(pendingIds()).toEqual(['m-1']);
  });

  it('does not recheck while the tab is hidden', () => {
    service.noteOpened(opened('m-1'));
    visibility = 'hidden';

    document.dispatchEvent(new Event('visibilitychange'));
    vi.advanceTimersByTime(RECHECK_RETURN_DEBOUNCE_MS);

    http.expectNone(recheckUrl('m-1'));
  });

  it('never remembers a note of a chat other than Telegram or Slack, nor a mail row with a chat context', () => {
    for (const platform of ['Mastodon', 'Signal', 'WhatsApp', 'HackerNews', 'Misskey', 'Discourse'] as const) {
      service.noteOpened({ messageRefId: `c-${platform}`, platform, chatContext: 'DirectMessage' });
    }
    service.noteOpened({ messageRefId: 'c-mail', platform: 'Mail', chatContext: 'DirectMessage' });

    comeBack('focus');

    http.expectNone(() => true);
  });

  it('remembers Telegram and Slack notes and rechecks them on return like mail', () => {
    service.noteOpened({ messageRefId: 't-1', platform: 'Telegram', chatContext: 'DirectMessage' });
    service.noteOpened({ messageRefId: 's-1', platform: 'Slack', chatContext: 'Mention' });

    comeBack();

    expect(pendingIds()).toEqual(['s-1', 't-1']);
  });

  it('forgets a note once the answer says it is no longer open', () => {
    service.noteOpened(opened('m-1'));
    comeBack();
    http.expectOne(recheckUrl('m-1')).flush(answered('m-1'));

    now += RECHECK_MIN_INTERVAL_MS;
    comeBack();

    http.expectNone(recheckUrl('m-1'));
  });

  it('asks one note after the other, never two at once', () => {
    service.noteOpened(opened('m-1'));
    service.noteOpened(opened('m-2'));

    comeBack();

    expect(http.match((request) => request.url.endsWith('/recheck')).map((request) => request.request.url)).toEqual([recheckUrl('m-2')]);
  });

  it('asks the newest five opened notes of the last ten minutes only', () => {
    service.noteOpened(opened('old'));
    now += RECHECK_OPENED_WINDOW_MS + 1;
    for (const id of ['n-1', 'n-2', 'n-3', 'n-4', 'n-5', 'n-6']) service.noteOpened(opened(id));

    comeBack();

    expect(pendingIds()).toEqual(['n-6', 'n-5', 'n-4', 'n-3', 'n-2']);
  });

  it('asks the same note again only after fifteen seconds', () => {
    service.noteOpened(opened('m-1'));
    comeBack();
    expect(pendingIds()).toEqual(['m-1']);

    now += RECHECK_MIN_INTERVAL_MS - 1;
    comeBack();
    http.expectNone(recheckUrl('m-1'));

    now += 1;
    comeBack();
    expect(pendingIds()).toEqual(['m-1']);
  });

  it('stays silent on a failure and keeps the note for the next return', () => {
    service.noteOpened(opened('m-1'));
    comeBack();
    http.expectOne(recheckUrl('m-1')).flush(null, SERVER_ERROR);
    now += RECHECK_MIN_INTERVAL_MS;
    comeBack();
    http.expectOne(recheckUrl('m-1')).flush(null, TOO_MANY);

    expect(received).toEqual([]);
    now += RECHECK_MIN_INTERVAL_MS;
    comeBack();
    expect(pendingIds()).toEqual(['m-1']);
  });

  it('forgets a note the API refuses as no mail note', () => {
    service.noteOpened(opened('m-1'));
    comeBack();
    http.expectOne(recheckUrl('m-1')).flush({ kind: 'NotMailNote' }, UNPROCESSABLE);

    now += RECHECK_MIN_INTERVAL_MS;
    comeBack();

    http.expectNone(recheckUrl('m-1'));
    expect(received).toEqual([]);
  });
});
