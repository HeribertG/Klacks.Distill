// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { answerLinkedDeviceReads } from '../../../testing/linked-devices.testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { NgbModal } from '@ng-bootstrap/ng-bootstrap';
import { SourceAccountSummary } from '../../../domain/models/mailboxes/source-account-summary.interface';
import { settle, textOf, typeInto } from '../../../testing/dom.testing';
import { inModal, modalAccessibleName, modalIsOpen, nextFrame, noAnimationProvider, renderAll } from '../../../testing/real-modal.testing';
import { englishTranslation, useEnglish } from '../../../testing/translation.testing';
import { AccountsCardComponent } from './accounts-card.component';

const LIST = '/api/source-accounts';
const NO_CONTENT = { status: 204, statusText: 'No Content' };
const TOKEN = 'AbCdEf0123456789secretToken';

const mastodon = (overrides: Partial<SourceAccountSummary> = {}): SourceAccountSummary => ({
  id: 'm-1',
  displayName: 'Anna',
  host: 'mastodon.example',
  userName: 'anna@mastodon.example',
  folder: '',
  isEnabled: true,
  lastSyncUtc: '2026-11-26T09:00:00Z',
  lastError: null,
  authKind: 'MastodonToken',
  needsSignIn: false,
  kind: 'Mastodon',
  processingMode: 'Distill',
  aiAllowed: true,
  notifyPreviewEnabled: true,
  includeBotMessages: true,
  ...overrides,
});

const mail = (overrides: Partial<SourceAccountSummary> = {}): SourceAccountSummary =>
  mastodon({ id: 'a-1', displayName: 'Privat', host: 'imap.example.org', userName: 'ich@example.org', folder: 'INBOX', authKind: 'Password', kind: 'Imap', ...overrides });

describe('AccountsCardComponent: Mastodon accounts', () => {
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

  afterEach(() => {
    try {
      TestBed.inject(NgbModal).dismissAll();
      answerLinkedDeviceReads(http);
      http.verify({ ignoreCancelled: true });
    } finally {
      TestBed.resetTestingModule();
    }
  });

  describe('a Mastodon row', () => {
    it('shows the name, the account name on the instance, "Mastodon" with the host of the instance as text and the mode', async () => {
      await open([mastodon()]);

      const row = cells(rows()[0]);
      expect(textOf(row[0])).toBe('Anna');
      expect(textOf(row[1])).toBe('anna@mastodon.example');
      expect(textOf(row[2]).startsWith('Mastodon ')).toBe(true);
      expect(textOf(row[2].querySelector('small.instance'))).toBe('Instance: mastodon.example');
      expect(textOf(row[2].querySelector('small.mode'))).toBe('Mode: summarise with AI');
      expect(textOf(row[4])).toBe('OK');
    });

    it('says "only notify" for an account in that mode and "without bots and apps" only when that switch is off', async () => {
      await open([mastodon({ processingMode: 'NotifyOnly' }), mastodon({ id: 'm-2', includeBotMessages: false })]);

      const [notify, noBots] = rows().map((row) => cells(row)[2]);
      expect(textOf(notify)).toContain('Mode: only notify');
      expect(notify.querySelector('small.bots-off')).toBeNull();
      expect(textOf(noBots.querySelector('small.bots-off'))).toBe('Without bots and apps');
    });

    it('leaves the instance line out when the API gave no host, and shows names from outside as plain text', async () => {
      await open([mastodon({ host: '' }), mastodon({ id: 'm-2', displayName: '<b>Anna</b>', userName: '<img src=x onerror=alert(1)>', host: '<i>x</i>.example' })]);

      expect(rows()[0].querySelector('.instance')).toBeNull();
      expect(textOf(cells(rows()[1])[0])).toBe('<b>Anna</b>');
      expect(textOf(cells(rows()[1])[1])).toBe('<img src=x onerror=alert(1)>');
      expect(textOf(cells(rows()[1])[2])).toContain('<i>x</i>.example');
      expect(host.querySelector('tbody b, tbody img, tbody i, tbody a')).toBeNull();
    });

    it('offers the connection test, the key, the mode, the appearance and delete, never a password, Microsoft, Telegram or open-link action', async () => {
      await open([mastodon()]);

      expect(actions(rows()[0])).toEqual(['test-button', 'renew-token-button', 'mode-button', 'appearance-button', 'delete-button']);
      expect(textOf(cells(rows()[0])[2])).not.toContain('Mail with');
    });

    it.each([
      ['MastodonRateLimited', 'At the last pass your Mastodon instance slowed Distill down.', false],
      ['MastodonTimeLimit', 'reading this account took too long', false],
      ['MastodonUnavailable', 'your Mastodon instance could not be read', true],
      ['MastodonItemTooLarge', 'One notification after the current reading position is too large for Distill', true],
      ['SignInRequired', 'Your Mastodon instance no longer accepts the key.', true],
    ])('says what %s means in Mastodon words', async (lastError, text, attention) => {
      await open([mastodon({ lastError })]);

      const state = cells(rows()[0])[4];
      expect(textOf(state)).toContain(text);
      expect(state.querySelector('.state.attention') !== null).toBe(attention);
    });

    it('asks for a new key in Mastodon words, highlighted, and says the key icon renews it', async () => {
      await open([mastodon({ needsSignIn: true, lastError: 'SignInRequired' })]);

      expect(textOf(cells(rows()[0])[4])).toBe('Needs reconnecting: renew the key of this account in the settings, section "Accounts"');
      expect(button(rows()[0], 'renew-token-button')?.classList.contains('tone-attention')).toBe(true);
    });

    it('shows the result of a connection test in Mastodon words', async () => {
      await open([mastodon()]);

      button(rows()[0], 'test-button')?.click();
      await settle(fixture);
      http.expectOne({ method: 'POST', url: '/api/source-accounts/m-1/test' }).flush({ ok: true, kind: 'Connected', messageCount: null });
      answerList([mastodon()]);
      await settle(fixture);

      expect(textOf(rows()[0].querySelector('[role="status"]'))).toBe('Connected. The key is valid, belongs to your account on this instance, and has the reading rights Distill needs.');
    });

    it.each([
      ['MastodonMissingScope', 'The key is missing a right.'],
      ['MastodonRateLimited', 'Your Mastodon instance is slowing down requests right now.'],
      ['SignInRequired', 'no longer accepts the stored key'],
    ])('shows the test kind %s with its own Mastodon sentence', async (kind, text) => {
      await open([mastodon()]);

      button(rows()[0], 'test-button')?.click();
      await settle(fixture);
      http.expectOne({ method: 'POST', url: '/api/source-accounts/m-1/test' }).flush({ ok: false, kind, messageCount: null });
      answerList([mastodon()]);
      await settle(fixture);

      expect(textOf(rows()[0].querySelector('[role="status"]'))).toContain(text);
    });

    it('keeps exactly its kind text and actions for a mail row next to it', async () => {
      await open([mastodon(), mail()]);

      expect(textOf(cells(rows()[1])[2])).toBe('Mail with password Server: imap.example.org');
      expect(actions(rows()[1])).toEqual(['test-button', 'password-button', 'connection-button', 'appearance-button', 'delete-button']);
    });
  });

  describe('renewing the key', () => {
    const openRenewal = async (row: HTMLElement): Promise<void> => {
      button(row, 'renew-token-button')?.click();
      await renderAll(fixture);
    };

    it('offers the key icon with the name of the account', async () => {
      await open([mastodon()]);

      const renew = button(rows()[0], 'renew-token-button') as HTMLButtonElement;
      expect(textOf(renew)).toBe('');
      expect(renew.getAttribute('aria-label')).toBe('Renew the key of "Anna"');
    });

    it('opens the Mastodon key dialog, not the Slack one, labelled by its title, with an empty field', async () => {
      await open([mastodon()]);

      await openRenewal(rows()[0]);

      expect(modalAccessibleName()).toBe('New key for "Anna"');
      expect(inModal<HTMLInputElement>('#mastodon-token-input').value).toBe('');
      expect(inModal('#slack-token-input')).toBeNull();
    });

    it('stores a new key, then checks the connection, and never leaves the key in the page', async () => {
      await open([mastodon({ needsSignIn: true, lastError: 'SignInRequired' })]);
      await openRenewal(rows()[0]);

      typeInto(inModal<HTMLInputElement>('#mastodon-token-input'), TOKEN);
      await renderAll(fixture);
      inModal<HTMLButtonElement>('#mastodon-token-submit').click();
      await renderAll(fixture);
      const put = http.expectOne({ method: 'PUT', url: '/api/mastodon-accounts/m-1/token' });
      expect(put.request.body).toEqual({ accessToken: TOKEN });
      put.flush(null, NO_CONTENT);
      answerList([mastodon()]);
      await renderAll(fixture);
      await nextFrame();
      await renderAll(fixture);
      http.expectOne({ method: 'POST', url: '/api/source-accounts/m-1/test' }).flush({ ok: true, kind: 'Connected', messageCount: null });
      answerList([mastodon()]);
      await renderAll(fixture);

      expect(modalIsOpen()).toBe(false);
      expect(textOf(cells(rows()[0])[4])).toContain('OK');
      expect(document.body.innerHTML).not.toContain(TOKEN);
    });

    it('says in the row that the new key is stored when the check that follows fails', async () => {
      await open([mastodon()]);
      await openRenewal(rows()[0]);

      typeInto(inModal<HTMLInputElement>('#mastodon-token-input'), TOKEN);
      await renderAll(fixture);
      inModal<HTMLButtonElement>('#mastodon-token-submit').click();
      await renderAll(fixture);
      http.expectOne({ method: 'PUT', url: '/api/mastodon-accounts/m-1/token' }).flush(null, NO_CONTENT);
      answerList([mastodon()]);
      await renderAll(fixture);
      await nextFrame();
      await renderAll(fixture);
      http.expectOne({ method: 'POST', url: '/api/source-accounts/m-1/test' }).flush({ ok: false, kind: 'Failed', messageCount: null });
      answerList([mastodon()]);
      await renderAll(fixture);

      expect(textOf(rows()[0].querySelector('[role="status"]')).startsWith('The new key is stored, but the connection check did not work:')).toBe(true);
    });
  });

  describe('changing the mode', () => {
    it('opens the mode dialog preset to what the API reports, with the Mastodon sentence', async () => {
      await open([mastodon({ processingMode: 'NotifyOnly' })]);

      button(rows()[0], 'mode-button')?.click();
      await renderAll(fixture);

      expect(inModal<HTMLInputElement>('#processing-mode-notify-only').checked).toBe(true);
      expect(textOf(inModal('#processing-mode-distill-hint'))).toContain('gets only the one message, without earlier ones');
      expect(inModal('#processing-mode-bot-messages')).not.toBeNull();
    });
  });

  describe('deleting a Mastodon account', () => {
    it('says that the notes go, that nothing is deleted at Mastodon and that the application stays in the instance, and deletes only after the confirmation', async () => {
      await open([mastodon()]);

      button(rows()[0], 'delete-button')?.click();
      await renderAll(fixture);

      const body = textOf(inModal('.modal-body'));
      expect(modalAccessibleName()).toBe('Remove the Mastodon account from Distill?');
      expect(body).toContain('"Anna" is removed from Distill, with all notes, all given-up and still waiting messages and the reading position of this account.');
      expect(body).toContain('Nothing is deleted at Mastodon');
      expect(body).toContain('until you delete the application there');
      http.expectNone({ method: 'DELETE', url: '/api/source-accounts/m-1' });

      inModal<HTMLButtonElement>('.modal-footer .btn-danger').click();
      await renderAll(fixture);
      http.expectOne({ method: 'DELETE', url: '/api/source-accounts/m-1' }).flush(null, NO_CONTENT);
      answerList([]);
      await renderAll(fixture);

      expect(rows()).toHaveLength(0);
    });
  });
});
