// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting, TestRequest } from '@angular/common/http/testing';
import { NgTemplateOutlet } from '@angular/common';
import { Component, importProvidersFrom, inject, signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { TranslateLoader, TranslateModule, TranslateService } from '@ngx-translate/core';
import { CLOCK } from '../../../application/polling/clock.token';
import { LanguageService } from '../../../application/preferences/language.service';
import { StorageKeys } from '../../../domain/constants/storage-keys.constants';
import { safeSlackOpenUrl } from '../../../domain/helpers/slack-open-url.helper';
import { SourceAccountSummary } from '../../../domain/models/mailboxes/source-account-summary.interface';
import { NoteListItem } from '../../../domain/models/notes/note-list-item.interface';
import { NoteStateCounts } from '../../../domain/models/notes/note-state-counts.interface';
import { PagedList } from '../../../domain/models/shared/paged-list.interface';
import { BundledTranslateLoader } from '../../../testing/bundled-translate-loader.testing';
import { PreferenceStorageService } from '../../../infrastructure/storage/preference-storage.service';
import { modelOf, providerOf } from '../../../testing/ai-settings.testing';
import { HeaderSlotService } from '../../surface/header/header-slot.service';
import { NotesComponent } from './notes.component';

@Component({
  selector: 'app-page-with-header',
  imports: [NgTemplateOutlet, NotesComponent],
  template: `<div class="test-header"><ng-container *ngTemplateOutlet="slot.template()" /></div>@if (open()) {<app-notes />}`,
})
class PageWithHeaderComponent {
  readonly slot = inject(HeaderSlotService);
  readonly open = signal(true);
}

const TODAY_LOCAL_MS = new Date(2026, 10, 27, 10, 0).getTime();
const LISTED_AT = '2026-11-28T09:00:00.000Z';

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

const note = (overrides: Partial<NoteListItem> = {}): NoteListItem => ({
  messageRefId: 'ref-1',
  sourceAccountId: 'a-1',
  sourceAccountName: 'Privat',
  platform: 'Mail',
  senderName: 'Anna Muster',
  senderAddress: 'anna@example.org',
  subject: 'Offerte Dachsanierung',
  receivedUtc: '2026-11-26T08:30:00Z',
  topic: 'Offerte bis Dezember',
  gist: 'Anna wartet auf deine Zusage.',
  expectedAction: 'Zusage oder Absage schicken',
  deadline: '2026-12-01',
  importance: 4,
  kind: 'Request',
  reason: 'Eine Frist und eine direkte Frage.',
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

const exact = (openUrl: string): Partial<NoteListItem> => ({ openUrl, openLinkKind: 'Exact', openVia: 'Direct' });

const pageOf = (items: readonly NoteListItem[], totalCount = items.length, page = 1): PagedList<NoteListItem> => ({
  items,
  totalCount,
  page,
  pageSize: 50,
});

describe('NotesComponent', () => {
  let fixture: ComponentFixture<PageWithHeaderComponent>;
  let host: HTMLElement;
  let http: HttpTestingController;
  let translate: TranslateService;
  let storedLanguage = 'en';

  const create = async (): Promise<void> => {
    TestBed.configureTestingModule({
      imports: [PageWithHeaderComponent],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([]),
        { provide: CLOCK, useValue: () => TODAY_LOCAL_MS },
        {
          provide: PreferenceStorageService,
          useValue: { read: (key: string) => (key === StorageKeys.LANGUAGE ? storedLanguage : null), write: vi.fn() },
        },
        importProvidersFrom(TranslateModule.forRoot({ loader: { provide: TranslateLoader, useClass: BundledTranslateLoader } })),
      ],
    });
    translate = TestBed.inject(TranslateService);
    TestBed.inject(LanguageService).start();
    http = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(PageWithHeaderComponent);
    fixture.detectChanges();
    await fixture.whenStable();
    host = fixture.nativeElement as HTMLElement;
  };

  const settle = async (): Promise<void> => {
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.detectChanges();
  };

  const notesRequest = (): TestRequest => {
    const requests = http.match((candidate) => candidate.url === '/api/notes');
    expect(requests.length).toBe(1);
    return requests[0];
  };

  const answerCounts = (counts: NoteStateCounts = { open: 0, steppedBack: 0, done: 0, listedAtUtc: LISTED_AT, openDigest: 'd41d8cd98f00b204e9800998ecf8427e', steppedBackDigest: 'd41d8cd98f00b204e9800998ecf8427e' }): void =>
    http
      .match((candidate) => candidate.url === '/api/notes/counts')
      .filter((request) => !request.cancelled)
      .forEach((request) => request.flush(counts));

  const open = async (list: PagedList<NoteListItem>, accounts: readonly SourceAccountSummary[] = [ACCOUNT]): Promise<void> => {
    await create();
    http.expectOne('/api/source-accounts').flush(accounts);
    notesRequest().flush(list);
    answerCounts({ open: list.totalCount, steppedBack: 0, done: 0, listedAtUtc: LISTED_AT, openDigest: 'd41d8cd98f00b204e9800998ecf8427e', steppedBackDigest: 'd41d8cd98f00b204e9800998ecf8427e' });
    await settle();
  };

  const answerReadiness = async (usable: boolean): Promise<void> => {
    http.expectOne('/api/llm/providers').flush([providerOf({ isEnabled: usable })]);
    http.expectOne('/api/llm/models').flush([modelOf({ isDefault: true })]);
    await settle();
  };

  const choose = async (id: string, value: string): Promise<void> => {
    const select = host.querySelector(`#${id}`) as HTMLSelectElement;
    select.value = value;
    select.dispatchEvent(new Event('change'));
    await settle();
  };

  const articles = (): HTMLElement[] => Array.from(host.querySelectorAll('article'));
  const text = (element: Element | null): string => (element?.textContent ?? '').replace(/\s+/g, ' ').trim();

  afterEach(() => {
    http
      .match((candidate) => candidate.url === '/api/notes/counts')
      .filter((request) => !request.cancelled)
      .forEach((request) => request.flush({ open: 1, steppedBack: 0, done: 0, listedAtUtc: '2026-11-28T09:00:00.000Z', openDigest: 'd41d8cd98f00b204e9800998ecf8427e', steppedBackDigest: 'd41d8cd98f00b204e9800998ecf8427e' }));
    http.verify();
    vi.restoreAllMocks();
    storedLanguage = 'en';
    document.documentElement.removeAttribute('lang');
  });

  describe('a note', () => {
    it('shows importance with a text, kind, sender, subject, time, gist, expected action, deadline and reason', async () => {
      await open(pageOf([note()]));

      const article = articles()[0];
      expect(text(article.querySelector('h2'))).toBe('Offerte bis Dezember');
      expect(text(article.querySelector('.importance'))).toBe('Importance 4');
      expect(text(article.querySelector('.kind'))).toBe('Request');
      expect(text(article)).toContain('Anna wartet auf deine Zusage.');
      expect(text(article)).toContain('What to do');
      expect(text(article)).toContain('Zusage oder Absage schicken');
      expect(text(article.querySelector('.deadline'))).toBe('Deadline: Dec 1, 2026');
      expect(text(article)).toContain('From Anna Muster');
      expect(text(article)).toContain('anna@example.org');
      expect(text(article)).toContain('Subject: Offerte Dachsanierung');
      expect(text(article)).toContain('Account: Privat');
      expect(text(article.querySelector('.received'))).toMatch(/^Received: Nov 26, 2026/);
      expect(text(article.querySelector('details summary'))).toBe('Why this importance?');
      expect(text(article.querySelector('details'))).toContain('Eine Frist und eine direkte Frage.');
    });

    it('says in words that a past deadline is overdue', async () => {
      await open(pageOf([note({ deadline: '2026-11-26' })]));

      const deadline = articles()[0].querySelector('.deadline') as HTMLElement;
      expect(text(deadline)).toBe('Deadline: Nov 26, 2026 – overdue');
      expect(deadline.classList.contains('deadline-overdue')).toBe(true);
    });

    it('says in words that the deadline is today', async () => {
      await open(pageOf([note({ deadline: '2026-11-27' })]));

      expect(text(articles()[0].querySelector('.deadline'))).toBe('Deadline: today, Nov 27, 2026');
    });

    it('hides the expected action and the deadline when there are none', async () => {
      await open(pageOf([note({ expectedAction: null, deadline: null })]));

      const article = articles()[0];
      expect(article.querySelector('.expected-action')).toBeNull();
      expect(article.querySelector('.deadline')).toBeNull();
      expect(text(article)).not.toContain('What to do');
    });

    it.each([
      ['Request', 'Request', 'Anfrage'],
      ['Reply', 'Reply', 'Antwort'],
      ['Notification', 'Notification', 'Meldung'],
    ] as const)('names the kind %s as %s in English and %s in German', async (kind, english, german) => {
      await open(pageOf([note({ kind })]));
      expect(text(host.querySelector('.kind'))).toBe(english);

      TestBed.inject(LanguageService).setLanguage('de');
      await settle();

      expect(text(host.querySelector('.kind'))).toBe(german);
    });

    it.each(['Invitation', 'toString', '__proto__'])('names a kind it does not know (%s) neutrally, never by the raw value', async (kind) => {
      await open(pageOf([note({ kind: kind as NoteListItem['kind'] })]));

      expect(text(host.querySelector('.kind'))).toBe('Other');
    });

    it('shows the importance as text in every level, so it is not carried by colour alone', async () => {
      await open(pageOf([1, 2, 3, 4, 5].map((importance) => note({ messageRefId: `r${importance}`, importance }))));

      expect(articles().map((article) => text(article.querySelector('.importance')))).toEqual([
        'Importance 1',
        'Importance 2',
        'Importance 3',
        'Importance 4',
        'Importance 5',
      ]);
      expect(articles().map((article) => article.querySelector('.importance')?.className.match(/importance-(high|mid|low)/)?.[1])).toEqual([
        'low',
        'low',
        'mid',
        'high',
        'high',
      ]);
    });

    it('shows the address when the sender has no name', async () => {
      await open(pageOf([note({ senderName: '', senderAddress: 'noreply@example.org' })]));

      expect(text(articles()[0])).toContain('From noreply@example.org');
    });

    it('renders every text from the note as plain text, never as HTML or as a link', async () => {
      const hostile = '<img src="x" onerror="alert(1)"><a href="javascript:alert(1)">klick</a>';
      await open(
        pageOf([
          note({
            topic: hostile,
            gist: hostile,
            expectedAction: hostile,
            reason: hostile,
            subject: hostile,
            senderName: hostile,
            senderAddress: 'mailto:evil@example.org',
            sourceAccountName: hostile,
          }),
        ]),
      );

      const article = articles()[0];
      expect(article.querySelector('img')).toBeNull();
      expect(article.querySelector('a')).toBeNull();
      expect(text(article.querySelector('h2'))).toBe(hostile);
      expect(text(article)).toContain('mailto:evil@example.org');
    });
  });

  describe('dates and times', () => {
    it('shows a deadline as the same calendar day when the browser is west of UTC', async () => {
      const previous = process.env['TZ'];
      process.env['TZ'] = 'America/Los_Angeles';
      try {
        expect(new Intl.DateTimeFormat().resolvedOptions().timeZone).toBe('America/Los_Angeles');
        await open(pageOf([note({ deadline: '2026-12-01' })]));

        expect(text(host.querySelector('.deadline'))).toBe('Deadline: Dec 1, 2026');
      } finally {
        if (previous === undefined) delete process.env['TZ'];
        else process.env['TZ'] = previous;
      }
    });

    it('shows a deadline as the same calendar day when the browser is east of UTC', async () => {
      const previous = process.env['TZ'];
      process.env['TZ'] = 'Pacific/Auckland';
      try {
        expect(new Intl.DateTimeFormat().resolvedOptions().timeZone).toBe('Pacific/Auckland');
        await open(pageOf([note({ deadline: '2026-12-01' })]));

        expect(text(host.querySelector('.deadline'))).toBe('Deadline: Dec 1, 2026');
      } finally {
        if (previous === undefined) delete process.env['TZ'];
        else process.env['TZ'] = previous;
      }
    });

    it('shows the received time in the time zone of the browser', async () => {
      const previous = process.env['TZ'];
      process.env['TZ'] = 'Pacific/Auckland';
      try {
        await open(pageOf([note({ receivedUtc: '2026-11-26T23:30:00Z' })]));

        expect(text(host.querySelector('.received'))).toContain('Nov 27, 2026');
      } finally {
        if (previous === undefined) delete process.env['TZ'];
        else process.env['TZ'] = previous;
      }
    });

    it('shows the dates in German and renders them again when the language changes', async () => {
      await open(pageOf([note()]));
      expect(text(host.querySelector('.deadline'))).toBe('Deadline: Dec 1, 2026');

      TestBed.inject(LanguageService).setLanguage('de');
      await settle();

      expect(text(host.querySelector('.deadline'))).toBe('Frist: 01.12.2026');
      expect(text(host.querySelector('.received'))).toMatch(/^Erhalten: 26\.11\.2026/);
    });
  });

  describe('the header of a card', () => {
    it('holds the account with its icon, the short received time with the full one as tooltip, and importance, kind and deadline', async () => {
      const previous = process.env['TZ'];
      process.env['TZ'] = 'UTC';
      try {
        await open(pageOf([note()]));

        const head = articles()[0].querySelector('header.note-head') as HTMLElement;
        expect(text(head.querySelector('.mailbox-name'))).toBe('Privat');
        expect(head.querySelector('.note-account-icon svg')?.getAttribute('data-icon')).toBe('mail-envelope');
        expect(text(head.querySelector('.received-short'))).toBe('11/26, 08:30 AM');
        expect(head.querySelector('.received')?.getAttribute('title')).toMatch(/^Received: Nov 26, 2026/);
        expect(head.querySelector('.received')?.getAttribute('datetime')).toBe('2026-11-26T08:30:00Z');
        expect(text(head.querySelector('.note-badges .importance'))).toBe('Importance 4');
        expect(text(head.querySelector('.note-badges .kind'))).toBe('Request');
        expect(text(head.querySelector('.note-badges .deadline'))).toBe('Deadline: Dec 1, 2026');
        expect(articles()[0].querySelector('.meta .received')).toBeNull();
      } finally {
        if (previous === undefined) delete process.env['TZ'];
        else process.env['TZ'] = previous;
      }
    });

    it('names the year only for a message of an earlier year, in German too', async () => {
      const previous = process.env['TZ'];
      process.env['TZ'] = 'UTC';
      storedLanguage = 'de';
      try {
        await open(pageOf([note({ messageRefId: 'r-1' }), note({ messageRefId: 'r-2', receivedUtc: '2025-12-30T17:05:00Z' })]));

        expect(text(articles()[0].querySelector('.received-short'))).toBe('26.11., 08:30');
        expect(text(articles()[1].querySelector('.received-short'))).toBe('30.12.2025, 17:05');
      } finally {
        if (previous === undefined) delete process.env['TZ'];
        else process.env['TZ'] = previous;
      }
    });
  });

  describe('a chat note', () => {
    const SLACK_LINK = 'https://team.slack.com/archives/D0123ABCD/p1764230400123456';
    const SLACK_ACCOUNT: SourceAccountSummary = {
      ...ACCOUNT,
      id: 's-1',
      displayName: 'Team Muster',
      host: 'team-muster.slack.com',
      userName: 'anna',
      folder: '',
      authKind: 'SlackUserToken',
      kind: 'Slack',
    };
    const chat = (overrides: Partial<NoteListItem> = {}): NoteListItem =>
      note({
        platform: 'Slack',
        sourceAccountId: 's-1',
        sourceAccountName: 'Team Muster',
        senderName: 'Anna Muster',
        senderAddress: 'U0123ABCD',
        subject: 'Anna Muster',
        chatContext: 'DirectMessage',
        ...overrides,
      });

    it('says the kind of conversation, its label and the account instead of a subject, and never shows the Slack user id', async () => {
      await open(pageOf([chat()]), [ACCOUNT, SLACK_ACCOUNT]);

      const article = articles()[0];
      expect(text(article)).toContain('From Anna Muster');
      expect(text(article)).toContain('Direct message: Anna Muster');
      expect(text(article)).toContain('Account: Team Muster');
      expect(text(article)).not.toContain('Subject:');
      expect(text(article)).not.toContain('U0123ABCD');
      expect(article.querySelector('[title="U0123ABCD"]')).toBeNull();
    });

    it.each([
      ['GroupMessage', 'Gruppennachricht', 'Group message', 'Gruppennachricht'],
      ['ThreadReply', '#general (Thread)', 'Thread reply: #general', '(Thread)'],
      ['Mention', '#general', 'Mention: #general', '(Thread)'],
    ] as const)('names the kind %s with the label', async (chatContext, subject, expected, absent) => {
      await open(pageOf([chat({ chatContext, subject })]));

      expect(text(articles()[0])).toContain(expected);
      expect(text(articles()[0])).not.toContain(absent);
    });

    it('says "someone" and "a conversation" when Slack gave no name and no label', async () => {
      await open(pageOf([chat({ senderName: '', subject: '' })]));

      const article = articles()[0];
      expect(text(article)).toContain('From someone');
      expect(text(article)).toContain('Direct message: a conversation');
      expect(text(article)).not.toContain('U0123ABCD');
    });

    it('never shows the raw team id of an account without a name, in the note and in the account filter', async () => {
      const unnamed: SourceAccountSummary = { ...SLACK_ACCOUNT, displayName: '' };
      await open(pageOf([chat({ sourceAccountName: 'T0123ABCD' })]), [ACCOUNT, unnamed]);

      expect(text(articles()[0])).toContain('Account: team-muster.slack.com');
      expect(Array.from(host.querySelectorAll('#notes-filter-mailbox option')).map((option) => text(option))).toEqual(['all', 'Privat', 'team-muster.slack.com']);
      expect(host.textContent).not.toContain('T0123ABCD');
    });

    it('says "Slack workspace" for an account that is not in the list and has only a raw team id', async () => {
      await open(pageOf([chat({ sourceAccountName: 'T0123ABCD' })]), [ACCOUNT]);

      expect(text(articles()[0])).toContain('Account: Slack workspace');
      expect(host.textContent).not.toContain('T0123ABCD');
    });

    it('marks a note made without AI, with an explanation as its tooltip', async () => {
      await open(pageOf([chat({ withoutAi: true, kind: 'Notification' })]));

      const badge = articles()[0].querySelector('.without-ai') as HTMLElement;
      expect(text(badge)).toBe('without AI');
      expect(badge.getAttribute('title')).toBe('Distill wrote this note without AI, by a fixed rule.');
    });

    it.each([
      ['PreviewRestrictedBySender', 'Preview restricted by the sender.'],
      ['DisappearingOrViewOnce', 'A disappearing or view-once message. Distill shows none of it.'],
      ['DeletedBySender', 'Deleted by the sender.'],
    ] as const)('says in plain words the notice %s of a WhatsApp or Signal note', async (notice, words) => {
      await open(pageOf([chat({ platform: 'WhatsApp', withoutAi: true, kind: 'Notification', notice })]));

      expect(text(articles()[0].querySelector('.note-notice') as HTMLElement)).toBe(words);
    });

    it('shows no notice for "None" or a value it does not know', async () => {
      await open(pageOf([chat({ notice: 'None' }), chat({ messageRefId: 'r-2', platform: 'Signal', notice: 'Surprise' as never })]));

      expect(articles()[0].querySelector('.note-notice')).toBeNull();
      expect(articles()[1].querySelector('.note-notice')).toBeNull();
    });

    it('has no such badge on a distilled note', async () => {
      await open(pageOf([chat()]));

      expect(articles()[0].querySelector('.without-ai')).toBeNull();
      expect(articles()[0].querySelector('.gist-source')).toBeNull();
    });

    it('shows the icon of the account in a large size before the title, the default of its kind when the account has none', async () => {
      await open(pageOf([chat({ messageRefId: 'r-1' }), note({ messageRefId: 'r-2' })]), [ACCOUNT, { ...SLACK_ACCOUNT, iconKey: 'network-community' }]);

      expect(articles()[0].querySelector('.note-head-main > .note-account-icon svg')?.getAttribute('data-icon')).toBe('network-community');
      expect(articles()[1].querySelector('.note-account-icon svg')?.getAttribute('data-icon')).toBe('mail-envelope');
      expect(articles()[0].querySelector('.note-account-icon svg')?.getAttribute('width')).toBe('32');
      expect(articles()[0].querySelector('.note-head-main > .note-account-icon + .note-head-text > h2.note-title')).not.toBeNull();
    });

    it('puts the open link as a primary button at the foot of the card, the topic as the title of the header and the "App" badge next to the sender', async () => {
      await open(pageOf([chat({ senderIsBot: true, senderName: 'Jira', ...exact(SLACK_LINK) })]));

      expect(articles()[0].querySelector('header.note-head a.open-original-link')).toBeNull();
      expect(articles()[0].querySelector('.note-foot a.btn-primary.open-original-link')).not.toBeNull();
      expect(articles()[0].lastElementChild?.classList.contains('note-foot')).toBe(true);
      expect(text(articles()[0].querySelector('header.note-head h2.note-title'))).toBe(chat().topic);
      expect(articles()[0].querySelector('.meta .app-badge')).not.toBeNull();
      expect(articles()[0].querySelector('header.note-head .app-badge')).toBeNull();
    });

    it('marks a note from an app or a bot with "App", with a warning about its name as the tooltip', async () => {
      await open(pageOf([chat({ senderIsBot: true, senderName: 'Jira' })]));

      const badge = articles()[0].querySelector('.app-badge') as HTMLElement;
      expect(text(badge)).toBe('App');
      expect(badge.getAttribute('title')).toBe('Sent by an app or a bot. The app chooses its name itself; the name does not prove who is behind it.');
      expect(text(articles()[0])).toContain('From Jira');
    });

    it('says "From an app" when an app gave no name', async () => {
      await open(pageOf([chat({ senderIsBot: true, senderName: '' })]));

      expect(text(articles()[0])).toContain('From an app');
      expect(text(articles()[0])).not.toContain('From someone');
    });

    it('shows no "App" badge when the API does not send the field, as an older API does', async () => {
      const { senderIsBot: _ignored, ...withoutField } = chat({ senderName: '' });
      await open(pageOf([withoutField as NoteListItem]));

      expect(articles()[0].querySelector('.app-badge')).toBeNull();
      expect(text(articles()[0])).toContain('From someone');
    });

    it('says it in German', async () => {
      storedLanguage = 'de';
      await open(pageOf([chat({ senderIsBot: true, senderName: '' })]));

      expect(text(articles()[0].querySelector('.app-badge'))).toBe('App');
      expect(text(articles()[0])).toContain('Von einer App');
    });

    it('translates the label value of a message without text, but only for a note without AI', async () => {
      await open(
        pageOf([
          chat({ messageRefId: 'r-1', withoutAi: true, gistKind: 'ContentLabel', gist: 'preview.photo' }),
          chat({ messageRefId: 'r-2', withoutAi: false, gist: 'preview.photo' }),
        ]),
      );

      expect(text(articles()[0].querySelector('.gist'))).toBe('A photo');
      expect(articles()[0].querySelector('.gist-source')).toBeNull();
      expect(text(articles()[1].querySelector('.gist'))).toBe('preview.photo');
    });

    it.each(['preview.unknown', 'notes.title', 'constructor', ''])('shows the label "other" for the unknown label value %j, never the raw value', async (gist) => {
      await open(pageOf([chat({ withoutAi: true, gistKind: 'ContentLabel', gist })]));

      const article = articles()[0];
      expect(text(article.querySelector('.gist'))).toBe('A message without text');
      expect(article.querySelector('.gist-source')).toBeNull();
    });

    it('shows the start of the message as a quotation of the other person, with a label and set apart', async () => {
      await open(pageOf([chat({ withoutAi: true, gistKind: 'Preview', gist: 'Kannst du mir die Offerte schicken?' })]));

      const article = articles()[0];
      expect(text(article.querySelector('.gist-source'))).toBe('Start of the message');
      expect(article.querySelector('.gist')?.textContent).toBe('“Kannst du mir die Offerte schicken?”');
      expect(article.querySelector('.gist')?.classList.contains('gist-verbatim')).toBe(true);
      expect(text(article.querySelector('.without-ai'))).toBe('without AI');
    });

    it.each([
      ['de', 'Anfang der Nachricht', '«Hallo du»'],
      ['en', 'Start of the message', '“Hallo du”'],
      ['fr', 'Début du message', '« Hallo du »'],
      ['it', 'Inizio del messaggio', '«Hallo du»'],
    ])('quotes the start of the message in %s with the quotation marks of the language', async (language, label, quoted) => {
      storedLanguage = language;
      await open(pageOf([chat({ withoutAi: true, gistKind: 'Preview', gist: 'Hallo du' })]));

      const article = articles()[0];
      expect(article.querySelector('.gist-source')?.textContent).toBe(label);
      expect(article.querySelector('.gist')?.textContent).toBe(quoted);
    });

    it('shows a preview that looks like a UI key, a placeholder or markup as text', async () => {
      await open(
        pageOf([
          chat({ messageRefId: 'r-1', withoutAi: true, gistKind: 'Preview', gist: 'notes.title' }),
          chat({ messageRefId: 'r-2', withoutAi: true, gistKind: 'Preview', gist: 'Hallo <b>du</b> {{text}}' }),
        ]),
      );

      expect(text(articles()[0].querySelector('.gist'))).toBe('“notes.title”');
      expect(text(articles()[1].querySelector('.gist'))).toBe('“Hallo <b>du</b> {{text}}”');
      expect(articles()[1].querySelector('.gist b')).toBeNull();
    });

    it("shows Distill's own sentence as its notice, with a label and without quotation marks", async () => {
      await open(pageOf([chat({ withoutAi: true, gistKind: 'Template', gist: 'Anna hat dir direkt geschrieben.' })]));

      const article = articles()[0];
      expect(text(article.querySelector('.gist-source'))).toBe('Notice from Distill');
      expect(article.querySelector('.gist')?.textContent).toBe('Anna hat dir direkt geschrieben.');
      expect(article.querySelector('.gist')?.classList.contains('gist-verbatim')).toBe(false);
      expect(text(article.querySelector('.without-ai'))).toBe('without AI');
    });

    it.each(['Excerpt', 'constructor', '__proto__', 'toString'])('shows the gist of the unknown kind %s like a summary, without a label', async (gistKind) => {
      await open(pageOf([chat({ gistKind: gistKind as NoteListItem['gistKind'], gist: 'Anna fragt nach der Offerte.' })]));

      const article = articles()[0];
      expect(article.querySelector('.gist')?.textContent).toBe('Anna fragt nach der Offerte.');
      expect(article.querySelector('.gist-source')).toBeNull();
      expect(article.querySelector('.gist')?.classList.contains('gist-verbatim')).toBe(false);
    });

    it('says in German what the text of a note without AI is', async () => {
      storedLanguage = 'de';
      await open(
        pageOf([
          chat({ messageRefId: 'r-1', withoutAi: true, gistKind: 'Preview', gist: 'Hallo' }),
          chat({ messageRefId: 'r-2', withoutAi: true, gistKind: 'Template', gist: 'Anna hat dir direkt geschrieben.' }),
        ]),
      );

      expect(text(articles()[0].querySelector('.gist-source'))).toBe('Anfang der Nachricht');
      expect(text(articles()[1].querySelector('.gist-source'))).toBe('Hinweis von Distill');
    });

    it('offers "Open in Slack" for a Slack address, in a new tab without opener and referrer', async () => {
      await open(pageOf([chat({ ...exact(SLACK_LINK) })]));

      const link = articles()[0].querySelector('a.open-original-link') as HTMLAnchorElement;
      expect(link.getAttribute('href')).toBe(SLACK_LINK);
      expect(link.getAttribute('target')).toBe('_blank');
      expect(link.getAttribute('rel')).toBe('noopener noreferrer');
      expect(text(link)).toBe('');
      expect(link.getAttribute('title')).toBe('Open in Slack');
      expect(link.querySelector('app-icon-open-external svg')).not.toBeNull();
      expect(link.getAttribute('aria-label')).toBe('Open "Offerte bis Dezember" in Slack (new tab)');
    });

    it.each(['https://Team.SLACK.com/archives/D1/p1', 'https://team.slack.com\\archives\\D1\\p1'])(
      'binds the address exactly as the check returns it, not the raw field, for %s',
      async (openUrl) => {
        await open(pageOf([chat({ ...exact(openUrl) })]));

        const href = articles()[0].querySelector('a.open-original-link')?.getAttribute('href');
        expect(href).toBe(safeSlackOpenUrl(openUrl));
        expect(href).toBe('https://team.slack.com/archives/D1/p1');
      },
    );

    it.each(['javascript:alert(1)', 'http://team.slack.com/archives/D1/p1', 'https://slack.com.evil.example/x', 'https://evil.example/x', 'https://slack.com/x'])(
      'offers no link for the address %s',
      async (openUrl) => {
        await open(pageOf([chat({ ...exact(openUrl) })]));

        expect(articles()[0].querySelector('a')).toBeNull();
      },
    );

    it('offers no link for a note without an address, and none for a mail', async () => {
      await open(pageOf([chat({ messageRefId: 'r-1', openUrl: null }), note({ messageRefId: 'r-2' })]));

      expect(host.querySelector('.note-list a')).toBeNull();
    });

    it.each<[NoteListItem['platform'], string]>([
      ['Mail', SLACK_LINK],
      ['Mail', 'https://t.me/c/1234567890/88'],
      ['LinkedIn', SLACK_LINK],
      ['Reddit', 'https://t.me/c/1234567890/88'],
    ])('offers no link on a %s note even when it carries the valid chat address %s', async (platform, openUrl) => {
      await open(pageOf([note({ platform, ...exact(openUrl) })]));

      expect(host.querySelector('.note-list a')).toBeNull();
    });

    it('offers the open command of a mail note by what the API says: Gmail search, mailbox page, Outlook on request; nothing for an unknown host or without a kind', async () => {
      await open(
        pageOf([
          note({ messageRefId: 'r-1', openUrl: 'https://mail.google.com/mail/u/?authuser=me%40gmail.com#search/in%3Aanywhere%20rfc822msgid%3Aa%40b.example', openLinkKind: 'Search', openVia: 'Direct' }),
          note({ messageRefId: 'r-2', openUrl: 'https://www.gmx.net/mail/', openLinkKind: 'Mailbox', openVia: 'Direct' }),
          note({ messageRefId: 'r-3', openLinkKind: 'Exact', openVia: 'OnRequest' }),
          note({ messageRefId: 'r-4', openUrl: 'https://webmail.evil.example/', openLinkKind: 'Mailbox', openVia: 'Direct' }),
          note({ messageRefId: 'r-5', openUrl: 'https://www.gmx.net/mail/' }),
        ]),
      );

      const foot = (index: number): Element | null => articles()[index].querySelector('.note-foot');
      expect(foot(0)?.querySelector('a.open-original-link')?.getAttribute('title')).toBe('Search in Gmail (Gmail shows the mail as a search result)');
      expect(foot(1)?.querySelector('a.open-original-link')?.getAttribute('title')).toBe('Open the mailbox (only its start page, not the mail)');
      expect(foot(2)?.querySelector('button.open-original-link')?.getAttribute('title')).toBe('Open the original (Outlook then marks the mail as read)');
      expect(foot(3)).toBeNull();
      expect(foot(4)).toBeNull();
    });

    it('offers the service of a verified service mail even without a mail link, and nothing for a forged one', async () => {
      const github = { serviceKey: 'github', serviceName: 'GitHub', serviceEntryUrl: 'https://github.com/notifications' };
      await open(
        pageOf([
          note({ messageRefId: 'r-1', ...github, serviceAuthenticity: 'Verified' }),
          note({ messageRefId: 'r-2', ...github, serviceAuthenticity: 'Failed' }),
        ]),
      );

      const link = articles()[0].querySelector('.note-foot a.btn-primary.open-original-link');
      expect(link?.getAttribute('href')).toBe('https://github.com/notifications');
      expect(link?.getAttribute('data-distill-vault-service')).toBe('github');
      expect(articles()[0].querySelector('.open-mail-link')).toBeNull();
      expect(articles()[1].querySelector('.note-foot')).toBeNull();
    });

    describe('a Mastodon note', () => {
      const MASTODON_ACCOUNT: SourceAccountSummary = { ...ACCOUNT, id: 'm-1', displayName: 'Anna', host: 'mastodon.example', kind: 'Mastodon', authKind: 'MastodonToken' };
      const post = (overrides: Partial<NoteListItem> = {}): NoteListItem =>
        note({
          platform: 'Mastodon',
          chatContext: 'Mention',
          sourceAccountId: 'm-1',
          sourceAccountName: 'Anna',
          ...exact('https://mastodon.example/web/statuses/112233'),
          ...overrides,
        });

      it('offers the open command on the instance of its account, named for Mastodon, never promising the post', async () => {
        await open(pageOf([post()]), [ACCOUNT, MASTODON_ACCOUNT]);

        const link = articles()[0].querySelector('.note-foot a.open-original-link') as HTMLAnchorElement;
        expect(link.getAttribute('href')).toBe('https://mastodon.example/web/statuses/112233');
        expect(link.getAttribute('title')).toBe('Open on your Mastodon instance (may not open the post itself)');
        expect(link.getAttribute('rel')).toBe('noopener noreferrer');
      });

      it.each([
        ['the account is not in the list', [ACCOUNT]],
        ['the account is on another instance', [ACCOUNT, { ...MASTODON_ACCOUNT, host: 'other.example' }]],
      ])('offers nothing while %s', async (_name, accounts) => {
        await open(pageOf([post()]), accounts);

        expect(articles()[0].querySelector('.note-foot')).toBeNull();
      });

      it('shows the note as a chat note with its kind of address and shows the Mastodon read reason, never the address of the sender', async () => {
        await open(pageOf([post({ senderName: 'Bea', senderAddress: 'bea@social.example', subject: 'mastodon.example' })]), [ACCOUNT, MASTODON_ACCOUNT]);

        expect(text(articles()[0])).toContain('Mention');
        expect(text(articles()[0])).not.toContain('bea@social.example');
      });
    });

    it('keeps the mail note exactly as it was: sender with address, subject', async () => {
      await open(pageOf([note()]));

      const article = articles()[0];
      expect(text(article)).toContain('From Anna Muster');
      expect(text(article)).toContain('anna@example.org');
      expect(text(article)).toContain('Subject: Offerte Dachsanierung');
      expect(article.querySelector('.without-ai')).toBeNull();
    });

    it('speaks German on a chat note', async () => {
      storedLanguage = 'de';
      await open(pageOf([chat({ withoutAi: true, gistKind: 'ContentLabel', senderName: '', subject: '', gist: 'preview.voice', ...exact(SLACK_LINK) })]));

      const article = articles()[0];
      expect(text(article)).toContain('Von jemandem');
      expect(text(article)).toContain('Direktnachricht: ein Gespräch');
      expect(text(article.querySelector('.without-ai'))).toBe('ohne KI');
      expect(text(article.querySelector('.gist'))).toBe('Eine Sprachnachricht');
      expect(article.querySelector('a.open-original-link')?.getAttribute('title')).toBe('In Slack öffnen');
    });

    const telegramChat = (overrides: Partial<NoteListItem> = {}): NoteListItem =>
      chat({ platform: 'Telegram', sourceAccountId: 't-1', sourceAccountName: 'Mein Telegram', senderAddress: 'u123456789', ...overrides });

    it('shows a Telegram reply with its context and never the Telegram user id', async () => {
      await open(pageOf([telegramChat({ chatContext: 'Reply', subject: 'Team Chat' })]));

      const article = text(articles()[0]);
      expect(article).toContain('Reply: Team Chat');
      expect(article).not.toContain('u123456789');
    });

    it('offers "Open in Telegram" for a Telegram supergroup message, labelled for Telegram', async () => {
      await open(pageOf([telegramChat({ chatContext: 'Mention', subject: 'Team Chat', ...exact('https://t.me/c/1234567890/88') })]));

      const link = articles()[0].querySelector('.note-foot a.open-original-link') as HTMLAnchorElement;
      expect(link.getAttribute('title')).toBe('Open in Telegram');
      expect(link.getAttribute('href')).toBe('https://t.me/c/1234567890/88');
      expect(link.getAttribute('target')).toBe('_blank');
      expect(link.getAttribute('rel')).toBe('noopener noreferrer');
      expect(link.getAttribute('aria-label')).toBe('Open "Offerte bis Dezember" in Telegram (new tab)');
    });

    it.each([
      'https://t.me/annamuster',
      'https://t.me/c/1234567890/88?single',
      'https://t.me/c/1234567890/88/',
      'https://t.me/c/1234567890/88#top',
      'https://t.me:8443/c/1234567890/88',
      'https://anna:secret@t.me/c/1234567890/88',
      'http://t.me/c/1234567890/88',
      'https://t.me.evil.example/c/1234567890/88',
      'https://evil-t.me/c/1234567890/88',
      'https://team.slack.com/archives/D1/p1',
      'tg://user?id=1',
      'javascript:alert(1)',
    ])('offers no link on a Telegram note for the address %s', async (openUrl) => {
      await open(pageOf([telegramChat({ ...exact(openUrl) })]));

      expect(articles()[0].querySelector('a.open-original-link')).toBeNull();
    });

    it('never takes a Telegram address for a Slack note, and keeps the Slack link and label of a Slack note', async () => {
      await open(pageOf([chat({ messageRefId: 'r-1', ...exact('https://t.me/c/1234567890/88') }), chat({ messageRefId: 'r-2', ...exact(SLACK_LINK) })]));

      expect(articles()[0].querySelector('a.open-original-link')).toBeNull();
      const slack = articles()[1].querySelector('a.open-original-link') as HTMLAnchorElement;
      expect(slack.getAttribute('href')).toBe(SLACK_LINK);
      expect(slack.getAttribute('aria-label')).toBe('Open "Offerte bis Dezember" in Slack (new tab)');
    });
  });

  describe('filters and order', () => {
    const summary = (): string => text(host.querySelector('.test-header .filter-menu-summary'));
    const resetInMenu = (): HTMLButtonElement => host.querySelector('.test-header .reset-filters') as HTMLButtonElement;

    it('shows its filter menu in the top bar while it is open, and removes it when it ends', async () => {
      await open(pageOf([note()]));

      expect(host.querySelector('.test-header app-notes-filter-menu')).not.toBeNull();
      expect(host.querySelector('.notes-page form')).toBeNull();

      fixture.componentInstance.open.set(false);
      await settle();

      expect(TestBed.inject(HeaderSlotService).template()).toBeNull();
      expect(host.querySelector('app-notes-filter-menu')).toBeNull();
    });

    it('labels every control and the filter form, and names the menu button for screen readers', async () => {
      await open(pageOf([note()]));

      const form = host.querySelector('.test-header form') as HTMLFormElement;
      expect(form.getAttribute('aria-label')).toBe('Filter notes');
      expect(text(host.querySelector('#notes-filter-menu .visually-hidden'))).toBe('Filter notes:');
      expect(['importance', 'kind', 'mailbox', 'deadline', 'sort'].map((name) => text(host.querySelector(`label[for="notes-filter-${name}"]`)))).toEqual([
        'Importance',
        'Kind',
        'Account',
        'Deadline',
        'Order',
      ]);
    });

    it('offers importance from 1 to 5 and every mailbox', async () => {
      await open(pageOf([note()]), [ACCOUNT, { ...ACCOUNT, id: 'a-2', displayName: 'Arbeit' }]);

      const options = (id: string): string[] => Array.from(host.querySelectorAll(`#${id} option`)).map((option) => text(option));
      expect(options('notes-filter-importance')).toEqual(['all', '1 or more', '2 or more', '3 or more', '4 or more', '5 or more']);
      expect(options('notes-filter-mailbox')).toEqual(['all', 'Privat', 'Arbeit']);
      expect(options('notes-filter-kind')).toEqual(['all', 'Request', 'Reply', 'Notification']);
      expect(options('notes-filter-deadline')).toEqual(['all', 'with deadline', 'without deadline']);
      expect(options('notes-filter-sort')).toEqual(['most important first', 'newest first']);
    });

    it('says "All notes" in the menu while nothing is chosen', async () => {
      await open(pageOf([note()]));

      expect(summary()).toBe('All notes');
      expect(resetInMenu().disabled).toBe(true);
    });

    it('asks for the kind "Request" on page 1 when the kind is chosen, and writes it into the address', async () => {
      await open(pageOf([note()]));

      await choose('notes-filter-kind', 'Request');

      expect(TestBed.inject(Router).url).toBe('/?kind=Request');
      const request = notesRequest();
      expect(request.request.params.get('kind')).toBe('Request');
      expect(request.request.params.get('page')).toBe('1');
      request.flush(pageOf([note()]));
      await settle();
      expect(summary()).toBe('Request');
    });

    it('asks for the chosen mailbox and names it in the menu', async () => {
      await open(pageOf([note()]));

      await choose('notes-filter-mailbox', 'a-1');

      const request = notesRequest();
      expect(request.request.params.get('accountId')).toBe('a-1');
      request.flush(pageOf([note()]));
      await settle();
      expect(summary()).toBe('Privat');
    });

    it('asks for the importance, the deadline and the order that were chosen, and names the first two and the count of the rest', async () => {
      await open(pageOf([note()]));

      await choose('notes-filter-importance', '3');
      notesRequest().flush(pageOf([note()]));
      await settle();
      await choose('notes-filter-deadline', 'yes');
      notesRequest().flush(pageOf([note()]));
      await settle();
      await choose('notes-filter-sort', 'Received');

      const request = notesRequest();
      expect(request.request.params.get('minImportance')).toBe('3');
      expect(request.request.params.get('hasDeadline')).toBe('true');
      expect(request.request.params.get('sort')).toBe('Received');
      request.flush(pageOf([note()]));
      await settle();
      expect(summary()).toBe('Importance 3 or more · with deadline +1');
    });

    it('asks for notes without a deadline with hasDeadline=false', async () => {
      await open(pageOf([note()]));

      await choose('notes-filter-deadline', 'no');

      const request = notesRequest();
      expect(request.request.params.get('hasDeadline')).toBe('false');
      request.flush(pageOf([]));
    });

    it('offers "reset filters" in the menu as soon as a filter is chosen, and resets them there but keeps the order', async () => {
      await open(pageOf([note()]));
      await choose('notes-filter-sort', 'Received');
      notesRequest().flush(pageOf([note()]));
      await settle();
      expect(resetInMenu().disabled).toBe(true);

      await choose('notes-filter-importance', '3');
      notesRequest().flush(pageOf([note()]));
      await settle();
      expect(text(resetInMenu())).toBe('Reset filters');
      expect(resetInMenu().disabled).toBe(false);
      resetInMenu().click();
      await settle();

      expect(TestBed.inject(Router).url).toBe('/?sort=Received');
      const request = notesRequest();
      expect(request.request.params.has('minImportance')).toBe(false);
      expect(request.request.params.get('sort')).toBe('Received');
      request.flush(pageOf([note()]));
      await settle();
      expect(resetInMenu().disabled).toBe(true);
    });

    it('drops a filter again when "all" is chosen, and leaves the default order out of the address', async () => {
      await open(pageOf([note()]));
      await choose('notes-filter-kind', 'Reply');
      notesRequest().flush(pageOf([note()]));
      await settle();

      await choose('notes-filter-kind', '');

      expect(TestBed.inject(Router).url).toBe('/');
      const request = notesRequest();
      expect(request.request.params.has('kind')).toBe(false);
      request.flush(pageOf([note()]));
    });
  });

  describe('empty states', () => {
    it('says there are no notes yet when nothing is filtered', async () => {
      await open(pageOf([]));
      await answerReadiness(true);

      expect(text(host.querySelector('.empty'))).toBe('No notes yet. As soon as a pass has read new mails or chat messages, they appear here.');
      expect(host.querySelector('.empty button')).toBeNull();
    });

    it('says in one line with a link when no notes can be written, because the default model cannot work', async () => {
      await open(pageOf([]));
      await answerReadiness(false);

      const hint = host.querySelector('.note-writing-hint') as HTMLElement;
      expect(text(hint)).toContain('Distill cannot write any notes at the moment');
      expect(hint.querySelector('a')?.getAttribute('href')).toBe('/settings');
    });

    it('does not show the hint when the default model can work or the AI settings could not be read', async () => {
      await open(pageOf([]));
      http.expectOne('/api/llm/models').flush([modelOf({ isDefault: true })]);
      http.expectOne('/api/llm/providers').flush(null, { status: 500, statusText: 'Server Error' });
      await settle();

      expect(host.querySelector('.note-writing-hint')).toBeNull();
    });

    it('does not read the AI settings while there are notes', async () => {
      await open(pageOf([note()]));

      http.expectNone('/api/llm/providers');
      expect(host.querySelector('.note-writing-hint')).toBeNull();
    });

    it('says that no note matches the filters, and resets them with one action', async () => {
      await open(pageOf([note()]));
      await choose('notes-filter-kind', 'Reply');
      notesRequest().flush(pageOf([]));
      await settle();

      expect(text(host.querySelector('.empty'))).toContain('No note matches this selection.');
      const reset = host.querySelector('.empty button') as HTMLButtonElement;
      expect(text(reset)).toBe('Reset filters');
      reset.click();
      await settle();

      const request = notesRequest();
      expect(request.request.params.has('kind')).toBe(false);
      expect(request.request.params.get('page')).toBe('1');
      request.flush(pageOf([note()]));
      await settle();
      expect((host.querySelector('#notes-filter-kind') as HTMLSelectElement).value).toBe('');
      expect(host.querySelector('.empty')).toBeNull();
    });

    it('speaks German without formal address', async () => {
      storedLanguage = 'de';
      await open(pageOf([]));
      await answerReadiness(true);

      expect(text(host.querySelector('.empty'))).toBe('Noch keine Notizen. Sobald ein Abruf neue Mails oder Chat-Nachrichten gelesen hat, stehen sie hier.');
    });
  });

  describe('loading and failure', () => {
    it('says that it loads, in a polite status region', async () => {
      await create();

      const status = host.querySelector('[role="status"]') as HTMLElement;
      expect(status.getAttribute('aria-live')).toBe('polite');
      expect(text(status)).toBe('Loading …');
      http.expectOne('/api/source-accounts').flush([]);
      notesRequest().flush(pageOf([]));
      answerCounts();
      await settle();
      await answerReadiness(true);
      expect(text(host.querySelector('[role="status"]'))).toBe('');
    });

    it('shows the generic error in an alert and repeats the request with the reload button', async () => {
      await create();
      http.expectOne('/api/source-accounts').flush([]);
      notesRequest().flush(null, { status: 500, statusText: 'Server Error' });
      await settle();

      const alert = host.querySelector('[role="alert"]') as HTMLElement;
      expect(text(alert)).toContain(translate.instant('errors.generic'));
      expect(host.querySelector('.empty')).toBeNull();
      (alert.querySelector('button') as HTMLButtonElement).click();
      await settle();

      notesRequest().flush(pageOf([note()]));
      await settle();
      expect(host.querySelector('[role="alert"]')).toBeNull();
      expect(articles().length).toBe(1);
    });

    it('says that the API is not reachable when there was no answer', async () => {
      await create();
      http.expectOne('/api/source-accounts').flush([]);
      notesRequest().error(new ProgressEvent('error'));
      await settle();

      expect(text(host.querySelector('[role="alert"]'))).toContain(translate.instant('errors.unreachable'));
    });

    it('does not show the old notes next to an error for another filter', async () => {
      await open(pageOf([note()]));
      await choose('notes-filter-kind', 'Reply');

      notesRequest().flush(null, { status: 500, statusText: 'Server Error' });
      await settle();

      expect(articles().length).toBe(0);
      expect(host.querySelector('[role="alert"]')).not.toBeNull();
    });
  });

  describe('paging', () => {
    it('shows no pagination for one page of notes', async () => {
      await open(pageOf([note()], 50));

      expect(host.querySelector('app-simple-pagination')).toBeNull();
    });

    it('shows the pagination for more than 50 notes and asks for page 2', async () => {
      await open(pageOf([note()], 120));

      expect(host.querySelector('app-simple-pagination')).not.toBeNull();
      const links = Array.from(host.querySelectorAll('ngb-pagination a.page-link'));
      (links.find((link) => text(link) === '2') as HTMLElement).click();
      await settle();

      const request = notesRequest();
      expect(request.request.params.get('page')).toBe('2');
      request.flush(pageOf([note({ messageRefId: 'ref-2' })], 120, 2));
    });

    it('brings the top of the page into view on a page change, so the new page is read from its first note', async () => {
      const scrolled: Element[] = [];
      Element.prototype.scrollIntoView = function (this: Element) {
        scrolled.push(this);
      };
      try {
        await open(pageOf([note()], 120));

        const links = Array.from(host.querySelectorAll('ngb-pagination a.page-link'));
        (links.find((link) => text(link) === '2') as HTMLElement).click();
        await settle();
        notesRequest().flush(pageOf([note({ messageRefId: 'ref-2' })], 120, 2));
        await settle();

        expect(scrolled).toEqual([host.querySelector('.notes-page')]);
        expect(scrolled[0].firstElementChild?.classList.contains('notes-sticky')).toBe(true);
      } finally {
        delete (Element.prototype as Partial<Element>).scrollIntoView;
      }
    });
  });
});

describe('NotesComponent with the search term of the address', () => {
  let fixture: ComponentFixture<PageWithHeaderComponent>;
  let host: HTMLElement;
  let http: HttpTestingController;
  let router: Router;

  const settle = async (): Promise<void> => {
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.detectChanges();
  };

  const notesRequests = (): TestRequest[] => http.match((candidate) => candidate.url === '/api/notes');
  const notesRequest = (): TestRequest => {
    const requests = notesRequests();
    expect(requests.length).toBe(1);
    return requests[0];
  };
  const text = (element: Element | null): string => (element?.textContent ?? '').replace(/\s+/g, ' ').trim();

  const open = async (url: string): Promise<TestRequest> => {
    TestBed.configureTestingModule({
      imports: [PageWithHeaderComponent],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([]),
        { provide: CLOCK, useValue: () => TODAY_LOCAL_MS },
        { provide: PreferenceStorageService, useValue: { read: () => null, write: vi.fn() } },
        importProvidersFrom(TranslateModule.forRoot({ loader: { provide: TranslateLoader, useClass: BundledTranslateLoader } })),
      ],
    });
    TestBed.inject(TranslateService).use('en');
    http = TestBed.inject(HttpTestingController);
    router = TestBed.inject(Router);
    await router.navigateByUrl(url);
    fixture = TestBed.createComponent(PageWithHeaderComponent);
    host = fixture.nativeElement as HTMLElement;
    await settle();
    http.expectOne('/api/source-accounts').flush([ACCOUNT]);
    return notesRequest();
  };

  const navigate = async (url: string): Promise<void> => {
    await router.navigateByUrl(url);
    await settle();
  };

  afterEach(() => {
    http
      .match((candidate) => candidate.url === '/api/notes/counts')
      .filter((request) => !request.cancelled)
      .forEach((request) => request.flush({ open: 1, steppedBack: 0, done: 0, listedAtUtc: '2026-11-28T09:00:00.000Z', openDigest: 'd41d8cd98f00b204e9800998ecf8427e', steppedBackDigest: 'd41d8cd98f00b204e9800998ecf8427e' }));
    http.verify();
    vi.restoreAllMocks();
    document.documentElement.removeAttribute('lang');
  });

  it('asks once on open, with the term of the address', async () => {
    const request = await open('/?q=anna');

    expect(request.request.params.get('search')).toBe('anna');
    request.flush(pageOf([note()]));
  });

  it('asks with the first five words only when the address holds six, and shows no error', async () => {
    const request = await open('/?q=one%20two%20three%20four%20five%20six');

    expect(request.request.params.get('search')).toBe('one two three four five');
    request.flush(pageOf([note()]));
    await settle();

    expect(host.querySelector('[role="alert"]')).toBeNull();
  });

  const reopenAt = async (url: string): Promise<TestRequest> => {
    fixture.destroy();
    await router.navigateByUrl(url);
    fixture = TestBed.createComponent(PageWithHeaderComponent);
    host = fixture.nativeElement as HTMLElement;
    await settle();
    http.expectOne('/api/source-accounts').flush([ACCOUNT]);
    return notesRequest();
  };

  it('keeps filter, tab and order when the owner comes back from another page, asking only once', async () => {
    (await open('/?kind=Reply&state=Done&sort=Received')).flush(pageOf([note()]));
    await settle();

    const request = await reopenAt('/');

    expect(router.url).toBe('/?kind=Reply&state=Done&sort=Received');
    expect(request.request.params.get('kind')).toBe('Reply');
    expect(request.request.params.get('sort')).toBe('Received');
    request.flush(pageOf([note()]));
  });

  it('lets an address that names a filter win over the remembered one, and keeps the search term of the address', async () => {
    (await open('/?kind=Reply')).flush(pageOf([note()]));
    await settle();

    const named = await reopenAt('/?deadline=yes');
    expect(router.url).toBe('/?deadline=yes');
    expect(named.request.params.has('kind')).toBe(false);
    named.flush(pageOf([note()]));
    await settle();

    const searched = await reopenAt('/?q=anna');
    expect(router.url).toBe('/?q=anna&deadline=yes');
    expect(searched.request.params.get('search')).toBe('anna');
    searched.flush(pageOf([note()]));
  });

  it('remembers nothing after the filters were reset to the defaults', async () => {
    (await open('/?kind=Reply')).flush(pageOf([note()]));
    await settle();
    await navigate('/');
    notesRequest().flush(pageOf([note()]));
    await settle();

    const request = await reopenAt('/');

    expect(router.url).toBe('/');
    expect(request.request.params.has('kind')).toBe(false);
    request.flush(pageOf([note()]));
  });

  it('asks without search when the address has no term', async () => {
    const request = await open('/');

    expect(request.request.params.has('search')).toBe(false);
    request.flush(pageOf([note()]));
  });

  it('asks again on page 1 with the new term when the header search changes it, and keeps the chosen filters', async () => {
    (await open('/')).flush(pageOf([note()], 120));
    await settle();
    (host.querySelector('#notes-filter-kind') as HTMLSelectElement).value = 'Reply';
    host.querySelector('#notes-filter-kind')?.dispatchEvent(new Event('change'));
    await settle();
    notesRequest().flush(pageOf([note()], 120));
    await settle();

    await router.navigate([], { queryParams: { q: 'offer' }, queryParamsHandling: 'merge' });
    await settle();

    expect(router.url).toBe('/?kind=Reply&q=offer');
    const request = notesRequest();
    expect(request.request.params.get('search')).toBe('offer');
    expect(request.request.params.get('kind')).toBe('Reply');
    expect(request.request.params.get('page')).toBe('1');
    request.flush(pageOf([]));
  });

  it('opens with the filters and the order of the address, and shows them in the menu', async () => {
    const request = await open('/?importance=4&kind=Reply&account=a-1&deadline=no&sort=Received&q=anna');

    expect(request.request.params.get('minImportance')).toBe('4');
    expect(request.request.params.get('kind')).toBe('Reply');
    expect(request.request.params.get('accountId')).toBe('a-1');
    expect(request.request.params.get('hasDeadline')).toBe('false');
    expect(request.request.params.get('sort')).toBe('Received');
    expect(request.request.params.get('search')).toBe('anna');
    request.flush(pageOf([note()]));
    await settle();

    expect((host.querySelector('#notes-filter-kind') as HTMLSelectElement).value).toBe('Reply');
    expect((host.querySelector('#notes-filter-mailbox') as HTMLSelectElement).value).toBe('a-1');
    expect(text(host.querySelector('.filter-menu-summary'))).toBe('Importance 4 or more · Reply +3');
  });

  it('ignores a value in the address it does not know', async () => {
    const request = await open('/?importance=9&kind=Invitation&sort=Oldest');

    expect(request.request.params.has('minImportance')).toBe(false);
    expect(request.request.params.has('kind')).toBe(false);
    expect(request.request.params.get('sort')).toBe('Importance');
    request.flush(pageOf([note()]));
  });

  it('keeps the search term when a filter changes', async () => {
    (await open('/?q=anna')).flush(pageOf([note()]));
    await settle();

    (host.querySelector('#notes-filter-deadline') as HTMLSelectElement).value = 'yes';
    host.querySelector('#notes-filter-deadline')?.dispatchEvent(new Event('change'));
    await settle();

    expect(router.url).toBe('/?q=anna&deadline=yes');
    const request = notesRequest();
    expect(request.request.params.get('search')).toBe('anna');
    expect(request.request.params.get('hasDeadline')).toBe('true');
    request.flush(pageOf([note()]));
  });

  it('says that no note matches, offers the reset as soon as a term is set, and the reset removes the term from the address', async () => {
    (await open('/?q=nothing')).flush(pageOf([]));
    await settle();

    expect(text(host.querySelector('.empty'))).toContain('No note matches this selection.');
    const reset = (): HTMLButtonElement => host.querySelector('.test-header .reset-filters') as HTMLButtonElement;
    expect(reset().disabled).toBe(false);

    reset().click();
    await settle();

    expect(router.url).toBe('/');
    const request = notesRequest();
    expect(request.request.params.has('search')).toBe(false);
    request.flush(pageOf([note()]));
    await settle();
    expect(reset().disabled).toBe(true);
  });

  it('shows the newest answer when an older search answers late', async () => {
    (await open('/')).flush(pageOf([note()]));
    await navigate('/?q=ann');
    const older = notesRequest();
    await navigate('/?q=anna');
    const newer = notesRequest();

    newer.flush(pageOf([note({ topic: 'neu' })]));
    await settle();

    expect(older.cancelled).toBe(true);
    expect(text(host.querySelector('.note-title'))).toBe('neu');
  });
});