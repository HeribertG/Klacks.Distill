// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { NgbModal } from '@ng-bootstrap/ng-bootstrap';
import { CLOCK } from '../../../application/polling/clock.token';
import { WAIT } from '../../../application/polling/wait.token';
import { SourceAccountSummary } from '../../../domain/models/mailboxes/source-account-summary.interface';
import { settle, textOf } from '../../../testing/dom.testing';
import { answerLinkedDeviceReads } from '../../../testing/linked-devices.testing';
import { ManualWait } from '../../../testing/manual-wait.testing';
import { inModal, modalAccessibleName, noAnimationProvider, renderAll } from '../../../testing/real-modal.testing';
import { englishTranslation, useEnglish } from '../../../testing/translation.testing';
import { AccountsCardComponent } from './accounts-card.component';

const LIST = '/api/source-accounts';
const NO_CONTENT = { status: 204, statusText: 'No Content' };
const CREATED_STATUS = { status: 201, statusText: 'Created' };
const NOW_MS = Date.parse('2026-12-03T10:00:00Z');
const STARTED = {
  authorisationId: 'a-1',
  authorizeUrl:
    'https://misskey.example/miauth/0f1e2d3c-aaaa-4bbb-8ccc-123456789abc?name=Klacks%20Distill%20%28read-only%29&permission=read:notifications,read:chat',
  expiresInSeconds: 600,
  pollIntervalSeconds: 5,
};

const misskey = (overrides: Partial<SourceAccountSummary> = {}): SourceAccountSummary => ({
  id: 'm-1',
  displayName: 'Mein Misskey',
  host: 'misskey.example',
  userName: 'anna',
  folder: '',
  isEnabled: true,
  lastSyncUtc: '2026-12-03T09:00:00Z',
  lastError: null,
  authKind: 'MisskeyToken',
  needsSignIn: false,
  kind: 'Misskey',
  processingMode: 'Distill',
  aiAllowed: true,
  notifyPreviewEnabled: true,
  includeBotMessages: true,
  ...overrides,
});

describe('AccountsCardComponent: Misskey accounts', () => {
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
    http.expectOne({ method: 'POST', url: '/api/source-accounts/m-1/test' }).flush(answer);
    answerList([misskey()]);
    await settle(fixture);
  };
  const poll = async (answer: object): Promise<void> => {
    now += 5000;
    for (let index = 0; index < 5; index += 1) wait.elapse();
    await renderAll(fixture);
    http.expectOne({ method: 'POST', url: '/api/misskey-accounts/authorisations/a-1/poll' }).flush(answer);
    answerList([misskey()]);
    await renderAll(fixture);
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

  describe('a Misskey row', () => {
    it('shows the name, the user name, "Misskey" with the server and the mode, and the bot line when bots are off', async () => {
      await open([misskey({ includeBotMessages: false })]);

      const row = cells(rows()[0]);
      expect(textOf(row[0])).toBe('Mein Misskey');
      expect(textOf(row[1])).toBe('anna');
      expect(textOf(row[2])).toMatch(/^Misskey/);
      expect(textOf(row[2].querySelector('small.misskey-server'))).toBe('Server: misskey.example');
      expect(textOf(row[2].querySelector('small.mode'))).toBe('Mode: summarise with AI');
      expect(row[2].querySelector('small.bots-off')).not.toBeNull();
      expect(row[2].querySelector('small.forum, small.instance, small.workspace')).toBeNull();
      expect(textOf(row[4])).toBe('OK');
    });

    it('offers the connection test, the key icon, the mode, the appearance and delete, never a password or sign-in action', async () => {
      await open([misskey()]);

      expect(actions(rows()[0])).toEqual(['test-button', 'renew-token-button', 'mode-button', 'appearance-button', 'delete-button']);
    });

    it('names the key icon for a new connection with the server, not the forum', async () => {
      await open([misskey()]);

      const renew = button(rows()[0], 'renew-token-button') as HTMLButtonElement;
      expect(textOf(renew)).toBe('');
      expect(renew.getAttribute('aria-label')).toBe('Connect "Mein Misskey" to its Misskey server again');
    });

    it('asks for a new connection in its own words and highlights the key icon when the server refused the token', async () => {
      await open([misskey({ needsSignIn: true, lastError: 'SignInRequired' })]);

      expect(textOf(cells(rows()[0])[4])).toBe('Needs connecting again: the server no longer accepts the access. Use the key icon of this account.');
      expect(button(rows()[0], 'renew-token-button')?.classList.contains('tone-attention')).toBe(true);
    });

    it.each([
      ['MisskeyUnavailable', 'your Misskey server could not be read', true],
      ['MisskeyRateLimited', 'your Misskey server slowed Distill down', false],
      ['MisskeyTimeLimit', 'reading this account took too long', false],
    ])('says what %s means in server words, and only the outage needs attention', async (lastError, text, attention) => {
      await open([misskey({ lastError })]);

      const state = cells(rows()[0])[4];
      expect(textOf(state)).toContain(text);
      expect(state.querySelector('.state.attention') !== null).toBe(attention);
    });
  });

  describe('the connection test', () => {
    it('says "connected" without a count', async () => {
      await open([misskey()]);

      await runTest({ ok: true, kind: 'Connected', messageCount: 5 });

      expect(textOf(rows()[0].querySelector('[role="status"]'))).toBe('Connected. The access is valid and belongs to your account on this server.');
    });

    it('counts "the chat is not available" as working, because the notifications are read', async () => {
      await open([misskey()]);

      await runTest({ ok: false, kind: 'MisskeyChatUnavailable', messageCount: null });

      const result = rows()[0].querySelector('[role="status"] .result');
      expect(textOf(result)).toContain('the chat of your server could not be read');
      expect(result?.classList.contains('result-ok')).toBe(true);
    });

    it.each([
      ['SignInRequired', 'no longer accepts the stored access'],
      ['MisskeyRateLimited', 'is slowing down requests right now'],
      ['Failed', 'The check at your Misskey server did not work'],
      ['SlackMissingScope', 'The check at your Misskey server did not work'],
    ])('shows the test kind %s with its own server sentence and never counts it as working', async (kind, text) => {
      await open([misskey()]);

      await runTest({ ok: false, kind, messageCount: null });

      const result = rows()[0].querySelector('[role="status"] .result');
      expect(textOf(result)).toContain(text);
      expect(result?.classList.contains('result-ok')).toBe(false);
    });
  });

  describe('changing the mode', () => {
    it('opens the mode dialog with the Misskey sentence and the bot switch, and sends includeBotMessages', async () => {
      await open([misskey()]);
      button(rows()[0], 'mode-button')?.click();
      await renderAll(fixture);

      expect(textOf(inModal('#processing-mode-distill-hint'))).toContain('only the one note or chat message');
      const bots = inModal<HTMLInputElement>('#processing-mode-bot-messages');
      expect(textOf(inModal('.bot-messages-switch'))).toContain('Misskey marks as bots');
      bots.click();
      await renderAll(fixture);
      inModal<HTMLButtonElement>('#processing-mode-submit').click();
      await renderAll(fixture);

      const put = http.expectOne({ method: 'PUT', url: '/api/source-accounts/m-1/processing-mode' });
      expect(put.request.body).toEqual({ mode: 'Distill', notifyPreviewEnabled: true, includeBotMessages: false });
      put.flush(null, NO_CONTENT);
      answerList([misskey()]);
      await renderAll(fixture);
    });
  });

  describe('deleting a Misskey account', () => {
    it('says that the notes go and the access stays on the server until it is removed there', async () => {
      await open([misskey()]);

      button(rows()[0], 'delete-button')?.click();
      await renderAll(fixture);

      expect(modalAccessibleName()).toBe('Remove the Misskey account from Distill?');
      const body = textOf(inModal('.modal-body'));
      expect(body).toContain('"Mein Misskey" is removed from Distill, with all notes');
      expect(body).toContain('stays valid on your server until you remove it there');
      inModal<HTMLButtonElement>('.modal-footer .btn-danger').click();
      await renderAll(fixture);
      http.expectOne({ method: 'DELETE', url: '/api/source-accounts/m-1' }).flush(null, NO_CONTENT);
      answerList([]);
      await renderAll(fixture);
    });
  });

  describe('adding a Misskey server', () => {
    it('opens the Misskey dialog from the kind dialog, connects the server and reads the list again', async () => {
      await open([]);
      host.querySelector<HTMLButtonElement>('button.add-mailbox')?.click();
      await renderAll(fixture);
      inModal<HTMLButtonElement>('#account-kind-misskey').click();
      await renderAll(fixture);

      expect(modalAccessibleName()).toBe('Connect a Misskey server');
      const server = inModal<HTMLInputElement>('#misskey-add-server');
      server.value = 'misskey.example';
      server.dispatchEvent(new Event('input'));
      await renderAll(fixture);
      inModal<HTMLButtonElement>('#misskey-add-save').click();
      await renderAll(fixture);
      http.expectOne({ method: 'POST', url: '/api/misskey-accounts/authorisations' }).flush(STARTED, CREATED_STATUS);
      await renderAll(fixture);

      await poll({ state: 'created', accountId: 'm-1', server: 'misskey.example', userName: 'anna' });
      inModal<HTMLButtonElement>('#misskey-add-finish').click();
      await renderAll(fixture);
      answerList([misskey()]);
      await renderAll(fixture);

      expect(rows()).toHaveLength(1);
      expect(textOf(cells(rows()[0])[1])).toBe('anna');
    });
  });

  describe('connecting an account again', () => {
    it('opens the Misskey dialog at the consent step and checks the connection once the server confirmed', async () => {
      await open([misskey({ needsSignIn: true, lastError: 'SignInRequired' })]);
      button(rows()[0], 'renew-token-button')?.click();
      await renderAll(fixture);
      http.expectOne({ method: 'POST', url: '/api/misskey-accounts/m-1/authorisations' }).flush(STARTED, CREATED_STATUS);
      await renderAll(fixture);

      expect(modalAccessibleName()).toBe('Connect again: "Mein Misskey"');
      expect(inModal('#misskey-add-server')).toBeNull();
      expect(inModal('#misskey-add-link')).not.toBeNull();

      await poll({ state: 'renewed', accountId: 'm-1' });
      inModal<HTMLButtonElement>('#misskey-add-finish').click();
      await renderAll(fixture);

      http.expectOne({ method: 'POST', url: '/api/source-accounts/m-1/test' }).flush({ ok: true, kind: 'Connected', messageCount: null });
      answerList([misskey()]);
      await renderAll(fixture);
      expect(textOf(rows()[0].querySelector('[role="status"]'))).toContain('Connected.');
    });
  });
});
