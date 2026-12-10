// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { answerLinkedDeviceReads } from '../../../testing/linked-devices.testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { NgbModal } from '@ng-bootstrap/ng-bootstrap';
import { SourceAccountSummary } from '../../../domain/models/mailboxes/source-account-summary.interface';
import { settle, textOf, typeInto } from '../../../testing/dom.testing';
import { inModal, modalAccessibleName, noAnimationProvider, renderAll } from '../../../testing/real-modal.testing';
import { englishTranslation, useEnglish } from '../../../testing/translation.testing';
import { AccountsCardComponent } from './accounts-card.component';

const LIST = '/api/source-accounts';
const CREATE = '/api/hacker-news-accounts';
const NO_CONTENT = { status: 204, statusText: 'No Content' };

const hackerNews = (overrides: Partial<SourceAccountSummary> = {}): SourceAccountSummary => ({
  id: 'h-1',
  displayName: 'Paul',
  host: '',
  userName: 'pg',
  folder: '',
  isEnabled: true,
  lastSyncUtc: '2026-12-02T09:00:00Z',
  lastError: null,
  authKind: 'PublicProfile',
  needsSignIn: false,
  kind: 'HackerNews',
  processingMode: 'Distill',
  aiAllowed: true,
  notifyPreviewEnabled: true,
  includeBotMessages: true,
  ...overrides,
});

const mail = (overrides: Partial<SourceAccountSummary> = {}): SourceAccountSummary =>
  hackerNews({ id: 'a-1', displayName: 'Privat', host: 'imap.example.org', userName: 'ich@example.org', folder: 'INBOX', authKind: 'Password', kind: 'Imap', ...overrides });

describe('AccountsCardComponent: Hacker News accounts', () => {
  let fixture: ComponentFixture<AccountsCardComponent>;
  let host: HTMLElement;
  let http: HttpTestingController;

  const open = async (accounts: readonly SourceAccountSummary[]): Promise<void> => {
    TestBed.configureTestingModule({
      imports: [AccountsCardComponent],
      providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter([]), englishTranslation(), noAnimationProvider],
    });
    useEnglish();
    http = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(AccountsCardComponent);
    host = fixture.nativeElement as HTMLElement;
    fixture.detectChanges();
    http.expectOne({ method: 'GET', url: LIST }).flush(accounts);
    await settle(fixture);
  };

  const rows = (): HTMLElement[] => Array.from(host.querySelectorAll('li.mailbox-row'));
  const cells = (row: HTMLElement): HTMLElement[] =>
    ['.name', '.address', '.sign-in', '.last-sync', '.state-cell'].map((selector) => row.querySelector(selector) as HTMLElement);
  const button = (row: HTMLElement, cssClass: string): HTMLButtonElement | null => row.querySelector(`button.${cssClass}`);
  const actions = (row: HTMLElement): string[] =>
    Array.from(row.querySelectorAll<HTMLButtonElement>('.actions button')).map((element) => Array.from(element.classList).find((name) => name.endsWith('-button')) ?? '');
  const answerList = (accounts: readonly SourceAccountSummary[]): void => {
    http.match({ method: 'GET', url: LIST }).filter((request) => !request.cancelled).forEach((request) => request.flush(accounts));
  };
  const runTest = async (answer: object): Promise<void> => {
    button(rows()[0], 'test-button')?.click();
    await settle(fixture);
    http.expectOne({ method: 'POST', url: '/api/source-accounts/h-1/test' }).flush(answer);
    answerList([hackerNews()]);
    await settle(fixture);
  };

  afterEach(() => {
    try {
      TestBed.inject(NgbModal).dismissAll();
      answerLinkedDeviceReads(http);
      http.verify({ ignoreCancelled: true });
    } finally {
      TestBed.resetTestingModule();
    }
  });

  describe('a Hacker News row', () => {
    it('shows the name, the user name, "Hacker News" with the mode, and no host line', async () => {
      await open([hackerNews()]);

      const row = cells(rows()[0]);
      expect(textOf(row[0])).toBe('Paul');
      expect(textOf(row[1])).toBe('pg');
      expect(textOf(row[2])).toBe('Hacker News Mode: summarise with AI');
      expect(row[2].querySelector('small.instance, small.workspace')).toBeNull();
      expect(textOf(row[4])).toBe('OK');
    });

    it('says "only notify" for an account in that mode and never shows the bot line, whatever the API says about bots', async () => {
      await open([hackerNews({ processingMode: 'NotifyOnly', includeBotMessages: false })]);

      const row = cells(rows()[0])[2];
      expect(textOf(row.querySelector('small.mode'))).toBe('Mode: only notify');
      expect(row.querySelector('small.bots-off')).toBeNull();
    });

    it('offers the connection test, the mode, the appearance and delete, never a key, a sign-in or a password action', async () => {
      await open([hackerNews()]);

      expect(actions(rows()[0])).toEqual(['test-button', 'mode-button', 'appearance-button', 'delete-button']);
    });

    it('never shows "needs sign-in" for a public profile, even when the API sets the flag', async () => {
      await open([hackerNews({ needsSignIn: true })]);

      expect(textOf(cells(rows()[0])[4])).toBe('OK');
      expect(rows()[0].querySelector('.state.attention')).toBeNull();
    });

    it.each([
      ['HackerNewsUnavailable', 'Hacker News could not be read', true],
      ['HackerNewsTimeLimit', 'reading this account took too long', false],
      ['HackerNewsUserGone', 'no longer knows this user name', true],
    ])('says what %s means in Hacker News words', async (lastError, text, attention) => {
      await open([hackerNews({ lastError })]);

      const state = cells(rows()[0])[4];
      expect(textOf(state)).toContain(text);
      expect(state.querySelector('.state.attention') !== null).toBe(attention);
    });

    it('shows names from outside as plain text', async () => {
      await open([hackerNews({ displayName: '<b>Paul</b>', userName: '<img src=x onerror=alert(1)>' })]);

      expect(textOf(cells(rows()[0])[0])).toBe('<b>Paul</b>');
      expect(textOf(cells(rows()[0])[1])).toBe('<img src=x onerror=alert(1)>');
      expect(host.querySelector('li.mailbox-row b, li.mailbox-row img')).toBeNull();
    });

    it('keeps exactly its kind text and actions for a mail row next to it', async () => {
      await open([hackerNews(), mail()]);

      expect(textOf(cells(rows()[1])[2])).toBe('Mail with password Server: imap.example.org');
      expect(actions(rows()[1])).toEqual(['test-button', 'password-button', 'connection-button', 'appearance-button', 'delete-button']);
    });
  });

  describe('the connection test', () => {
    it('says "connected" without a count and without a key', async () => {
      await open([hackerNews()]);

      await runTest({ ok: true, kind: 'Connected', messageCount: null });

      expect(textOf(rows()[0].querySelector('[role="status"]'))).toBe('Connected. Hacker News knows this user name.');
    });

    it.each([
      ['HackerNewsUserNotFound', 'Hacker News does not know this user name', false],
      ['Failed', 'The check at Hacker News did not work', false],
      ['SignInRequired', 'The check at Hacker News did not work', false],
      ['AuthenticationFailed', 'The check at Hacker News did not work', true],
    ])('shows the test kind %s with its own Hacker News sentence and never counts it as working', async (kind, text, ok) => {
      await open([hackerNews()]);

      await runTest({ ok, kind, messageCount: null });

      const result = rows()[0].querySelector('[role="status"] .result');
      expect(textOf(result)).toContain(text);
      expect(result?.classList.contains('result-ok')).toBe(false);
    });
  });

  describe('changing the mode', () => {
    it('opens the mode dialog preset to what the API reports, with the Hacker News sentence and no bot switch', async () => {
      await open([hackerNews({ processingMode: 'NotifyOnly' })]);

      button(rows()[0], 'mode-button')?.click();
      await renderAll(fixture);

      expect(inModal<HTMLInputElement>('#processing-mode-notify-only').checked).toBe(true);
      expect(textOf(inModal('#processing-mode-distill-hint'))).toContain('the text of the reply');
      expect(inModal('#processing-mode-bot-messages')).toBeNull();
    });

    it('sends the mode without includeBotMessages', async () => {
      await open([hackerNews()]);
      button(rows()[0], 'mode-button')?.click();
      await renderAll(fixture);

      inModal<HTMLInputElement>('#processing-mode-notify-only').click();
      await renderAll(fixture);
      inModal<HTMLButtonElement>('#processing-mode-submit').click();
      await renderAll(fixture);

      const put = http.expectOne({ method: 'PUT', url: '/api/source-accounts/h-1/processing-mode' });
      expect(put.request.body).toEqual({ mode: 'NotifyOnly', notifyPreviewEnabled: true });
      put.flush(null, NO_CONTENT);
      answerList([hackerNews({ processingMode: 'NotifyOnly' })]);
      await renderAll(fixture);
    });
  });

  describe('renaming and changing the icon', () => {
    it('opens the appearance dialog with the forum icon as the default of the kind, and sends the new name and the chosen icon to the source-account routes', async () => {
      await open([hackerNews()]);
      button(rows()[0], 'appearance-button')?.click();
      await renderAll(fixture);

      expect(modalAccessibleName()).toBe('Edit "Paul"');
      expect(inModal<HTMLInputElement>('#account-appearance-name').value).toBe('Paul');
      expect(inModal<HTMLInputElement>('#account-appearance-icon-default').checked).toBe(true);
      typeInto(inModal<HTMLInputElement>('#account-appearance-name'), '  Mein HN  ');
      await renderAll(fixture);
      inModal<HTMLInputElement>('#account-appearance-icon-chat-smile').click();
      await renderAll(fixture);
      inModal<HTMLButtonElement>('#account-appearance-submit').click();
      await renderAll(fixture);

      const name = http.expectOne({ method: 'PUT', url: '/api/source-accounts/h-1/display-name' });
      expect(name.request.body).toEqual({ displayName: 'Mein HN' });
      name.flush(null, NO_CONTENT);
      await renderAll(fixture);
      const icon = http.expectOne({ method: 'PUT', url: '/api/source-accounts/h-1/icon' });
      expect(icon.request.body).toEqual({ iconKey: 'chat-smile' });
      icon.flush(null, NO_CONTENT);
      answerList([hackerNews({ displayName: 'Mein HN', iconKey: 'chat-smile' })]);
      await renderAll(fixture);

      expect(textOf(cells(rows()[0])[0])).toBe('Mein HN');
    });
  });

  describe('deleting a Hacker News account', () => {
    it('says that the notes and the reading position go and that nothing changes on Hacker News, and deletes only after the confirmation', async () => {
      await open([hackerNews()]);

      button(rows()[0], 'delete-button')?.click();
      await renderAll(fixture);

      const body = textOf(inModal('.modal-body'));
      expect(modalAccessibleName()).toBe('Remove the Hacker News account from Distill?');
      expect(body).toContain('"Paul" is removed from Distill, with all notes, all given-up and still waiting messages and the reading position of this account.');
      expect(body).toContain('Nothing changes on Hacker News');
      http.expectNone({ method: 'DELETE', url: '/api/source-accounts/h-1' });

      inModal<HTMLButtonElement>('.modal-footer .btn-danger').click();
      await renderAll(fixture);
      http.expectOne({ method: 'DELETE', url: '/api/source-accounts/h-1' }).flush(null, NO_CONTENT);
      answerList([]);
      await renderAll(fixture);

      expect(rows()).toHaveLength(0);
    });
  });

  describe('adding a Hacker News account', () => {
    const openAddDialog = async (): Promise<void> => {
      host.querySelector<HTMLButtonElement>('button.add-mailbox')?.click();
      await renderAll(fixture);
      inModal<HTMLButtonElement>('#account-kind-hacker-news').click();
      await renderAll(fixture);
    };

    it('opens the Hacker News dialog from the kind dialog, labelled by its title, and nothing else', async () => {
      await open([]);

      await openAddDialog();

      expect(modalAccessibleName()).toBe('Connect Hacker News');
      expect(inModal('#hacker-news-add-user-name')).not.toBeNull();
      expect(inModal('#mastodon-add-instance')).toBeNull();
    });

    it('creates the account, says so in a toast and reads the list again', async () => {
      await open([]);
      await openAddDialog();

      typeInto(inModal<HTMLInputElement>('#hacker-news-add-user-name'), 'pg');
      await renderAll(fixture);
      inModal<HTMLButtonElement>('#hacker-news-add-save').click();
      await renderAll(fixture);
      http.expectOne({ method: 'POST', url: CREATE }).flush({ accountId: 'h-1', userName: 'pg' }, { status: 201, statusText: 'Created' });
      answerList([hackerNews()]);
      await renderAll(fixture);
      inModal<HTMLButtonElement>('#hacker-news-add-finish').click();
      await renderAll(fixture);
      answerList([hackerNews()]);
      await renderAll(fixture);

      expect(rows()).toHaveLength(1);
      expect(textOf(cells(rows()[0])[1])).toBe('pg');
    });
  });
});
