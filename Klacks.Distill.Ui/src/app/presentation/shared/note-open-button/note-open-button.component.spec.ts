// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { NoteRecheckService } from '../../../application/notes/note-recheck.service';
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
const MASTODON = 'https://mastodon.example/web/statuses/112233';
const HACKER_NEWS = 'https://news.ycombinator.com/item?id=2921983';
const DISCOURSE = 'https://forum.example/p/4711';

interface FakeTab extends OpenedTab {
  readonly replaced: string[];
  closeCalls: number;
  closed: boolean;
  replaceError: Error | null;
}

const fakeTab = (): FakeTab => {
  const tab: FakeTab = {
    opener: {} as unknown,
    replaced: [],
    closeCalls: 0,
    closed: false,
    replaceError: null,
    location: {
      replace: (url: string) => {
        if (tab.replaceError !== null) throw tab.replaceError;
        tab.replaced.push(url);
      },
    },
    close: () => {
      tab.closeCalls += 1;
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

  const create = async (note: NoteListItem, compact = false, instanceHost: string | null = null): Promise<void> => {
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
    fixture.componentRef.setInput('instanceHost', instanceHost);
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

    it('is an icon-only link that starts Telegram for a private chat, without a new tab and with a tooltip that promises only the program', async () => {
      await create(noteOf({ platform: 'Telegram', chatContext: 'DirectMessage', openUrl: 'tg://user?id=8556787352', openLinkKind: 'App', openVia: 'Direct' }));

      const link = control() as HTMLAnchorElement;
      expect(link.tagName).toBe('A');
      expect(link.getAttribute('href')).toBe('tg://user?id=8556787352');
      expect(link.getAttribute('target')).toBeNull();
      expect(link.getAttribute('rel')).toBe('noopener noreferrer');
      expect(link.getAttribute('title')).toBe('Open Telegram (only the program, not the message)');
      expect(link.getAttribute('aria-label')).toBe('Open Telegram for "Topic" (only the program, not the message)');
      expect(textOf(link)).toBe('');
    });

    it.each([
      ['an app link on a Slack note', noteOf({ platform: 'Slack', chatContext: 'DirectMessage', openUrl: 'tg://user?id=8556787352', openLinkKind: 'App', openVia: 'Direct' })],
      ['an app link with a changed target', noteOf({ platform: 'Telegram', chatContext: 'DirectMessage', openUrl: 'tg://resolve?domain=evil', openLinkKind: 'App', openVia: 'Direct' })],
      ['an https address of the kind App', noteOf({ platform: 'Telegram', chatContext: 'DirectMessage', openUrl: TELEGRAM, openLinkKind: 'App', openVia: 'Direct' })],
      ['a tg address of the kind Exact', noteOf({ platform: 'Telegram', chatContext: 'DirectMessage', openUrl: 'tg://user?id=8556787352', openLinkKind: 'Exact', openVia: 'Direct' })],
    ])('shows nothing for %s', async (_name, note) => {
      await create(note);

      expect(host.querySelector('a, button')).toBeNull();
    });

    it('is an icon-only link to a Mastodon post on the instance of the account, with a tooltip that promises nothing', async () => {
      await create(noteOf({ platform: 'Mastodon', chatContext: 'Mention', openUrl: MASTODON, openLinkKind: 'Exact', openVia: 'Direct' }), false, 'mastodon.example');

      const link = control() as HTMLAnchorElement;
      expect(link.getAttribute('href')).toBe(MASTODON);
      expect(link.getAttribute('target')).toBe('_blank');
      expect(link.getAttribute('rel')).toBe('noopener noreferrer');
      expect(link.getAttribute('title')).toBe('Open on your Mastodon instance (may not open the post itself)');
      expect(link.getAttribute('aria-label')).toBe('Open "Topic" on your Mastodon instance (new tab)');
      expect(textOf(link)).toBe('');
    });

    it('is an icon-only link to the reply on Hacker News, without any instance host', async () => {
      await create(noteOf({ platform: 'HackerNews', chatContext: 'Reply', openUrl: HACKER_NEWS, openLinkKind: 'Exact', openVia: 'Direct' }));

      const link = control() as HTMLAnchorElement;
      expect(link.getAttribute('href')).toBe(HACKER_NEWS);
      expect(link.getAttribute('target')).toBe('_blank');
      expect(link.getAttribute('rel')).toBe('noopener noreferrer');
      expect(link.getAttribute('title')).toBe('Open the reply on Hacker News');
      expect(link.getAttribute('aria-label')).toBe('Open "Topic" on Hacker News (new tab)');
      expect(textOf(link)).toBe('');
    });

    it('is an icon-only link to a Discourse post on the forum of the account', async () => {
      await create(noteOf({ platform: 'Discourse', chatContext: 'Mention', openUrl: DISCOURSE, openLinkKind: 'Exact', openVia: 'Direct' }), false, 'forum.example');

      const link = control() as HTMLAnchorElement;
      expect(link.getAttribute('href')).toBe(DISCOURSE);
      expect(link.getAttribute('target')).toBe('_blank');
      expect(link.getAttribute('rel')).toBe('noopener noreferrer');
      expect(link.getAttribute('title')).toBe('Open the post in the forum');
      expect(link.getAttribute('aria-label')).toBe('Open "Topic" in the forum (new tab)');
      expect(textOf(link)).toBe('');
    });

    it.each([
      ['no forum host', null],
      ['another forum host', 'other.example'],
    ])('shows nothing for a Discourse note with %s', async (_name, forum) => {
      await create(noteOf({ platform: 'Discourse', chatContext: 'Mention', openUrl: DISCOURSE, openLinkKind: 'Exact', openVia: 'Direct' }), false, forum);

      expect(control()).toBeNull();
    });

    it('shows nothing for a Hacker News note whose address is not an item of news.ycombinator.com', async () => {
      await create(noteOf({ platform: 'HackerNews', chatContext: 'Reply', openUrl: 'https://evil.example/item?id=1', openLinkKind: 'Exact', openVia: 'Direct' }));

      expect(control()).toBeNull();
    });

    it.each([
      ['no instance host', null],
      ['another instance host', 'other.example'],
    ])('shows nothing for a Mastodon post with %s', async (_name, host) => {
      await create(noteOf({ platform: 'Mastodon', chatContext: 'Mention', openUrl: MASTODON, openLinkKind: 'Exact', openVia: 'Direct' }), false, host);

      expect(control()).toBeNull();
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
      expect(tab?.closeCalls).toBe(0);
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
      expect(tab?.closeCalls).toBe(1);
      expect(toastTexts()).toEqual(['Microsoft is not reachable right now or sent an address that Distill does not open. Try again later.']);
    });

    it.each([
      [404, null, 'This note has no link (any more). Reload the list.'],
      [409, { kind: 'Ambiguous' }, 'This mail is in your mailbox more than once. Find it in Outlook by sender and subject.'],
      [410, { kind: 'MessageGone' }, 'Microsoft no longer finds this mail in your mailbox. It may have been deleted.'],
      [412, { kind: 'OpenLinksNotSetUp' }, '"Open in Outlook" is not set up for this mailbox yet. Set it up under "Settings", section "Accounts", at the mailbox with the icon "Set up opening in Outlook".'],
      [412, { kind: 'OpenLinksNeedRenewal' }, '"Open in Outlook" needs to be set up again for this mailbox. Do it under "Settings", section "Accounts", at the mailbox with the icon "Set up opening in Outlook again".'],
      [422, { kind: 'NoOpenLink' }, 'There is no link to the original for this note.'],
      [424, { kind: 'MailboxNeedsSignIn' }, 'The mailbox first needs a new sign-in with Microsoft. You find it under "Settings", section "Accounts", at the mailbox.'],
      [424, { kind: 'MicrosoftNotConfigured' }, 'The Microsoft sign-in is switched off on this installation (Settings › Accounts › "Advanced"), so the mail cannot be opened.'],
      [424, { kind: 'MicrosoftAppRejected' }, 'Microsoft rejects the sign-in through Distill, so the mail cannot be opened. If your own application id is entered under Settings › Accounts › "Advanced", check it there or use the icon "Use the standard". Otherwise try again later.'],
      [429, { kind: 'GraphThrottled' }, 'Microsoft is slowing down the requests right now. Try again later.'],
      [412, { kind: 'SomethingNew' }, 'That did not work. Please try again.'],
      [502, { kind: 'MicrosoftUnavailable' }, 'Microsoft is not reachable right now or sent an address that Distill does not open. Try again later.'],
      [500, null, 'That did not work. Please try again.'],
    ])('closes the tab and shows the translated reason in a toast on %i %o', async (status, body, text) => {
      await create(outlookNote());

      await click();
      http.expectOne(ROUTE).flush(body, { status, statusText: 'failure' });
      await settle(fixture);

      expect(tab?.closeCalls).toBe(1);
      expect(tab?.replaced).toEqual([]);
      expect((control() as HTMLButtonElement).disabled).toBe(false);
      expect(toastTexts()).toEqual([text]);
    });

    it('shows no toast of its own when the session ended (401)', async () => {
      await create(outlookNote());

      await click();
      http.expectOne(ROUTE).flush(null, { status: 401, statusText: 'failure' });
      await settle(fixture);

      expect(tab?.closeCalls).toBe(1);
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

      expect(tab?.closeCalls).toBe(1);
      expect(http.expectOne(ROUTE).cancelled).toBe(true);
    });

    it('takes the opener from the blank tab at once, before the answer is in', async () => {
      await create(outlookNote());

      await click();

      expect(tab?.opener).toBeNull();
      http.expectOne(ROUTE).flush({ linkKind: 'Exact', url: OUTLOOK });
    });

    it('ends silently when the owner closed the blank tab before the answer: no toast, no link, the button is free again', async () => {
      await create(outlookNote());

      await click();
      (tab as FakeTab).closed = true;
      http.expectOne(ROUTE).flush({ linkKind: 'Exact', url: OUTLOOK });
      await settle(fixture);

      expect(tab?.replaced).toEqual([]);
      expect(toastTexts()).toEqual([]);
      expect(host.querySelector('a.open-original-link')).toBeNull();
      expect((control() as HTMLButtonElement).disabled).toBe(false);
    });

    it('ends silently on a refusal too when the tab is already closed', async () => {
      await create(outlookNote());

      await click();
      (tab as FakeTab).closed = true;
      http.expectOne(ROUTE).flush({ kind: 'MessageGone' }, { status: 410, statusText: 'Gone' });
      await settle(fixture);

      expect(toastTexts()).toEqual([]);
      expect((control() as HTMLButtonElement).disabled).toBe(false);
    });

    it('falls back to the link, not to an unhandled error, when the tab cannot be sent to the address', async () => {
      await create(outlookNote());

      await click();
      (tab as FakeTab).replaceError = new Error('blocked');
      http.expectOne(ROUTE).flush({ linkKind: 'Exact', url: OUTLOOK });
      await settle(fixture);

      expect(tab?.closeCalls).toBe(1);
      expect((control() as HTMLAnchorElement).getAttribute('href')).toBe(OUTLOOK);
      expect(toastTexts()).toEqual(['Your browser blocked the new tab. Press the icon once more and the mail opens.']);
    });

    it('survives a tab that cannot even be closed after the failed redirect', async () => {
      await create(outlookNote());

      await click();
      const failing = tab as FakeTab;
      failing.replaceError = new Error('blocked');
      failing.close = () => {
        throw new Error('gone');
      };
      http.expectOne(ROUTE).flush({ linkKind: 'Exact', url: OUTLOOK });
      await settle(fixture);

      expect((control() as HTMLAnchorElement).getAttribute('href')).toBe(OUTLOOK);
    });

    it('keeps the focus on the control when the button turns into a link', async () => {
      tab = null;
      await create(outlookNote());
      (control() as HTMLButtonElement).focus();

      await click();
      http.expectOne(ROUTE).flush({ linkKind: 'Exact', url: OUTLOOK });
      await settle(fixture);

      const link = control() as HTMLAnchorElement;
      expect(link.tagName).toBe('A');
      expect(document.activeElement).toBe(link);
    });

    it('gives the focus back to the button after a refusal', async () => {
      await create(outlookNote());
      (control() as HTMLButtonElement).focus();

      await click();
      http.expectOne(ROUTE).flush({ kind: 'Ambiguous' }, { status: 409, statusText: 'Conflict' });
      await settle(fixture);

      expect(document.activeElement).toBe(control());
    });

    it('sends exactly one request and opens exactly one tab for a second click after a refusal', async () => {
      await create(outlookNote());

      await click();
      http.expectOne(ROUTE).flush({ kind: 'Ambiguous' }, { status: 409, statusText: 'Conflict' });
      await settle(fixture);
      expect(opened).toBe(1);
      const second = fakeTab();
      tab = second;
      await click();

      expect(opened).toBe(2);
      http.expectOne(ROUTE).flush({ linkKind: 'Exact', url: OUTLOOK });
      await settle(fixture);
      expect(second.replaced).toEqual([OUTLOOK]);
    });

    it('starts nothing when the link of the blocker fallback is pressed', async () => {
      tab = null;
      await create(outlookNote());

      await click();
      http.expectOne(ROUTE).flush({ linkKind: 'Exact', url: OUTLOOK });
      await settle(fixture);
      const link = control() as HTMLAnchorElement;
      link.addEventListener('click', (event) => event.preventDefault());
      link.click();
      await settle(fixture);

      expect(opened).toBe(1);
      http.expectNone(ROUTE);
    });

    it.each([
      ['a wait of 45 seconds', { 'Retry-After': '45' }, 'Microsoft is slowing down the requests right now. Try again in 45 seconds.'],
      ['a wait of one second', { 'Retry-After': '1' }, 'Microsoft is slowing down the requests right now. Try again in one second.'],
      ['a wait of 10 minutes', { 'Retry-After': '600' }, 'Microsoft is slowing down the requests right now. Try again in about 10 minutes.'],
      ['no header', {}, 'Microsoft is slowing down the requests right now. Try again later.'],
      ['an unreadable header', { 'Retry-After': 'soon' }, 'Microsoft is slowing down the requests right now. Try again later.'],
      ['a header of zero', { 'Retry-After': '0' }, 'Microsoft is slowing down the requests right now. Try again later.'],
      ['a header above the promised 3600', { 'Retry-After': '3601' }, 'Microsoft is slowing down the requests right now. Try again later.'],
    ])('says on a throttled answer with %s how long to wait', async (_name, headers, text) => {
      await create(outlookNote());

      await click();
      http.expectOne(ROUTE).flush({ kind: 'GraphThrottled' }, { status: 429, statusText: 'Too Many Requests', headers });
      await settle(fixture);

      expect(toastTexts()).toEqual([text]);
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

  describe('the vault key and the service link', () => {
    const GITHUB_ENTRY = 'https://github.com/notifications';
    const VAULT = 'data-distill-vault-service';
    const envelope = (): HTMLElement | null => host.querySelector('.open-mail-link');
    const service = (change: Partial<NoteListItem>): NoteListItem =>
      noteOf({ serviceKey: 'github', serviceName: 'GitHub', serviceAuthenticity: 'Verified', serviceEntryUrl: GITHUB_ENTRY, ...change });

    it.each([
      ['a Slack message', noteOf({ platform: 'Slack', chatContext: 'DirectMessage', openUrl: SLACK, openLinkKind: 'Exact', openVia: 'Direct' }), null, 'slack'],
      ['a Mastodon post', noteOf({ platform: 'Mastodon', chatContext: 'Mention', openUrl: MASTODON, openLinkKind: 'Exact', openVia: 'Direct' }), 'mastodon.example', 'mastodon'],
      ['a Hacker News reply', noteOf({ platform: 'HackerNews', chatContext: 'Reply', openUrl: HACKER_NEWS, openLinkKind: 'Exact', openVia: 'Direct' }), null, 'hackernews'],
      ['a Discourse post', noteOf({ platform: 'Discourse', chatContext: 'Mention', openUrl: DISCOURSE, openLinkKind: 'Exact', openVia: 'Direct' }), 'forum.example', 'discourse'],
    ])('puts the vault key on the direct link of %s', async (_name, note, instanceHost, key) => {
      await create(note, false, instanceHost);

      expect(control()?.getAttribute(VAULT)).toBe(key);
      expect(envelope()).toBeNull();
    });

    it.each([
      ['a Telegram message', noteOf({ platform: 'Telegram', chatContext: 'Mention', openUrl: TELEGRAM, openLinkKind: 'Exact', openVia: 'Direct' })],
      ['the Telegram program link', noteOf({ platform: 'Telegram', chatContext: 'DirectMessage', openUrl: 'tg://user?id=8556787352', openLinkKind: 'App', openVia: 'Direct' })],
      ['an ordinary mail with a Gmail search', noteOf({ openUrl: GMAIL_SEARCH, openLinkKind: 'Search', openVia: 'Direct' })],
      ['a forged GitHub mail with a Gmail search', service({ serviceAuthenticity: 'Failed', serviceName: null, openUrl: GMAIL_SEARCH, openLinkKind: 'Search', openVia: 'Direct' })],
      ['a forged GitHub mail in Outlook', service({ serviceAuthenticity: 'Failed', serviceName: null, openLinkKind: 'Exact', openVia: 'OnRequest' })],
    ])('puts no vault key and no service link on %s', async (_name, note) => {
      await create(note);

      expect(host.querySelectorAll('a, button').length).toBe(1);
      expect(control()?.hasAttribute(VAULT)).toBe(false);
      expect(control()?.getAttribute('href')).not.toBe(GITHUB_ENTRY);
      expect(envelope()).toBeNull();
    });

    it('keeps the Outlook button of a verified service mail free of the vault key when the entry page is refused', async () => {
      await create(service({ serviceEntryUrl: 'https://evil.example/notifications', openLinkKind: 'Exact', openVia: 'OnRequest' }));

      expect(control()?.tagName).toBe('BUTTON');
      expect(control()?.hasAttribute(VAULT)).toBe(false);
      expect(envelope()).toBeNull();
    });

    it.each([
      ['a Gmail search', { openUrl: GMAIL_SEARCH, openLinkKind: 'Search' as const }],
      ['a mailbox link', { openUrl: GMX, openLinkKind: 'Mailbox' as const }],
    ])('keeps the direct %s of a verified service mail free of the vault key when the entry page is refused', async (_name, link) => {
      await create(service({ serviceEntryUrl: 'https://evil.example/notifications', openVia: 'Direct', ...link }));

      expect(control()?.tagName).toBe('A');
      expect(control()?.getAttribute('href')).toBe(link.openUrl);
      expect(control()?.hasAttribute(VAULT)).toBe(false);
      expect(envelope()).toBeNull();
    });

    it('opens a verified service mail on the entry page of its service, with the vault key, and keeps the Gmail search on the envelope', async () => {
      await create(service({ openUrl: GMAIL_SEARCH, openLinkKind: 'Search', openVia: 'Direct' }));

      const link = control() as HTMLAnchorElement;
      expect(link.tagName).toBe('A');
      expect(link.getAttribute('href')).toBe(GITHUB_ENTRY);
      expect(link.getAttribute('target')).toBe('_blank');
      expect(link.getAttribute('rel')).toBe('noopener noreferrer');
      expect(link.getAttribute(VAULT)).toBe('github');
      expect(link.getAttribute('title')).toBe('Open GitHub (the page of the service, not the mail)');
      expect(link.getAttribute('aria-label')).toBe('Open GitHub for "Topic" (new tab, not the mail)');
      expect(link.classList.contains('btn-primary')).toBe(true);
      expect(textOf(link)).toBe('');
      const mail = envelope() as HTMLAnchorElement;
      expect(mail.tagName).toBe('A');
      expect(mail.getAttribute('href')).toBe(GMAIL_SEARCH);
      expect(mail.getAttribute('target')).toBe('_blank');
      expect(mail.getAttribute('rel')).toBe('noopener noreferrer');
      expect(mail.hasAttribute(VAULT)).toBe(false);
      expect(mail.classList.contains('open-original-link')).toBe(false);
      expect(mail.classList.contains('btn-primary')).toBe(false);
      expect(mail.getAttribute('title')).toBe('Search in Gmail (Gmail shows the mail as a search result)');
      expect(mail.getAttribute('aria-label')).toBe('Search "Topic" in Gmail (new tab)');
      expect(mail.querySelector('svg[data-icon="envelope"]')).not.toBeNull();
      expect(textOf(mail)).toBe('');
    });

    it('offers only the service link for a verified service mail without a mail link', async () => {
      await create(service({}));

      expect(host.querySelectorAll('a, button').length).toBe(1);
      expect(control()?.getAttribute('href')).toBe(GITHUB_ENTRY);
    });

    it.each([
      ['no service name', { serviceName: null }],
      ['an empty service name', { serviceName: '' }],
      ['an entry page on a foreign host', { serviceEntryUrl: 'https://evil.example/' }],
      ['an entry page over http', { serviceEntryUrl: 'http://github.com/notifications' }],
    ])('keeps the mail link as the one control for a verified service mail with %s', async (_name, change) => {
      await create(service({ openUrl: GMAIL_SEARCH, openLinkKind: 'Search', openVia: 'Direct', ...change }));

      expect(host.querySelectorAll('a, button').length).toBe(1);
      expect(control()?.getAttribute('href')).toBe(GMAIL_SEARCH);
      expect(envelope()).toBeNull();
    });

    describe('with Outlook on request behind the envelope', () => {
      const outlookService = (): NoteListItem => service({ openLinkKind: 'Exact', openVia: 'OnRequest' });

      it('keeps the Outlook button on the envelope, free of the vault key', async () => {
        await create(outlookService());

        expect(control()?.getAttribute('href')).toBe(GITHUB_ENTRY);
        const button = envelope() as HTMLButtonElement;
        expect(button.tagName).toBe('BUTTON');
        expect(button.hasAttribute(VAULT)).toBe(false);
        expect(button.getAttribute('title')).toBe('Open the original (Outlook then marks the mail as read)');
        expect(button.getAttribute('aria-label')).toBe('Open "Topic" in Outlook (new tab, Outlook marks the mail as read)');
        expect(button.querySelector('svg[data-icon="envelope"]')).not.toBeNull();
      });

      it('opens the mail in Outlook from the envelope', async () => {
        await create(outlookService());

        (envelope() as HTMLButtonElement).click();
        await settle(fixture);
        expect((envelope() as HTMLButtonElement).disabled).toBe(true);
        http.expectOne(ROUTE).flush({ linkKind: 'Exact', url: OUTLOOK });
        await settle(fixture);

        expect(tab?.replaced).toEqual([OUTLOOK]);
        expect(control()?.getAttribute('href')).toBe(GITHUB_ENTRY);
      });

      it('gives the focus back to the envelope after a refusal', async () => {
        await create(outlookService());
        (envelope() as HTMLButtonElement).focus();

        (envelope() as HTMLButtonElement).click();
        await settle(fixture);
        http.expectOne(ROUTE).flush({ kind: 'Ambiguous' }, { status: 409, statusText: 'Conflict' });
        await settle(fixture);

        expect(document.activeElement).toBe(envelope());
      });

      it('turns the envelope, not the service link, into the Outlook link when the browser blocked the tab', async () => {
        tab = null;
        await create(outlookService());

        (envelope() as HTMLButtonElement).click();
        await settle(fixture);
        http.expectOne(ROUTE).flush({ linkKind: 'Exact', url: OUTLOOK });
        await settle(fixture);

        const mail = envelope() as HTMLAnchorElement;
        expect(mail.tagName).toBe('A');
        expect(mail.getAttribute('href')).toBe(OUTLOOK);
        expect(mail.hasAttribute(VAULT)).toBe(false);
        expect(document.activeElement).toBe(mail);
        expect(control()?.getAttribute('href')).toBe(GITHUB_ENTRY);
        expect(control()?.getAttribute(VAULT)).toBe('github');
      });
    });

    it('keeps the Outlook fallback link free of the vault key, also on a verified service mail whose entry page is refused', async () => {
      tab = null;
      await create(service({ serviceEntryUrl: 'https://evil.example/', openLinkKind: 'Exact', openVia: 'OnRequest' }));

      await click();
      http.expectOne(ROUTE).flush({ linkKind: 'Exact', url: OUTLOOK });
      await settle(fixture);

      expect(control()?.getAttribute('href')).toBe(OUTLOOK);
      expect(control()?.hasAttribute(VAULT)).toBe(false);
    });

    it('shows the service link and the envelope as small icons in the compact form, with room for both', async () => {
      await create(service({ openUrl: GMX, openLinkKind: 'Mailbox', openVia: 'Direct' }), true);

      const link = control() as HTMLAnchorElement;
      expect(link.classList.contains('compact')).toBe(true);
      expect(link.classList.contains('btn')).toBe(false);
      expect(link.getAttribute(VAULT)).toBe('github');
      expect(envelope()?.getAttribute('href')).toBe(GMX);
      expect(host.classList.contains('note-open-compact')).toBe(true);
      expect(host.classList.contains('note-open-pair')).toBe(true);
    });

    it('reserves no room for a pair when there is only one control', async () => {
      await create(noteOf({ openUrl: GMX, openLinkKind: 'Mailbox', openVia: 'Direct' }), true);

      expect(host.classList.contains('note-open-pair')).toBe(false);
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

  describe('the check on return', () => {
    const spyOnOpened = () => vi.spyOn(TestBed.inject(NoteRecheckService), 'noteOpened');

    it('tells the recheck service that the note was opened when its direct mail link is clicked', async () => {
      const note = noteOf({ openUrl: GMX, openLinkKind: 'Mailbox', openVia: 'Direct' });
      await create(note);
      const noteOpened = spyOnOpened();
      const link = control() as HTMLAnchorElement;
      link.addEventListener('click', (event) => event.preventDefault());

      link.click();

      expect(noteOpened).toHaveBeenCalledWith(note);
    });

    it('tells it when the Outlook button asks for the address', async () => {
      const note = noteOf({ openLinkKind: 'Exact', openVia: 'OnRequest' });
      await create(note);
      const noteOpened = spyOnOpened();

      await click();

      expect(noteOpened).toHaveBeenCalledWith(note);
      http.expectOne(ROUTE).flush({ linkKind: 'Exact', url: OUTLOOK });
      await settle(fixture);
    });

    it('tells it when the direct link of a Slack note is clicked', async () => {
      const note = noteOf({ platform: 'Slack', chatContext: 'DirectMessage', openUrl: SLACK, openLinkKind: 'Exact', openVia: 'Direct' });
      await create(note);
      const noteOpened = spyOnOpened();
      const link = control() as HTMLAnchorElement;
      link.addEventListener('click', (event) => event.preventDefault());

      link.click();

      expect(noteOpened).toHaveBeenCalledWith(note);
    });

    it('tells it when the Telegram program link is clicked', async () => {
      const note = noteOf({ platform: 'Telegram', chatContext: 'DirectMessage', openUrl: 'tg://user?id=8556787352', openLinkKind: 'App', openVia: 'Direct' });
      await create(note);
      const noteOpened = spyOnOpened();
      const link = control() as HTMLAnchorElement;
      link.addEventListener('click', (event) => event.preventDefault());

      link.click();

      expect(noteOpened).toHaveBeenCalledWith(note);
    });

    it('does not count a click that opens no mail, for a note that shows the setup gear', async () => {
      await create(noteOf({ openLinkKind: 'Exact', openVia: 'SetUp' }));
      const noteOpened = spyOnOpened();

      host.click();

      expect(host.querySelector('.open-set-up')).not.toBeNull();
      expect(noteOpened).not.toHaveBeenCalled();
    });
  });
});
