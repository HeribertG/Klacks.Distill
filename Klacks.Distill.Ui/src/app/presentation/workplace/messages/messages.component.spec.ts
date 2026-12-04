// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting, TestRequest } from '@angular/common/http/testing';
import { importProvidersFrom } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { TranslateLoader, TranslateModule, TranslateService } from '@ngx-translate/core';
import { LanguageService } from '../../../application/preferences/language.service';
import { StorageKeys } from '../../../domain/constants/storage-keys.constants';
import { SourceAccountSummary } from '../../../domain/models/mailboxes/source-account-summary.interface';
import { BulkMessageItem } from '../../../domain/models/messages/bulk-message-item.interface';
import { FailedMessageItem } from '../../../domain/models/messages/failed-message-item.interface';
import { PagedList } from '../../../domain/models/shared/paged-list.interface';
import { BundledTranslateLoader } from '../../../testing/bundled-translate-loader.testing';
import { PreferenceStorageService } from '../../../infrastructure/storage/preference-storage.service';
import { MessagesComponent } from './messages.component';

const bulk = (overrides: Partial<BulkMessageItem> = {}): BulkMessageItem => ({
  messageRefId: 'ref-1',
  sourceAccountId: 'a-1',
  sourceAccountName: 'Privat',
  platform: 'Mail',
  senderName: 'Shop Newsletter',
  senderAddress: 'news@shop.example',
  subject: 'Alles 20 Prozent günstiger',
  receivedUtc: '2026-11-26T08:30:00Z',
  preChecked: false,
  promoted: false,
  chatContext: null,
  ...overrides,
});

const failed = (overrides: Partial<FailedMessageItem> = {}): FailedMessageItem => ({
  messageRefId: 'ref-9',
  sourceAccountId: 'a-1',
  sourceAccountName: 'Arbeit',
  platform: 'Mail',
  senderName: 'Anna Muster',
  senderAddress: 'anna@example.org',
  subject: 'Offerte Dachsanierung',
  receivedUtc: '2026-11-25T10:15:00Z',
  attempts: 3,
  externalId: '1700000000:4711',
  failureReason: 'Other',
  chatContext: null,
  ...overrides,
});

const pageOf = <T>(items: readonly T[], totalCount = items.length, page = 1): PagedList<T> => ({
  items,
  totalCount,
  page,
  pageSize: 50,
});

describe('MessagesComponent', () => {
  let fixture: ComponentFixture<MessagesComponent>;
  let host: HTMLElement;
  let http: HttpTestingController;
  let translate: TranslateService;
  let storedLanguage = 'en';

  const create = async (accounts: readonly SourceAccountSummary[] = []): Promise<void> => {
    TestBed.configureTestingModule({
      imports: [MessagesComponent],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([]),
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
    fixture = TestBed.createComponent(MessagesComponent);
    fixture.detectChanges();
    http.expectOne('/api/source-accounts').flush(accounts);
    await fixture.whenStable();
    host = fixture.nativeElement as HTMLElement;
  };

  const settle = async (): Promise<void> => {
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.detectChanges();
    await fixture.whenStable();
  };

  const bulkRequest = (): TestRequest => {
    const requests = http.match((candidate) => candidate.url === '/api/messages/bulk');
    expect(requests.length).toBe(1);
    return requests[0];
  };
  const failedRequest = (): TestRequest => {
    const requests = http.match((candidate) => candidate.url === '/api/messages/failed');
    expect(requests.length).toBe(1);
    return requests[0];
  };

  const open = async (list: PagedList<BulkMessageItem>, accounts: readonly SourceAccountSummary[] = []): Promise<void> => {
    await create(accounts);
    bulkRequest().flush(list);
    await settle();
  };

  const text = (element: Element | null): string => (element?.textContent ?? '').replace(/\s+/g, ' ').trim();
  const rows = (): HTMLElement[] => Array.from(host.querySelectorAll('tbody tr'));
  const cells = (row: HTMLElement): string[] =>
    Array.from(row.querySelectorAll('td')).map((cell) => text(cell.querySelector('.subject-text') ?? cell));
  const headers = (): string[] => Array.from(host.querySelectorAll('thead th')).map((header) => text(header));
  const tabs = (): HTMLElement[] => Array.from(host.querySelectorAll('[role="tab"]'));
  const openFailedTab = async (list: PagedList<FailedMessageItem>): Promise<void> => {
    tabs()[1].click();
    await settle();
    failedRequest().flush(list);
    await settle();
  };
  const pageLink = (label: string): HTMLElement =>
    Array.from(host.querySelectorAll('ngb-pagination a.page-link')).find((link) => text(link) === label) as HTMLElement;

  afterEach(() => {
    http.verify();
    vi.restoreAllMocks();
    storedLanguage = 'en';
    document.documentElement.removeAttribute('lang');
  });

  describe('explanation', () => {
    it('says in plain words that Distill only reads the mailbox and what "stored" means', async () => {
      await open(pageOf([bulk()]));

      expect(text(host.querySelector('h1'))).toBe('Stored and given up');
      expect(text(host.querySelector('#messages-intro'))).toContain('only reads your mailboxes and chat accounts and never changes anything there');
      expect(text(host.querySelector('#messages-intro'))).toContain('and the mails and chat messages (Slack, Telegram, Mastodon, Hacker News, Discourse, Misskey) it gave up on');
      expect(text(host.querySelector('#messages-intro'))).toContain('nothing is deleted, moved or marked as read');
      expect(text(host.querySelector('.tab-intro'))).toContain('advertising, newsletters and other automatic mail');
      expect(text(host.querySelector('.tab-intro'))).toContain('without writing a note');
    });

    it('explains the three states as real text next to the table, not by colour', async () => {
      await open(pageOf([bulk()]));

      const legend = host.querySelector('.legend') as HTMLElement;
      const entries = Array.from(legend.querySelectorAll('dt')).map((term) => text(term));
      expect(entries).toEqual(['important, waiting', 'done', 'to be checked']);
      expect(text(legend)).toContain('will write a note about it at one of the next passes');
      expect(text(legend)).not.toContain('at the next pass');
      expect(text(legend)).toContain('without a note');
      expect(text(legend)).toContain('looks at the mail again');
    });

    it('explains "given up" on the second tab: no note possible, mail unchanged in the mailbox', async () => {
      await open(pageOf([bulk()]));

      await openFailedTab(pageOf([failed()]));

      expect(text(host.querySelector('#messages-failed-intro'))).toContain('tried several times');
      expect(text(host.querySelector('#messages-failed-intro'))).toContain('could not write a note');
      expect(text(host.querySelector('#messages-failed-intro'))).toContain('still in your mailbox, unchanged');
      expect(text(host.querySelector('#messages-failed-intro'))).toContain('read or unread');
    });
  });

  describe('stored bulk mail', () => {
    it('shows time, mailbox, sender with address, subject and state of every mail', async () => {
      await open(pageOf([bulk()]));

      expect(headers()).toEqual(['Received', 'Account', 'Sender', 'Subject', 'State']);
      const [received, mailbox, sender, subject, state] = cells(rows()[0]);
      expect(received).toMatch(/^Nov 26, 2026/);
      expect(mailbox).toBe('Privat');
      expect(sender).toContain('Shop Newsletter');
      expect(sender).toContain('news@shop.example');
      expect(subject).toBe('Alles 20 Prozent günstiger');
      expect(state).toBe('to be checked');
    });

    it.each([
      [{ preChecked: false, promoted: true }, 'important, waiting'],
      [{ preChecked: true, promoted: false }, 'done'],
      [{ preChecked: false, promoted: false }, 'to be checked'],
      [{ preChecked: true, promoted: true }, 'done'],
    ] as const)('names the state of %j as "%s"', async (flags, expected) => {
      await open(pageOf([bulk(flags)]));

      expect(text(rows()[0].querySelector('.state'))).toBe(expected);
    });

    it('shows the address when the sender has no name, and a word for an empty subject', async () => {
      await open(pageOf([bulk({ senderName: '', senderAddress: 'noreply@shop.example', subject: '' })]));

      const [, , sender, subject] = cells(rows()[0]);
      expect(sender).toBe('noreply@shop.example');
      expect(subject).toBe('(no subject)');
    });

    it('renders every text from the mail as plain text, never as HTML, a link or a mailto link', async () => {
      const hostile = '<img src="x" onerror="alert(1)"><a href="javascript:alert(1)">klick</a>';
      await open(
        pageOf([
          bulk({ senderName: hostile, senderAddress: 'mailto:evil@example.org', subject: hostile, sourceAccountName: hostile }),
        ]),
      );

      const row = rows()[0];
      expect(row.querySelector('img')).toBeNull();
      expect(row.querySelector('a')).toBeNull();
      expect(text(row)).toContain(hostile);
      expect(text(row)).toContain('mailto:evil@example.org');
      expect(host.querySelector('[href^="mailto:"]')).toBeNull();
    });

    it('says in a polite status region that it loads, and nothing afterwards', async () => {
      await create();

      const status = host.querySelector('[role="status"]') as HTMLElement;
      expect(status.getAttribute('aria-live')).toBe('polite');
      expect(text(status)).toBe('Loading …');
      bulkRequest().flush(pageOf([bulk()]));
      await settle();
      expect(text(host.querySelector('[role="status"]'))).toBe('');
    });
  });

  describe('filter "important, waiting"', () => {
    it('has a labelled checkbox with a hint, and sends the filter from page 1', async () => {
      await open(pageOf([bulk()], 120));
      (pageLink('2')).click();
      await settle();
      bulkRequest().flush(pageOf([bulk()], 120, 2));
      await settle();

      const checkbox = host.querySelector('#messages-waiting-only') as HTMLInputElement;
      expect(checkbox.type).toBe('checkbox');
      expect(text(host.querySelector('label[for="messages-waiting-only"]'))).toBe('Show only "important, waiting"');
      const hint = host.querySelector(`#${checkbox.getAttribute('aria-describedby')}`);
      expect(text(hint)).toContain('rated as important after all');
      expect(text(hint)).not.toContain('at the next pass');
      checkbox.click();
      await settle();

      const request = bulkRequest();
      expect(request.request.params.get('waitingOnly')).toBe('true');
      expect(request.request.params.get('page')).toBe('1');
      request.flush(pageOf([bulk({ promoted: true })]));
      await settle();
      expect(checkbox.checked).toBe(true);
    });

    it('can be switched off again', async () => {
      await open(pageOf([bulk()]));
      const checkbox = host.querySelector('#messages-waiting-only') as HTMLInputElement;
      checkbox.click();
      await settle();
      bulkRequest().flush(pageOf([bulk({ promoted: true })]));
      await settle();

      checkbox.click();
      await settle();

      const request = bulkRequest();
      expect(request.request.params.get('waitingOnly')).toBe('false');
      request.flush(pageOf([bulk()]));
    });
  });

  describe('empty states', () => {
    it('says that no bulk mail is stored', async () => {
      await open(pageOf([]));

      expect(text(host.querySelector('.empty'))).toBe('Distill has not stored any mail yet.');
      expect(host.querySelector('table')).toBeNull();
    });

    it('says that no mail waits for a note when the filter is on', async () => {
      await open(pageOf([bulk()]));
      (host.querySelector('#messages-waiting-only') as HTMLInputElement).click();
      await settle();

      bulkRequest().flush(pageOf([]));
      await settle();

      expect(text(host.querySelector('.empty'))).toBe('No mail is waiting for Distill to write a note.');
    });

    it('says that Distill gave up on nothing', async () => {
      await open(pageOf([bulk()]));

      await openFailedTab(pageOf([]));

      expect(text(host.querySelector('.empty'))).toBe('Distill has not given up on any message.');
    });

    it('speaks German with du, Swiss spelling and the wording of the states', async () => {
      storedLanguage = 'de';
      await open(pageOf([]));

      expect(text(host.querySelector('.empty'))).toBe('Distill hat noch keine Mail abgelegt.');
      expect(text(host.querySelector('#messages-intro'))).toContain('verändert dort nie etwas');
      expect(Array.from(host.querySelectorAll('.legend dt')).map((term) => text(term))).toEqual(['wichtig, wartet', 'erledigt', 'wird nachgeprüft']);
      expect(tabs().map((tab) => text(tab))).toEqual(['Abgelegt', 'Aufgegeben']);
    });
  });

  describe('given-up messages', () => {
    it('is requested only when the second tab is opened, and shows the attempts', async () => {
      await open(pageOf([bulk()]));
      http.expectNone((candidate) => candidate.url === '/api/messages/failed');

      await openFailedTab(pageOf([failed()]));

      expect(headers()).toEqual(['Received', 'Account', 'Sender', 'Subject', 'Attempts']);
      const [received, mailbox, sender, subject, attempts] = cells(rows()[0]);
      expect(received).toMatch(/^Nov 25, 2026/);
      expect(mailbox).toBe('Arbeit');
      expect(sender).toContain('Anna Muster');
      expect(sender).toContain('anna@example.org');
      expect(subject).toBe('Offerte Dachsanierung');
      expect(attempts).toBe('3');
      expect(host.querySelector('#messages-waiting-only')).toBeNull();
    });

    it('renders every text from a given-up mail as plain text, with no link', async () => {
      const hostile = '<a href="mailto:evil@example.org">klick</a>';
      await open(pageOf([bulk()]));

      await openFailedTab(pageOf([failed({ senderName: hostile, subject: hostile })]));

      expect(rows()[0].querySelector('a')).toBeNull();
      expect(text(rows()[0])).toContain(hostile);
      expect(host.querySelector('[href^="mailto:"]')).toBeNull();
    });
  });

  describe('reason and reference of a given-up message', () => {
    const subjectCell = (): HTMLElement => rows()[0].querySelector('td.subject') as HTMLElement;

    it('shows a skipped mail with its own sender and subject, the reason as a sentence and the reference small and selectable', async () => {
      await open(pageOf([bulk()]));

      await openFailedTab(pageOf([failed({ failureReason: 'SkippedAfterFailedPasses', externalId: '1700000000:4711' })]));

      const [, , sender] = cells(rows()[0]);
      expect(sender).toContain('Anna Muster');
      expect(cells(rows()[0])[3]).toBe('Offerte Dachsanierung');
      expect(text(subjectCell().querySelector('.failure-reason'))).toBe('Skipped: this mail failed in three passes in a row. It is still in your mailbox.');
      expect(text(subjectCell().querySelector('.external-id'))).toBe('Reference: 1700000000:4711');
      expect(subjectCell().querySelector('code.external-id-value')).not.toBeNull();
      expect(text(host.querySelector('#messages-failed-id-hint'))).toContain("the number after the colon is the mail's number in its folder on the mail server (UID)");
      expect(text(host.querySelector('tbody'))).not.toMatch(/lost|retry|try again/i);
    });

    it('says "not stored" instead of a blank sender and "(no subject)" when only the bare entry was kept', async () => {
      await open(pageOf([bulk()]));

      await openFailedTab(pageOf([failed({ senderName: '', senderAddress: '', subject: '', failureReason: 'SkippedAfterFailedPasses' })]));

      const [, , sender, subject] = cells(rows()[0]);
      expect(sender).toBe('not stored');
      expect(subject).toBe('not stored');
      expect(text(subjectCell().querySelector('.external-id'))).toBe('Reference: 1700000000:4711');
    });

    it('reads an unknown reason like "Other"', async () => {
      await open(pageOf([bulk()]));

      await openFailedTab(pageOf([failed({ failureReason: 'SomethingNew' })]));

      expect(text(subjectCell().querySelector('.failure-reason'))).toBe('Distill gave this message up without writing a note.');
    });

    it('keeps "(no subject)" for a stored mail that had a sender but no subject', async () => {
      await open(pageOf([bulk()]));

      await openFailedTab(pageOf([failed({ subject: '' })]));

      expect(cells(rows()[0])[3]).toBe('(no subject)');
    });

    it('shows the reference of a chat message too, and never "not stored" for it', async () => {
      await open(pageOf([bulk()]));

      await openFailedTab(pageOf([failed({ platform: 'Telegram', senderName: '', senderAddress: '', subject: '', chatContext: 'DirectMessage', externalId: 'u42:7' })]));

      expect(text(subjectCell().querySelector('.external-id'))).toBe('Reference: u42:7');
      expect(text(rows()[0])).not.toContain('not stored');
    });

    it('leaves the reference out when the API sent none', async () => {
      await open(pageOf([bulk()]));

      await openFailedTab(pageOf([failed({ externalId: '' })]));

      expect(subjectCell().querySelector('.external-id')).toBeNull();
    });
  });

  describe('tabs', () => {
    it('are a tab list with two tabs and one tab panel, and tell which one is selected', async () => {
      await open(pageOf([bulk()]));

      const list = host.querySelector('[role="tablist"]') as HTMLElement;
      expect(list.getAttribute('aria-label')).toBe('Stored or given up');
      expect(tabs().map((tab) => text(tab))).toEqual(['Stored', 'Given up']);
      expect(tabs().map((tab) => tab.getAttribute('aria-selected'))).toEqual(['true', 'false']);
      const panel = host.querySelector('[role="tabpanel"]') as HTMLElement;
      expect(panel).not.toBeNull();
      expect(tabs()[0].getAttribute('aria-controls')).toBe(panel.id);
      expect(panel.getAttribute('aria-labelledby')).toBe(tabs()[0].id);

      await openFailedTab(pageOf([failed()]));

      expect(tabs().map((tab) => tab.getAttribute('aria-selected'))).toEqual(['false', 'true']);
      const second = host.querySelector('[role="tabpanel"]') as HTMLElement;
      expect(second.getAttribute('aria-labelledby')).toBe(tabs()[1].id);
      expect(host.querySelectorAll('[role="tabpanel"]').length).toBe(1);
    });

    it('can be reached and changed with the keyboard: arrow keys move between the tabs', async () => {
      await open(pageOf([bulk()]));
      tabs()[0].focus();

      tabs()[0].dispatchEvent(new KeyboardEvent('keydown', { key: 'ArrowRight', bubbles: true }));
      await settle();

      failedRequest().flush(pageOf([failed()]));
      await settle();
      expect(tabs()[1].getAttribute('aria-selected')).toBe('true');
      expect(tabs().every((tab) => tab.tagName === 'BUTTON')).toBe(true);
    });

    it('asks for page 1 of the bulk list again when the first tab is shown after page 2', async () => {
      await open(pageOf([bulk()], 120));
      pageLink('2').click();
      await settle();
      bulkRequest().flush(pageOf([bulk()], 120, 2));
      await settle();
      await openFailedTab(pageOf([failed()]));

      tabs()[0].click();
      await settle();

      const request = bulkRequest();
      expect(request.request.params.get('page')).toBe('1');
      request.flush(pageOf([bulk()], 120));
    });
  });

  describe('paging', () => {
    it('shows no pagination for one page', async () => {
      await open(pageOf([bulk()], 50));

      expect(host.querySelector('app-simple-pagination')).toBeNull();
    });

    it('shows the pagination for more than 50 mails and asks for page 2', async () => {
      await open(pageOf([bulk()], 120));

      pageLink('2').click();
      await settle();

      const request = bulkRequest();
      expect(request.request.params.get('page')).toBe('2');
      request.flush(pageOf([bulk({ messageRefId: 'ref-2' })], 120, 2));
    });

    it('pages the given-up list on its own', async () => {
      await open(pageOf([bulk()]));
      await openFailedTab(pageOf([failed()], 120));

      pageLink('2').click();
      await settle();

      const request = failedRequest();
      expect(request.request.params.toString()).toBe('page=2&pageSize=50');
      request.flush(pageOf([failed({ messageRefId: 'ref-10' })], 120, 2));
    });

    it('brings the top of the page into view on a page change of either list', async () => {
      const scrolled: Element[] = [];
      Element.prototype.scrollIntoView = function (this: Element) {
        scrolled.push(this);
      };
      try {
        await open(pageOf([bulk()], 120));
        pageLink('2').click();
        await settle();
        bulkRequest().flush(pageOf([bulk({ messageRefId: 'ref-2' })], 120, 2));
        await openFailedTab(pageOf([failed()], 120));
        pageLink('2').click();
        await settle();
        failedRequest().flush(pageOf([failed({ messageRefId: 'ref-10' })], 120, 2));
        await settle();

        const page = host.querySelector('.messages-page');
        expect(scrolled).toEqual([page, page]);
      } finally {
        delete (Element.prototype as Partial<Element>).scrollIntoView;
      }
    });
  });

  describe('failure', () => {
    it('shows the generic error in an alert and repeats the request with the reload button', async () => {
      await create();
      bulkRequest().flush(null, { status: 500, statusText: 'Server Error' });
      await settle();

      const alert = host.querySelector('[role="alert"]') as HTMLElement;
      expect(text(alert)).toContain(translate.instant('errors.generic'));
      expect(host.querySelector('table')).toBeNull();
      (alert.querySelector('button') as HTMLButtonElement).click();
      await settle();

      bulkRequest().flush(pageOf([bulk()]));
      await settle();
      expect(host.querySelector('[role="alert"]')).toBeNull();
      expect(rows().length).toBe(1);
    });

    it('says that the API is not reachable when there was no answer', async () => {
      await create();

      bulkRequest().error(new ProgressEvent('error'));
      await settle();

      expect(text(host.querySelector('[role="alert"]'))).toContain(translate.instant('errors.unreachable'));
    });

    it('shows the error of the given-up list on its own tab and reloads that list', async () => {
      await open(pageOf([bulk()]));
      tabs()[1].click();
      await settle();

      failedRequest().flush(null, { status: 500, statusText: 'Server Error' });
      await settle();

      const alert = host.querySelector('[role="alert"]') as HTMLElement;
      expect(text(alert)).toContain(translate.instant('errors.generic'));
      (alert.querySelector('button') as HTMLButtonElement).click();
      await settle();
      http.expectNone((candidate) => candidate.url === '/api/messages/bulk');
      failedRequest().flush(pageOf([failed()]));
      await settle();
      expect(rows().length).toBe(1);
    });
  });

  describe('chat messages', () => {
    const SLACK_ACCOUNT: SourceAccountSummary = {
      id: 's-1',
      displayName: '',
      host: 'team-muster.slack.com',
      userName: 'anna',
      folder: '',
      isEnabled: true,
      lastSyncUtc: null,
      lastError: null,
      authKind: 'SlackUserToken',
      needsSignIn: false,
      kind: 'Slack',
      processingMode: 'Distill',
      aiAllowed: true,
      notifyPreviewEnabled: true,
      includeBotMessages: true,
    };
    const chatFailed = (overrides: Partial<FailedMessageItem> = {}): FailedMessageItem =>
      failed({ platform: 'Slack', senderName: 'Anna Muster', senderAddress: 'U0123ABCD', subject: '#general', chatContext: 'Mention', ...overrides });

    it('lists a chat message that was given up with its sender and conversation, never the Slack user id', async () => {
      await open(pageOf([bulk()]));

      await openFailedTab(pageOf([chatFailed()]));

      expect(headers()).toEqual(['Received', 'Account', 'Sender', 'Subject or conversation', 'Attempts']);
      const [, account, sender, subject] = cells(rows()[0]);
      expect(account).toBe('Arbeit');
      expect(sender).toBe('Anna Muster');
      expect(subject).toBe('Mention: #general');
      expect(text(host.querySelector('tbody'))).not.toContain('U0123ABCD');
      expect(rows()[0].querySelector('[title]')).toBeNull();
    });

    it('says "someone" and "a conversation" when Slack gave no name and no label', async () => {
      await open(pageOf([bulk()]));

      await openFailedTab(pageOf([chatFailed({ senderName: '', subject: '' })]));

      const [, , sender, subject] = cells(rows()[0]);
      expect(sender).toBe('someone');
      expect(subject).toBe('Mention: a conversation');
    });

    it('says in the explanation of the tab that a Slack or Telegram message lands there after three attempts', async () => {
      await open(pageOf([bulk()]));

      await openFailedTab(pageOf([failed()]));

      expect(text(host.querySelector('#messages-failed-intro'))).toContain(
        'A Slack, Telegram, Mastodon, Hacker News, Discourse or Misskey message lands here when, after three attempts, Distill could not write a note for it or could not read it again, or at once when a waiting message no longer exists there.',
      );
    });

    it('keeps the column "Subject" when only mails were given up', async () => {
      await open(pageOf([bulk()]));

      await openFailedTab(pageOf([failed()]));

      expect(headers()).toEqual(['Received', 'Account', 'Sender', 'Subject', 'Attempts']);
    });

    it('shows a chat row in the stored list the same safe way, should one ever be there', async () => {
      await open(pageOf([bulk({ platform: 'Slack', senderName: '', senderAddress: 'U0999', subject: '', chatContext: 'DirectMessage' })]));

      const [, , sender, subject] = cells(rows()[0]);
      expect(sender).toBe('someone');
      expect(subject).toBe('Direct message: a conversation');
      expect(text(host.querySelector('tbody'))).not.toContain('U0999');
    });

    it('never shows the raw team id of a Slack account, whether the account is listed or not', async () => {
      await open(pageOf([bulk()]), [SLACK_ACCOUNT]);

      await openFailedTab(
        pageOf([
          chatFailed({ messageRefId: 'r-1', sourceAccountId: 's-1', sourceAccountName: 'T0123ABCD' }),
          chatFailed({ messageRefId: 'r-2', sourceAccountId: 's-2', sourceAccountName: 'T0999ABCDE' }),
        ]),
      );

      expect(cells(rows()[0])[1]).toBe('team-muster.slack.com');
      expect(cells(rows()[1])[1]).toBe('Slack workspace');
      expect(text(host.querySelector('tbody'))).not.toMatch(/T0123ABCD|T0999ABCDE/);
    });

    it('keeps a mail row exactly as it was', async () => {
      await open(pageOf([bulk()]));

      const [, account, sender, subject] = cells(rows()[0]);
      expect(account).toBe('Privat');
      expect(sender).toContain('Shop Newsletter');
      expect(sender).toContain('news@shop.example');
      expect(subject).toBe('Alles 20 Prozent günstiger');
    });

    it('speaks German on a chat row', async () => {
      storedLanguage = 'de';
      await open(pageOf([bulk()]));

      await openFailedTab(pageOf([chatFailed({ senderName: '', chatContext: 'DirectMessage', subject: 'Anna Muster' })]));

      const [, , sender, subject] = cells(rows()[0]);
      expect(sender).toBe('jemand');
      expect(subject).toBe('Direktnachricht: Anna Muster');
      expect(headers()[3]).toBe('Betreff oder Gespräch');
    });
  });
});

describe('MessagesComponent with the search term of the address', () => {
  let fixture: ComponentFixture<MessagesComponent>;
  let host: HTMLElement;
  let http: HttpTestingController;
  let router: Router;

  const settle = async (): Promise<void> => {
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.detectChanges();
    await fixture.whenStable();
  };
  const only = (url: string): TestRequest => {
    const requests = http.match((candidate) => candidate.url === url);
    expect(requests.length).toBe(1);
    return requests[0];
  };
  const text = (element: Element | null): string => (element?.textContent ?? '').replace(/\s+/g, ' ').trim();
  const tabs = (): HTMLElement[] => Array.from(host.querySelectorAll('[role="tab"]'));

  const open = async (url: string): Promise<TestRequest> => {
    TestBed.configureTestingModule({
      imports: [MessagesComponent],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([]),
        { provide: PreferenceStorageService, useValue: { read: () => null, write: vi.fn() } },
        importProvidersFrom(TranslateModule.forRoot({ loader: { provide: TranslateLoader, useClass: BundledTranslateLoader } })),
      ],
    });
    TestBed.inject(TranslateService).use('en');
    http = TestBed.inject(HttpTestingController);
    router = TestBed.inject(Router);
    await router.navigateByUrl(url);
    fixture = TestBed.createComponent(MessagesComponent);
    host = fixture.nativeElement as HTMLElement;
    await settle();
    only('/api/source-accounts').flush([]);
    return only('/api/messages/bulk');
  };

  const navigate = async (url: string): Promise<void> => {
    await router.navigateByUrl(url);
    await settle();
  };

  afterEach(() => {
    http.verify();
    vi.restoreAllMocks();
    document.documentElement.removeAttribute('lang');
  });

  it('asks once on open, with the term of the address', async () => {
    const request = await open('/?q=shop');

    expect(request.request.params.get('search')).toBe('shop');
    request.flush(pageOf([bulk()]));
  });

  it('asks with the first five words only when the address holds six, and shows no error', async () => {
    const request = await open('/?q=one%20two%20three%20four%20five%20six');

    expect(request.request.params.get('search')).toBe('one two three four five');
    request.flush(pageOf([bulk()]));
    await settle();

    expect(host.querySelector('[role="alert"]')).toBeNull();
    expect(text(host.querySelector('td.subject'))).not.toBe('');
  });

  it('asks the shown list again on page 1 when the term changes, and keeps the term for the other tab', async () => {
    (await open('/')).flush(pageOf([bulk()], 120));
    await settle();

    await navigate('/?q=shop');
    const bulkRequest = only('/api/messages/bulk');
    expect(bulkRequest.request.params.get('search')).toBe('shop');
    expect(bulkRequest.request.params.get('page')).toBe('1');
    bulkRequest.flush(pageOf([bulk()]));
    await settle();

    tabs()[1].click();
    await settle();
    const failedRequest = only('/api/messages/failed');
    expect(failedRequest.request.params.get('search')).toBe('shop');
    failedRequest.flush(pageOf([failed()]));
  });

  it('says that nothing matches the search in both lists', async () => {
    (await open('/?q=nothing')).flush(pageOf([]));
    await settle();

    expect(text(host.querySelector('.empty'))).toBe('No message matches this search.');

    tabs()[1].click();
    await settle();
    only('/api/messages/failed').flush(pageOf([]));
    await settle();

    expect(text(host.querySelector('.empty'))).toBe('No message matches this search.');
  });

  it('shows the newest answer when an older search answers late', async () => {
    (await open('/')).flush(pageOf([bulk()]));
    await navigate('/?q=sho');
    const older = only('/api/messages/bulk');
    await navigate('/?q=shop');
    const newer = only('/api/messages/bulk');

    newer.flush(pageOf([bulk({ subject: 'neu' })]));
    await settle();

    expect(older.cancelled).toBe(true);
    expect(text(host.querySelector('td.subject'))).toBe('neu');
  });
});