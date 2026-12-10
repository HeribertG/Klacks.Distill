// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting, TestRequest } from '@angular/common/http/testing';
import { Component, importProvidersFrom, signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { By } from '@angular/platform-browser';
import { provideRouter, Router } from '@angular/router';
import { NgbModal } from '@ng-bootstrap/ng-bootstrap';
import { TranslateLoader, TranslateModule, TranslateService } from '@ngx-translate/core';
import { NotesPageService } from '../../../application/notes/notes-page.service';
import { CLOCK } from '../../../application/polling/clock.token';
import { SourceAccountSummary } from '../../../domain/models/mailboxes/source-account-summary.interface';
import { NoteListItem } from '../../../domain/models/notes/note-list-item.interface';
import { NoteStateCounts } from '../../../domain/models/notes/note-state-counts.interface';
import { PagedList } from '../../../domain/models/shared/paged-list.interface';
import { PreferenceStorageService } from '../../../infrastructure/storage/preference-storage.service';
import { BundledTranslateLoader } from '../../../testing/bundled-translate-loader.testing';
import { inModal, modalAccessibleName, modalIsOpen, noAnimationProvider, pressEscapeInModal, renderAll } from '../../../testing/real-modal.testing';
import { OPEN_TAB } from '../../shared/note-open-button/open-tab.token';
import { NotesComponent } from './notes.component';

@Component({
  selector: 'app-notes-host',
  imports: [NotesComponent],
  template: `@if (open()) {<app-notes />}`,
})
class NotesHostComponent {
  readonly open = signal(true);
}

const TODAY_LOCAL_MS = new Date(2026, 10, 27, 10, 0).getTime();
const COUNTS: NoteStateCounts = { open: 3, steppedBack: 1, done: 2, listedAtUtc: '2026-11-27T09:00:00.000Z', openDigest: '9e107d9d372bb6826bd81d3542a419d6', steppedBackDigest: 'd41d8cd98f00b204e9800998ecf8427e' };
const NO_CONTENT = { status: 204, statusText: 'No Content' };
const MARKED = '2026-11-27T08:00:00Z';
const SLACK_LINK = 'https://team.slack.com/archives/D1/p1';

const ACCOUNT: SourceAccountSummary = {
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
};

const note = (topic: string, overrides: Partial<NoteListItem> = {}): NoteListItem => ({
  messageRefId: `ref-${topic}`,
  sourceAccountId: 'a-1',
  sourceAccountName: 'Privat',
  platform: 'Mail',
  senderName: 'Anna Muster',
  senderAddress: 'anna@example.org',
  subject: 'Offerte',
  receivedUtc: '2026-11-26T08:30:00Z',
  topic,
  gist: 'Anna wartet.',
  expectedAction: null,
  deadline: null,
  importance: 4,
  kind: 'Request',
  reason: 'Weil',
  gistKind: 'Summary',
  chatContext: null,
  withoutAi: false,
  openUrl: null,
  state: 'Open',
  stateReason: null,
  doneUtc: null,
  keptOpenUtc: null,
  sourceReadState: 'Unknown',
  sourceReadUtc: null,
  notice: 'None',
  ...overrides,
});

const pageOf = (items: readonly NoteListItem[]): PagedList<NoteListItem> => ({ items, totalCount: items.length, page: 1, pageSize: 50 });

describe('NotesComponent: keyboard', () => {
  let fixture: ComponentFixture<NotesHostComponent>;
  let host: HTMLElement;
  let http: HttpTestingController;

  const settle = async (): Promise<void> => {
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.detectChanges();
  };

  const only = (url: string): TestRequest => {
    const requests = http.match((candidate) => candidate.url === url);
    expect(requests.length).toBe(1);
    return requests[0];
  };

  const answer = async (list: PagedList<NoteListItem>): Promise<void> => {
    only('/api/notes').flush(list);
    only('/api/notes/counts').flush(COUNTS);
    await settle();
  };

  const open = async (list: PagedList<NoteListItem>, url = '/'): Promise<void> => {
    TestBed.configureTestingModule({
      imports: [NotesHostComponent],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([]),
        { provide: CLOCK, useValue: () => TODAY_LOCAL_MS },
        { provide: PreferenceStorageService, useValue: { read: () => null, write: vi.fn() } },
        { provide: OPEN_TAB, useValue: () => null },
        importProvidersFrom(TranslateModule.forRoot({ loader: { provide: TranslateLoader, useClass: BundledTranslateLoader } })),
        noAnimationProvider,
      ],
    });
    TestBed.inject(TranslateService).use('en');
    http = TestBed.inject(HttpTestingController);
    await TestBed.inject(Router).navigateByUrl(url);
    fixture = TestBed.createComponent(NotesHostComponent);
    host = fixture.nativeElement as HTMLElement;
    await settle();
    http.expectOne('/api/source-accounts').flush([ACCOUNT]);
    await answer(list);
  };

  const cards = (): HTMLElement[] => Array.from(host.querySelectorAll('article'));
  const topicOf = (element: Element | null): string => (element?.closest('article')?.querySelector('h2')?.textContent ?? '').trim();
  const focusedTopic = (): string => topicOf(document.activeElement);
  const press = async (key: string, init: KeyboardEventInit = {}, target: Element | null = document.activeElement): Promise<KeyboardEvent> => {
    const event = new KeyboardEvent('keydown', { key, bubbles: true, cancelable: true, ...init });
    target?.dispatchEvent(event);
    await settle();
    return event;
  };
  const reload = async (list: PagedList<NoteListItem>): Promise<void> => {
    fixture.debugElement.query(By.directive(NotesComponent)).injector.get(NotesPageService).reload();
    await settle();
    await answer(list);
  };
  const focusGoesBack = async (): Promise<void> => {
    await new Promise((resolve) => setTimeout(resolve));
    await renderAll(fixture);
  };
  const writes = (): TestRequest[] => http.match((candidate) => candidate.method !== 'GET');

  afterEach(() => {
    try {
      TestBed.inject(NgbModal).dismissAll();
      http
        .match((candidate) => candidate.url === '/api/notes/counts')
        .filter((request) => !request.cancelled)
        .forEach((request) => request.flush(COUNTS));
      http.verify();
    } finally {
      vi.restoreAllMocks();
      TestBed.resetTestingModule();
    }
  });

  describe('focus', () => {
    it('makes the list one Tab stop: only the active card is in the Tab order, at first the first card', async () => {
      await open(pageOf([note('a'), note('b'), note('c')]));

      expect(cards().map((card) => card.getAttribute('tabindex'))).toEqual(['0', '-1', '-1']);
      const list = host.querySelector('.note-list') as HTMLElement;
      expect(list.getAttribute('role')).toBe('feed');
      expect(list.getAttribute('aria-labelledby')).toBe('note-state-tab-Open');
      expect(cards().map((card) => [card.getAttribute('aria-posinset'), card.getAttribute('aria-setsize')])).toEqual([
        ['1', '3'],
        ['2', '3'],
        ['3', '3'],
      ]);
      expect(cards()[0].getAttribute('aria-labelledby')).toBe(cards()[0].querySelector('h2')?.id);
      expect(cards()[0].getAttribute('aria-keyshortcuts')).toBe('Enter E Delete R P');
    });

    it('makes a card the active one when it takes the focus by a click or Tab, also through one of its commands', async () => {
      await open(pageOf([note('a'), note('b'), note('c')]));

      cards()[1].focus();
      await settle();
      expect(cards().map((card) => card.getAttribute('tabindex'))).toEqual(['-1', '0', '-1']);
      expect(cards()[1].classList.contains('note-card-active')).toBe(true);

      (cards()[2].querySelector('button[data-action="done"]') as HTMLButtonElement).focus();
      await settle();
      expect(cards().map((card) => card.getAttribute('tabindex'))).toEqual(['-1', '-1', '0']);
    });

    it('draws a clear ring with the focus colour of the theme around the focused card and the active card of a focused list', async () => {
      await open(pageOf([note('a')]));

      const css = Array.from(document.querySelectorAll('style'))
        .map((sheet) => sheet.textContent ?? '')
        .join('\n');
      const ring = css.split('}').find((rule) => rule.includes('.note-card-active') && rule.includes('outline')) ?? '';
      expect(ring).toMatch(/\.note-card\[[^\]]*\]:focus\s*,/);
      expect(ring).toMatch(/\.note-list\[[^\]]*\]:focus-within\s+\.note-card-active/);
      expect(ring).toContain('outline: 3px solid var(--colorFocus)');
    });

    it('keeps the same card focused when the list is read again', async () => {
      await open(pageOf([note('a'), note('b'), note('c')]));
      cards()[1].focus();
      await settle();

      await reload(pageOf([note('a', { importance: 5 }), note('b', { importance: 5 }), note('c')]));

      expect(focusedTopic()).toBe('b');
      expect(cards()[1].getAttribute('tabindex')).toBe('0');
    });

    it('keeps the focus on the open command of a card when the list is read again (coming back from the opened tab)', async () => {
      const linked = (topic: string): NoteListItem => note(topic, { platform: 'Slack', chatContext: 'DirectMessage', openUrl: SLACK_LINK, openLinkKind: 'Exact', openVia: 'Direct' });
      await open(pageOf([linked('a'), linked('b')]));
      const link = cards()[1].querySelector('a.open-original-link') as HTMLAnchorElement;
      link.focus();
      await settle();

      await reload(pageOf([linked('a'), linked('b')]));

      expect(document.activeElement).toBe(cards()[1].querySelector('a.open-original-link'));
      expect(cards()[1].getAttribute('tabindex')).toBe('0');
    });

    it('moves the focus to the next card when the focused note leaves the list, and to the previous one at the end', async () => {
      await open(pageOf([note('a'), note('b'), note('c')]));
      cards()[1].focus();
      await settle();

      await reload(pageOf([note('a'), note('c')]));
      expect(focusedTopic()).toBe('c');
      expect(cards().map((card) => card.getAttribute('tabindex'))).toEqual(['-1', '0']);

      await reload(pageOf([note('a')]));
      expect(focusedTopic()).toBe('a');
    });

    it('starts a list that shares no note with the one before at its first card, without taking the focus', async () => {
      await open(pageOf([note('a'), note('b'), note('c')]));
      cards()[2].focus();
      await settle();
      (document.activeElement as HTMLElement).blur();

      await reload(pageOf([note('x'), note('y'), note('z')]));

      expect(cards().map((card) => card.getAttribute('tabindex'))).toEqual(['0', '-1', '-1']);
      expect(document.activeElement).toBe(document.body);
    });

    it('does not take the focus from elsewhere when the active note leaves the list', async () => {
      await open(pageOf([note('a'), note('b'), note('c')]));
      cards()[1].focus();
      await settle();
      const title = host.querySelector('h1') as HTMLElement;
      title.focus();

      await reload(pageOf([note('a'), note('c')]));

      expect(document.activeElement).toBe(title);
      expect(cards().map((card) => card.getAttribute('tabindex'))).toEqual(['-1', '0']);
    });
  });

  describe('moving between cards', () => {
    it('goes left and right in reading order, Home and End to the first and the last card, and up and down one card without a layout', async () => {
      await open(pageOf([note('a'), note('b'), note('c'), note('d')]));
      cards()[0].focus();

      const moved = await press('ArrowRight');
      expect([focusedTopic(), moved.defaultPrevented]).toEqual(['b', true]);
      await press('ArrowDown');
      expect(focusedTopic()).toBe('c');
      await press('End');
      expect(focusedTopic()).toBe('d');
      await press('ArrowRight');
      expect(focusedTopic()).toBe('d');
      await press('ArrowUp');
      expect(focusedTopic()).toBe('c');
      await press('ArrowLeft');
      expect(focusedTopic()).toBe('b');
      await press('Home');
      expect(focusedTopic()).toBe('a');
      expect(cards().map((card) => card.getAttribute('tabindex'))).toEqual(['0', '-1', '-1', '-1']);
    });

    it('goes up and down by the visual row of the grid', async () => {
      await open(pageOf([note('a'), note('b'), note('c'), note('d'), note('e')]));
      const boxes = [
        [0, 0],
        [320, 0],
        [640, 0],
        [0, 220],
        [320, 220],
      ];
      cards().forEach((card, index) => {
        const [left, top] = boxes[index];
        vi.spyOn(card, 'getBoundingClientRect').mockReturnValue(new DOMRect(left, top, 300, 200));
      });
      cards()[1].focus();

      await press('ArrowDown');
      expect(focusedTopic()).toBe('e');
      await press('ArrowUp');
      expect(focusedTopic()).toBe('b');
      await press('ArrowUp');
      expect(focusedTopic()).toBe('b');
    });

    it('also moves when the focus is on a command of the card', async () => {
      await open(pageOf([note('a'), note('b')]));
      (cards()[0].querySelector('button[data-action="done"]') as HTMLButtonElement).focus();

      await press('ArrowRight');

      expect(document.activeElement).toBe(cards()[1]);
    });
  });

  describe('the command keys', () => {
    it('marks the focused note done with E', async () => {
      await open(pageOf([note('a'), note('b')]));
      cards()[0].focus();

      await press('e');

      const sent = writes();
      expect(sent.map((write) => [write.request.method, write.request.url])).toEqual([['PUT', '/api/notes/ref-a/done']]);
      sent[0].flush(null, NO_CONTENT);
      await settle();
      await answer(pageOf([note('b')]));
      expect(focusedTopic()).toBe('b');
    });

    it('marks the focused note done with Delete (Entf) like E, and ignores Backspace', async () => {
      await open(pageOf([note('a'), note('b')]));
      cards()[0].focus();

      await press('Backspace');
      expect(writes()).toEqual([]);
      await press('Delete');

      const sent = writes();
      expect(sent.map((write) => [write.request.method, write.request.url])).toEqual([['PUT', '/api/notes/ref-a/done']]);
      sent[0].flush(null, NO_CONTENT);
      await settle();
      await answer(pageOf([note('b')]));
      expect(focusedTopic()).toBe('b');
    });

    it('reopens a done note with R and keeps a read note open with R', async () => {
      await open(
        pageOf([note('a', { state: 'Done', stateReason: 'DoneByYou', doneUtc: MARKED }), note('b', { state: 'SteppedBack', stateReason: 'ReadInSource', sourceReadState: 'Read', sourceReadUtc: MARKED })]),
        '/?state=All',
      );
      cards()[0].focus();
      await press('r');
      cards()[1].focus();
      await press('R', { shiftKey: true });

      const sent = writes();
      expect(sent.map((write) => [write.request.method, write.request.url])).toEqual([
        ['DELETE', '/api/notes/ref-a/done'],
        ['PUT', '/api/notes/ref-b/kept-open'],
      ]);
      sent.forEach((write) => write.flush(null, NO_CONTENT));
      await settle();
      http
        .match((candidate) => candidate.url === '/api/notes')
        .filter((request) => !request.cancelled)
        .forEach((request) => request.flush(pageOf([note('a'), note('b')])));
      await settle();
    });

    it('does nothing on R for an open note', async () => {
      await open(pageOf([note('a')]));
      cards()[0].focus();

      await press('r');

      expect(writes()).toEqual([]);
    });

    it('keeps an open note open with P and stops keeping it open with P', async () => {
      await open(pageOf([note('a'), note('b', { keptOpenUtc: MARKED, stateReason: 'KeptOpenByYou' })]));
      cards()[0].focus();
      await press('p');
      cards()[1].focus();
      await press('P', { shiftKey: true });

      const sent = writes();
      expect(sent.map((write) => [write.request.method, write.request.url])).toEqual([
        ['PUT', '/api/notes/ref-a/kept-open'],
        ['DELETE', '/api/notes/ref-b/kept-open'],
      ]);
      sent.forEach((write) => write.flush(null, NO_CONTENT));
      await settle();
      http
        .match((candidate) => candidate.url === '/api/notes')
        .filter((request) => !request.cancelled)
        .forEach((request) => request.flush(pageOf([note('a'), note('b')])));
      await settle();
    });

    it('moves the focus to the open link with the first Enter and leaves the second Enter to the browser, without a click of its own', async () => {
      await open(pageOf([note('slack', { platform: 'Slack', chatContext: 'DirectMessage', openUrl: SLACK_LINK, openLinkKind: 'Exact', openVia: 'Direct' })]));
      const clicks: boolean[] = [];
      const link = cards()[0].querySelector('a.open-original-link') as HTMLAnchorElement;
      link.addEventListener('click', (event) => {
        event.preventDefault();
        clicks.push(event.isTrusted);
      });
      cards()[0].focus();

      const first = await press('Enter');
      expect([first.defaultPrevented, document.activeElement === link, clicks]).toEqual([true, true, []]);

      const second = await press('Enter');
      expect([second.defaultPrevented, document.activeElement === link, clicks]).toEqual([false, true, []]);
    });

    it('also only moves the focus to the Outlook button of a mail, and asks for nothing until the button itself is used', async () => {
      await open(pageOf([note('outlook', { openLinkKind: 'Exact', openVia: 'OnRequest' })]));
      const button = cards()[0].querySelector('button.open-original-link') as HTMLButtonElement;
      cards()[0].focus();

      const pressed = await press('Enter');

      expect([pressed.defaultPrevented, document.activeElement === button]).toEqual([true, true]);
      expect(http.match((candidate) => candidate.method === 'POST')).toEqual([]);
    });

    it('holds back a held Enter on the open link, so keeping Enter pressed never opens the note', async () => {
      await open(pageOf([note('slack', { platform: 'Slack', chatContext: 'DirectMessage', openUrl: SLACK_LINK, openLinkKind: 'Exact', openVia: 'Direct' })]));
      const link = cards()[0].querySelector('a.open-original-link') as HTMLAnchorElement;
      cards()[0].focus();
      await press('Enter');

      const held = await press('Enter', { repeat: true });

      expect([held.defaultPrevented, document.activeElement === link]).toEqual([true, true]);
    });

    it('gives the focus back to the card with Esc on its open link, and the arrow keys go on from the link to the next card', async () => {
      await open(
        pageOf([
          note('a', { platform: 'Slack', chatContext: 'DirectMessage', openUrl: SLACK_LINK, openLinkKind: 'Exact', openVia: 'Direct' }),
          note('b'),
        ]),
      );
      cards()[0].focus();
      await press('Enter');

      const escape = await press('Escape');
      expect([escape.defaultPrevented, document.activeElement === cards()[0]]).toEqual([true, true]);

      await press('Enter');
      await press('ArrowRight');
      expect(document.activeElement === cards()[1]).toBe(true);
    });

    it('leaves Esc on the card itself alone', async () => {
      await open(pageOf([note('a'), note('b')]));
      cards()[1].focus();

      const escape = await press('Escape');

      expect([escape.defaultPrevented, focusedTopic()]).toEqual([false, 'b']);
    });

    it('does nothing with Enter on a card without an open command', async () => {
      await open(pageOf([note('a')]));
      cards()[0].focus();

      await press('Enter');

      expect([focusedTopic(), document.activeElement === cards()[0]]).toEqual(['a', true]);
    });

    it('leaves Enter on a command of the card to that command', async () => {
      await open(pageOf([note('a', { platform: 'Slack', chatContext: 'DirectMessage', openUrl: SLACK_LINK, openLinkKind: 'Exact', openVia: 'Direct' })]));
      const opened: string[] = [];
      const link = cards()[0].querySelector('a.open-original-link') as HTMLAnchorElement;
      link.addEventListener('click', (event) => {
        event.preventDefault();
        opened.push(link.href);
      });
      const done = cards()[0].querySelector('button[data-action="done"]') as HTMLButtonElement;
      done.focus();

      const pressed = await press('Enter');

      expect([opened, pressed.defaultPrevented, writes()]).toEqual([[], false, []]);
    });

    it('ignores every key with Ctrl, Alt or Meta, a held command key and keys while composing', async () => {
      await open(pageOf([note('a'), note('b')]));
      cards()[0].focus();

      for (const modifier of ['ctrlKey', 'altKey', 'metaKey'] as const) {
        for (const key of ['e', 'Delete', 'r', 'p', 'Enter', 'ArrowRight', 'End']) await press(key, { [modifier]: true });
      }
      await press('e', { repeat: true });
      await press('Delete', { repeat: true });
      await press('p', { isComposing: true });

      expect([writes(), focusedTopic()]).toEqual([[], 'a']);
    });

    it('ignores the keys while the owner types in a field, in a card or elsewhere on the page (chat bar, search)', async () => {
      await open(pageOf([note('a'), note('b')]));
      const inCard = document.createElement('textarea');
      cards()[0].appendChild(inCard);
      const outside = document.createElement('input');
      document.body.appendChild(outside);
      const editable = document.createElement('div');
      editable.setAttribute('contenteditable', 'true');
      document.body.appendChild(editable);

      try {
        for (const target of [inCard, outside, editable]) {
          for (const key of ['e', 'Delete', 'r', 'p', 'Enter', 'ArrowRight', 'End']) await press(key, {}, target);
          await press('?', { shiftKey: true }, target);
        }
        expect([writes(), modalIsOpen()]).toEqual([[], false]);
      } finally {
        inCard.remove();
        outside.remove();
        editable.remove();
      }
    });
  });

  describe('the overview of the shortcuts', () => {
    it('opens with ? and lists the keys, and Esc closes it and gives the focus back to the card', async () => {
      await open(pageOf([note('a'), note('b')]));
      cards()[1].focus();

      await press('?', { shiftKey: true });
      await renderAll(fixture);

      expect(modalIsOpen()).toBe(true);
      expect(modalAccessibleName()).toBe('Keyboard shortcuts');
      const rows = Array.from(inModal('.shortcut-list').querySelectorAll('dt')).map((term) => term.textContent?.trim());
      expect(rows).toEqual(['← →', '↑ ↓', 'Home / End', 'Enter', 'Esc', 'E / Del', 'R', 'P', '?']);
      expect(inModal('.shortcut-list').textContent).toContain('Back to "Open": reopen a done note, keep a read, moved or deleted note open');

      await pressEscapeInModal(fixture);
      await focusGoesBack();

      expect(modalIsOpen()).toBe(false);
      expect(focusedTopic()).toBe('b');
    });

    it('takes no card key while a dialog is open and opens no second overview', async () => {
      await open(pageOf([note('a'), note('b')]));
      cards()[0].focus();
      await press('?', { shiftKey: true });
      await renderAll(fixture);
      const dialog = inModal('ngb-modal-window');

      await press('?', { shiftKey: true }, dialog);
      await press('e', {}, dialog);
      await renderAll(fixture);

      expect(document.body.querySelectorAll('ngb-modal-window').length).toBe(1);
      expect(writes()).toEqual([]);
    });

    it('opens also from the page title, but not with Ctrl or Alt', async () => {
      await open(pageOf([note('a')]));
      const title = host.querySelector('h1') as HTMLElement;
      title.focus();

      await press('?', { shiftKey: true, ctrlKey: true });
      await press('?', { shiftKey: true, altKey: true });
      await renderAll(fixture);
      expect(modalIsOpen()).toBe(false);

      await press('?', { shiftKey: true });
      await renderAll(fixture);
      expect(modalIsOpen()).toBe(true);
    });
  });
});
