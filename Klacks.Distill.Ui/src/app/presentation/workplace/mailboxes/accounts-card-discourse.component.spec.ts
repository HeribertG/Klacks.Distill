// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { answerLinkedDeviceReads } from '../../../testing/linked-devices.testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { NgbModal } from '@ng-bootstrap/ng-bootstrap';
import { CLOCK } from '../../../application/polling/clock.token';
import { WAIT } from '../../../application/polling/wait.token';
import { SourceAccountSummary } from '../../../domain/models/mailboxes/source-account-summary.interface';
import { settle, textOf } from '../../../testing/dom.testing';
import { ManualWait } from '../../../testing/manual-wait.testing';
import { inModal, modalAccessibleName, noAnimationProvider, renderAll } from '../../../testing/real-modal.testing';
import { englishTranslation, useEnglish } from '../../../testing/translation.testing';
import { AccountsCardComponent } from './accounts-card.component';

const LIST = '/api/source-accounts';
const NO_CONTENT = { status: 204, statusText: 'No Content' };
const NOW_MS = Date.parse('2026-12-02T10:00:00Z');
const STARTED = {
  authorisationId: 'a-1',
  userCode: 'ABCD-EFGH',
  activationUrl: 'https://forum.example/user-api-key/activate',
  expiresInSeconds: 600,
  pollIntervalSeconds: 5,
};

const discourse = (overrides: Partial<SourceAccountSummary> = {}): SourceAccountSummary => ({
  id: 'd-1',
  displayName: 'Mein Forum',
  host: 'forum.example',
  userName: 'anna',
  folder: '',
  isEnabled: true,
  lastSyncUtc: '2026-12-02T09:00:00Z',
  lastError: null,
  authKind: 'DiscourseUserApiKey',
  needsSignIn: false,
  kind: 'Discourse',
  processingMode: 'Distill',
  aiAllowed: true,
  notifyPreviewEnabled: true,
  includeBotMessages: true,
  ...overrides,
});

const mail = (overrides: Partial<SourceAccountSummary> = {}): SourceAccountSummary =>
  discourse({ id: 'a-1', displayName: 'Privat', host: 'imap.example.org', userName: 'ich@example.org', folder: 'INBOX', authKind: 'Password', kind: 'Imap', ...overrides });

describe('AccountsCardComponent: Discourse accounts', () => {
  let fixture: ComponentFixture<AccountsCardComponent>;
  let host: HTMLElement;
  let http: HttpTestingController;
  let wait: ManualWait;
  let now: number;

  const open = async (accounts: readonly SourceAccountSummary[]): Promise<void> => {
    wait = new ManualWait();
    now = NOW_MS;
    TestBed.configureTestingModule({
      imports: [AccountsCardComponent],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([]),
        englishTranslation(),
        noAnimationProvider,
        { provide: WAIT, useValue: wait.wait },
        { provide: CLOCK, useValue: () => now },
      ],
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
    http.expectOne({ method: 'POST', url: '/api/source-accounts/d-1/test' }).flush(answer);
    answerList([discourse()]);
    await settle(fixture);
  };

  afterEach(() => {
    try {
      TestBed.inject(NgbModal).dismissAll();
      http.match({ method: 'DELETE' }).forEach((request) => request.flush(null, NO_CONTENT));
      answerLinkedDeviceReads(http);
      http.verify({ ignoreCancelled: true });
    } finally {
      TestBed.resetTestingModule();
    }
  });

  describe('a Discourse row', () => {
    it('shows the name, the user name, "Discourse" with the forum and the mode, and no bot line', async () => {
      await open([discourse({ includeBotMessages: false })]);

      const row = cells(rows()[0]);
      expect(textOf(row[0])).toBe('Mein Forum');
      expect(textOf(row[1])).toBe('anna');
      expect(textOf(row[2].querySelector('small.forum'))).toBe('Forum: forum.example');
      expect(textOf(row[2].querySelector('small.mode'))).toBe('Mode: summarise with AI');
      expect(textOf(row[2])).toMatch(/^Discourse/);
      expect(row[2].querySelector('small.bots-off, small.instance, small.workspace')).toBeNull();
      expect(textOf(row[4])).toBe('OK');
    });

    it('offers the connection test, the key icon, the mode, the appearance and delete, never a password or sign-in action', async () => {
      await open([discourse()]);

      expect(actions(rows()[0])).toEqual(['test-button', 'renew-token-button', 'mode-button', 'appearance-button', 'delete-button']);
    });

    it('names the key icon for a new connection with the name of the account', async () => {
      await open([discourse()]);

      const renew = button(rows()[0], 'renew-token-button') as HTMLButtonElement;
      expect(textOf(renew)).toBe('');
      expect(renew.getAttribute('aria-label')).toBe('Connect "Mein Forum" to the forum again');
      expect(renew.classList.contains('tone-attention')).toBe(false);
    });

    it('asks for a new connection in its own words and highlights the key icon when the forum refused the key', async () => {
      await open([discourse({ needsSignIn: true, lastError: 'SignInRequired' })]);

      expect(textOf(cells(rows()[0])[4])).toBe('Needs connecting again: the forum no longer accepts the key. Use the key icon of this account.');
      expect(rows()[0].querySelector('.state.attention')).not.toBeNull();
      expect(button(rows()[0], 'renew-token-button')?.classList.contains('tone-attention')).toBe(true);
    });

    it.each([
      ['DiscourseUnavailable', 'your forum could not be read', true],
      ['DiscourseRateLimited', 'your forum slowed Distill down', false],
      ['DiscourseTimeLimit', 'reading this account took too long', false],
    ])('says what %s means in forum words, and only the outage needs attention', async (lastError, text, attention) => {
      await open([discourse({ lastError })]);

      const state = cells(rows()[0])[4];
      expect(textOf(state)).toContain(text);
      expect(state.querySelector('.state.attention') !== null).toBe(attention);
    });

    it('shows names from outside as plain text', async () => {
      await open([discourse({ displayName: '<b>Forum</b>', userName: '<img src=x onerror=alert(1)>', host: '<i>x</i>' })]);

      expect(textOf(cells(rows()[0])[0])).toBe('<b>Forum</b>');
      expect(textOf(cells(rows()[0])[1])).toBe('<img src=x onerror=alert(1)>');
      expect(host.querySelector('li.mailbox-row b, li.mailbox-row img, li.mailbox-row i')).toBeNull();
    });

    it('keeps exactly its kind text and actions for a mail row next to it', async () => {
      await open([discourse(), mail()]);

      expect(textOf(cells(rows()[1])[2])).toBe('Mail with password Server: imap.example.org');
      expect(actions(rows()[1])).toEqual(['test-button', 'password-button', 'connection-button', 'appearance-button', 'delete-button']);
    });
  });

  describe('the connection test', () => {
    it('says "connected" without a count', async () => {
      await open([discourse()]);

      await runTest({ ok: true, kind: 'Connected', messageCount: 5 });

      expect(textOf(rows()[0].querySelector('[role="status"]'))).toBe('Connected. The key is valid and belongs to your account in this forum.');
    });

    it.each([
      ['SignInRequired', 'no longer accepts the stored key'],
      ['DiscourseRateLimited', 'is slowing down requests right now'],
      ['Failed', 'The check at your forum did not work'],
    ])('shows the test kind %s with its own forum sentence and never counts it as working', async (kind, text) => {
      await open([discourse()]);

      await runTest({ ok: false, kind, messageCount: null });

      const result = rows()[0].querySelector('[role="status"] .result');
      expect(textOf(result)).toContain(text);
      expect(result?.classList.contains('result-ok')).toBe(false);
    });
  });

  describe('changing the mode', () => {
    it('opens the mode dialog with the Discourse sentence and no bot switch, and sends the mode without includeBotMessages', async () => {
      await open([discourse()]);
      button(rows()[0], 'mode-button')?.click();
      await renderAll(fixture);

      expect(textOf(inModal('#processing-mode-distill-hint'))).toContain('the text of the post');
      expect(inModal('#processing-mode-bot-messages')).toBeNull();
      inModal<HTMLInputElement>('#processing-mode-notify-only').click();
      await renderAll(fixture);
      inModal<HTMLButtonElement>('#processing-mode-submit').click();
      await renderAll(fixture);

      const put = http.expectOne({ method: 'PUT', url: '/api/source-accounts/d-1/processing-mode' });
      expect(put.request.body).toEqual({ mode: 'NotifyOnly', notifyPreviewEnabled: true });
      put.flush(null, NO_CONTENT);
      answerList([discourse({ processingMode: 'NotifyOnly' })]);
      await renderAll(fixture);
    });
  });

  describe('deleting a Discourse account', () => {
    it('says that the notes go and the key stays in the forum until it is revoked there, and deletes only after the confirmation', async () => {
      await open([discourse()]);

      button(rows()[0], 'delete-button')?.click();
      await renderAll(fixture);

      const body = textOf(inModal('.modal-body'));
      expect(modalAccessibleName()).toBe('Remove the Discourse account from Distill?');
      expect(body).toContain('"Mein Forum" is removed from Distill, with all notes');
      expect(body).toContain('stays valid there until you revoke it in the settings of your forum under "Security"');
      http.expectNone({ method: 'DELETE', url: '/api/source-accounts/d-1' });

      inModal<HTMLButtonElement>('.modal-footer .btn-danger').click();
      await renderAll(fixture);
      http.expectOne({ method: 'DELETE', url: '/api/source-accounts/d-1' }).flush(null, NO_CONTENT);
      answerList([]);
      await renderAll(fixture);

      expect(rows()).toHaveLength(0);
    });
  });

  describe('adding a Discourse forum', () => {
    const openAddDialog = async (): Promise<void> => {
      host.querySelector<HTMLButtonElement>('button.add-mailbox')?.click();
      await renderAll(fixture);
      inModal<HTMLButtonElement>('#account-kind-discourse').click();
      await renderAll(fixture);
    };

    it('opens the Discourse dialog from the kind dialog, labelled by its title, and nothing else', async () => {
      await open([]);

      await openAddDialog();

      expect(modalAccessibleName()).toBe('Connect a Discourse forum');
      expect(inModal('#discourse-add-forum')).not.toBeNull();
      expect(inModal('#hacker-news-add-user-name')).toBeNull();
      http.expectNone({ method: 'POST', url: '/api/discourse-accounts/authorisations' });
    });

    it('connects the forum, says so in a toast and reads the list again', async () => {
      await open([]);
      await openAddDialog();
      const forum = inModal<HTMLInputElement>('#discourse-add-forum');
      forum.value = 'forum.example';
      forum.dispatchEvent(new Event('input'));
      await renderAll(fixture);
      inModal<HTMLButtonElement>('#discourse-add-save').click();
      await renderAll(fixture);
      http.expectOne({ method: 'POST', url: '/api/discourse-accounts/authorisations' }).flush(STARTED, { status: 201, statusText: 'Created' });
      await renderAll(fixture);

      now += 5000;
      for (let index = 0; index < 5; index += 1) wait.elapse();
      await renderAll(fixture);
      http
        .expectOne({ method: 'POST', url: '/api/discourse-accounts/authorisations/a-1/poll' })
        .flush({ state: 'created', accountId: 'd-1', forum: 'forum.example', userName: 'anna' });
      answerList([discourse()]);
      await renderAll(fixture);
      inModal<HTMLButtonElement>('#discourse-add-finish').click();
      await renderAll(fixture);
      answerList([discourse()]);
      await renderAll(fixture);

      expect(rows()).toHaveLength(1);
      expect(textOf(cells(rows()[0])[1])).toBe('anna');
    });
  });

  describe('connecting an account again', () => {
    it('opens the Discourse dialog at the code, labelled by its title, and without the form', async () => {
      await open([discourse({ needsSignIn: true })]);

      button(rows()[0], 'renew-token-button')?.click();
      await renderAll(fixture);
      http.expectOne({ method: 'POST', url: '/api/discourse-accounts/d-1/authorisations' }).flush(STARTED, { status: 201, statusText: 'Created' });
      await renderAll(fixture);

      expect(modalAccessibleName()).toBe('Connect again: "Mein Forum"');
      expect(inModal('#discourse-add-forum')).toBeNull();
      expect(textOf(inModal('#discourse-add-code'))).toBe('ABCD-EFGH');
      expect(inModal('#mastodon-token-input, #slack-token-input')).toBeNull();
    });

    it('checks the connection once the forum confirmed the new key', async () => {
      await open([discourse({ needsSignIn: true, lastError: 'SignInRequired' })]);
      button(rows()[0], 'renew-token-button')?.click();
      await renderAll(fixture);
      http.expectOne({ method: 'POST', url: '/api/discourse-accounts/d-1/authorisations' }).flush(STARTED, { status: 201, statusText: 'Created' });
      await renderAll(fixture);

      now += 5000;
      for (let index = 0; index < 5; index += 1) wait.elapse();
      await renderAll(fixture);
      http.expectOne({ method: 'POST', url: '/api/discourse-accounts/authorisations/a-1/poll' }).flush({ state: 'renewed', accountId: 'd-1' });
      answerList([discourse()]);
      await renderAll(fixture);
      inModal<HTMLButtonElement>('#discourse-add-finish').click();
      await renderAll(fixture);

      http.expectOne({ method: 'POST', url: '/api/source-accounts/d-1/test' }).flush({ ok: true, kind: 'Connected', messageCount: null });
      answerList([discourse()]);
      await renderAll(fixture);
      expect(textOf(rows()[0].querySelector('[role="status"]'))).toContain('Connected.');
    });
  });
});
