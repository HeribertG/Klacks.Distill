// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { NoteListItem } from '../../../domain/models/notes/note-list-item.interface';
import { OpenedTab } from '../../../domain/models/notes/opened-tab.interface';
import { noteOf } from '../../../testing/note.testing';
import { settle, textOf } from '../../../testing/dom.testing';
import { englishTranslation, useEnglish } from '../../../testing/translation.testing';
import { ToastService } from '../../toast/toast.service';
import { NoteOpenButtonComponent } from './note-open-button.component';
import { OPEN_TAB } from './open-tab.token';

const ROUTE = '/api/notes/ref-1/open-link';
const OUTLOOK = 'https://outlook.live.com/owa/?ItemID=AQMk&exvsurl=1&viewmodel=ReadMessageItem';
const SLACK = 'https://team.slack.com/archives/D1/p1';
const TELEGRAM = 'https://t.me/c/1234567890/88';
const GMAIL_SEARCH = 'https://mail.google.com/mail/u/?authuser=me%40gmail.com#search/in%3Aanywhere%20rfc822msgid%3Aa%40b.example';
const GMX = 'https://www.gmx.net/mail/';

interface FakeTab extends OpenedTab {
  readonly replaced: string[];
  closed: number;
}

const fakeTab = (): FakeTab => {
  const tab: FakeTab = {
    opener: {} as unknown,
    replaced: [],
    closed: 0,
    location: { replace: (url: string) => tab.replaced.push(url) },
    close: () => {
      tab.closed += 1;
    },
  };
  return tab;
};

describe('NoteOpenButtonComponent', () => {
  let fixture: ComponentFixture<NoteOpenButtonComponent>;
  let host: HTMLElement;
  let http: HttpTestingController;
  let tab: FakeTab | null;
  let opened: number;

  const create = async (note: NoteListItem, compact = false): Promise<void> => {
    TestBed.configureTestingModule({
      imports: [NoteOpenButtonComponent],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        englishTranslation(),
        {
          provide: OPEN_TAB,
          useValue: () => {
            opened += 1;
            return tab;
          },
        },
      ],
    });
    useEnglish();
    http = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(NoteOpenButtonComponent);
    fixture.componentRef.setInput('note', note);
    fixture.componentRef.setInput('compact', compact);
    await settle(fixture);
    host = fixture.nativeElement as HTMLElement;
  };

  const control = (): HTMLElement | null => host.querySelector('.open-original-link');
  const toastTexts = (): string[] => TestBed.inject(ToastService).toasts().map((toast) => toast.textOrTpl);
  const click = async (): Promise<void> => {
    (control() as HTMLButtonElement).click();
    await settle(fixture);
  };

  beforeEach(() => {
    tab = fakeTab();
    opened = 0;
  });

  afterEach(() => http.verify());

  describe('a direct link', () => {
    it.each([
      ['a Slack message', noteOf({ platform: 'Slack', chatContext: 'DirectMessage', openUrl: SLACK, openLinkKind: 'Exact', openVia: 'Direct' }), SLACK, 'Open in Slack', 'Open "Topic" in Slack (new tab)'],
      ['a Telegram message', noteOf({ platform: 'Telegram', chatContext: 'Mention', openUrl: TELEGRAM, openLinkKind: 'Exact', openVia: 'Direct' }), TELEGRAM, 'Open in Telegram', 'Open "Topic" in Telegram (new tab)'],
      ['a Gmail search', noteOf({ openUrl: GMAIL_SEARCH, openLinkKind: 'Search', openVia: 'Direct' }), GMAIL_SEARCH, 'Search in Gmail (Gmail shows the mail as a search result)', 'Search "Topic" in Gmail (new tab)'],
      ['a mailbox start page', noteOf({ openUrl: GMX, openLinkKind: 'Mailbox', openVia: 'Direct' }), GMX, 'Open the mailbox (only its start page, not the mail)', 'Open the mailbox for "Topic" (only its start page, new tab)'],
    ])('is an icon-only link to %s in a new tab without opener', async (_name, note, href, title, label) => {
      await create(note);

      const link = control() as HTMLAnchorElement;
      expect(link.tagName).toBe('A');
      expect(link.getAttribute('href')).toBe(href);
      expect(link.getAttribute('target')).toBe('_blank');
      expect(link.getAttribute('rel')).toBe('noopener noreferrer');
      expect(link.getAttribute('title')).toBe(title);
      expect(link.getAttribute('aria-label')).toBe(label);
      expect(textOf(link)).toBe('');
      expect(link.querySelector('app-icon-open-external svg')?.getAttribute('width')).toBe('22');
      expect(link.classList.contains('btn-primary')).toBe(true);
      expect(opened).toBe(0);
    });

    it('binds the address as the check returns it, not the raw field', async () => {
      await create(noteOf({ platform: 'Slack', chatContext: 'DirectMessage', openUrl: 'https://Team.SLACK.com/archives/D1/p1', openLinkKind: 'Exact', openVia: 'Direct' }));

      expect(control()?.getAttribute('href')).toBe('https://team.slack.com/archives/D1/p1');
    });

    it.each([
      ['an address outside the host list', noteOf({ openUrl: 'https://evil.example/mail/', openLinkKind: 'Mailbox', openVia: 'Direct' })],
      ['a script address', noteOf({ openUrl: 'javascript:alert(1)', openLinkKind: 'Search', openVia: 'Direct' })],
      ['a Slack address on a Telegram note', noteOf({ platform: 'Telegram', chatContext: 'Reply', openUrl: SLACK, openLinkKind: 'Exact', openVia: 'Direct' })],
      ['a valid address without a link kind', noteOf({ platform: 'Slack', chatContext: 'DirectMessage', openUrl: SLACK })],
      ['a link kind without an address', noteOf({ openUrl: null, openLinkKind: 'Mailbox', openVia: 'Direct' })],
      ['a mail without any link', noteOf({})],
    ])('shows nothing for %s', async (_name, note) => {
      await create(note);

      expect(control()).toBeNull();
      expect(host.querySelector('a, button')).toBeNull();
    });
  });

  describe('an address resolved on request (Microsoft mail)', () => {
    const outlookNote = (): NoteListItem => noteOf({ openLinkKind: 'Exact', openVia: 'OnRequest' });

    it('is an icon-only button with a tooltip and an accessible name, and asks nothing before the click', async () => {
      await create(outlookNote());

      const button = control() as HTMLButtonElement;
      expect(button.tagName).toBe('BUTTON');
      expect(button.getAttribute('type')).toBe('button');
      expect(button.disabled).toBe(false);
      expect(textOf(button)).toBe('');
      expect(button.getAttribute('title')).toBe('Open the original (Outlook then marks the mail as read)');
      expect(button.getAttribute('aria-label')).toBe('Open "Topic" in Outlook (new tab, Outlook marks the mail as read)');
      expect(opened).toBe(0);
    });

    it('opens the blank tab inside the click, is disabled while it asks, then sends that tab to the checked address without opener', async () => {
      await create(outlookNote());

      await click();
      expect(opened).toBe(1);
      const button = control() as HTMLButtonElement;
      expect(button.disabled).toBe(true);
      expect(button.getAttribute('aria-busy')).toBe('true');
      const request = http.expectOne(ROUTE);
      expect(request.request.method).toBe('POST');
      expect(request.request.body).toBeNull();
      request.flush({ linkKind: 'Exact', url: OUTLOOK });
      await settle(fixture);

      expect(tab?.opener).toBeNull();
      expect(tab?.replaced).toEqual([OUTLOOK]);
      expect(tab?.closed).toBe(0);
      expect((control() as HTMLButtonElement).disabled).toBe(false);
      expect(toastTexts()).toEqual([]);
    });

    it('ignores a second click while the first request runs', async () => {
      await create(outlookNote());

      await click();
      (control() as HTMLButtonElement).click();
      await settle(fixture);

      expect(opened).toBe(1);
      http.expectOne(ROUTE).flush({ linkKind: 'Exact', url: OUTLOOK });
    });

    it('refuses an address outside the Outlook hosts: closes the tab, opens nothing and says so', async () => {
      await create(outlookNote());

      await click();
      http.expectOne(ROUTE).flush({ linkKind: 'Exact', url: 'https://evil.example/owa/?ItemID=x' });
      await settle(fixture);

      expect(tab?.replaced).toEqual([]);
      expect(tab?.closed).toBe(1);
      expect(toastTexts()).toEqual(['Microsoft is not reachable right now or sent an address that Distill does not open. Try again later.']);
    });

    it.each([
      [404, null, 'This note has no link (any more). Reload the list.'],
      [409, { kind: 'Ambiguous' }, 'Your mailbox holds more than one mail with this identifier. Distill does not guess; find the mail in Outlook by sender and subject.'],
      [410, { kind: 'MessageGone' }, 'Microsoft no longer finds this mail in your mailbox. It may have been deleted.'],
      [412, { kind: 'OpenLinksNotSetUp' }, '"Open in Outlook" is not set up for this mailbox yet. Set it up under "Settings", section "Accounts", at the mailbox with the icon "Set up opening in Outlook".'],
      [412, { kind: 'OpenLinksNeedRenewal' }, '"Open in Outlook" needs to be set up again for this mailbox. Do it under "Settings", section "Accounts", at the mailbox with the icon "Set up opening in Outlook again".'],
      [422, { kind: 'NoOpenLink' }, 'There is no link to the original for this note.'],
      [424, { kind: 'MailboxNeedsSignIn' }, 'The mailbox first needs a new sign-in with Microsoft. You find it under "Settings", section "Accounts", at the mailbox.'],
      [424, { kind: 'MicrosoftNotConfigured' }, 'The Microsoft sign-in is not set up in Distill, so the mail cannot be opened.'],
      [429, { kind: 'GraphThrottled' }, 'Microsoft is slowing down the requests right now. Try again in a minute.'],
      [502, { kind: 'MicrosoftUnavailable' }, 'Microsoft is not reachable right now or sent an address that Distill does not open. Try again later.'],
      [500, null, 'That did not work. Please try again.'],
    ])('closes the tab and shows the translated reason in a toast on %i %o', async (status, body, text) => {
      await create(outlookNote());

      await click();
      http.expectOne(ROUTE).flush(body, { status, statusText: 'failure' });
      await settle(fixture);

      expect(tab?.closed).toBe(1);
      expect(tab?.replaced).toEqual([]);
      expect((control() as HTMLButtonElement).disabled).toBe(false);
      expect(toastTexts()).toEqual([text]);
    });

    it('shows no toast of its own when the session ended (401)', async () => {
      await create(outlookNote());

      await click();
      http.expectOne(ROUTE).flush(null, { status: 401, statusText: 'failure' });
      await settle(fixture);

      expect(tab?.closed).toBe(1);
      expect(toastTexts()).toEqual([]);
    });

    it('turns into a link to the checked address when the browser blocked the tab, and says so once', async () => {
      tab = null;
      await create(outlookNote());

      await click();
      http.expectOne(ROUTE).flush({ linkKind: 'Exact', url: OUTLOOK });
      await settle(fixture);

      const link = control() as HTMLAnchorElement;
      expect(link.tagName).toBe('A');
      expect(link.getAttribute('href')).toBe(OUTLOOK);
      expect(link.getAttribute('target')).toBe('_blank');
      expect(link.getAttribute('rel')).toBe('noopener noreferrer');
      expect(toastTexts()).toEqual(['Your browser blocked the new tab. Press the icon once more and the mail opens.']);
    });

    it('closes a tab that is still waiting when the button goes away', async () => {
      await create(outlookNote());

      await click();
      fixture.destroy();

      expect(tab?.closed).toBe(1);
      expect(http.expectOne(ROUTE).cancelled).toBe(true);
    });

    it.each([
      ['a chat note', noteOf({ platform: 'Slack', chatContext: 'DirectMessage', openLinkKind: 'Exact', openVia: 'OnRequest' })],
      ['a note whose kind is not Exact', noteOf({ openLinkKind: 'Search', openVia: 'OnRequest' })],
      ['a note without a link kind', noteOf({ openVia: 'OnRequest' })],
    ])('offers nothing on %s', async (_name, note) => {
      await create(note);

      expect(control()).toBeNull();
    });
  });

  describe('the compact form', () => {
    it('is a small icon without the primary button look', async () => {
      await create(noteOf({ openUrl: GMX, openLinkKind: 'Mailbox', openVia: 'Direct' }), true);

      const link = control() as HTMLAnchorElement;
      expect(link.classList.contains('compact')).toBe(true);
      expect(link.classList.contains('btn')).toBe(false);
      expect(link.querySelector('app-icon-open-external svg')?.getAttribute('width')).toBe('16');
      expect(link.getAttribute('aria-label')).toContain('Topic');
      expect(textOf(link)).toBe('');
    });

    it('keeps the room of the icon when the note has no open action, so the row does not shift', async () => {
      await create(noteOf({}), true);

      expect(control()).toBeNull();
      expect(host.classList.contains('note-open-compact')).toBe(true);
    });

    it('does not reserve room in the large form', async () => {
      await create(noteOf({}));

      expect(host.classList.contains('note-open-compact')).toBe(false);
    });
  });
});
